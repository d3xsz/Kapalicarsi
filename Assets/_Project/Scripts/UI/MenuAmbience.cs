using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GrandBazaar
{
    /// <summary>
    /// Ana menü arka planı: kamera çarşının sokaklarında yavaşça süzülür (NavMesh yolu boyunca, yumuşatılmış),
    /// yerel (ağsız) NPC'ler dükkân dükkân gezer, tezgâh önünde durup bakar, sonra yakındaki başka dükkâna yürür.
    /// Kamera menü görünürken (bağlı değilken, lobide ve maç sonunda) gezinir; oyun kamerası bu sırada kapalıdır.
    /// Yerel NPC'ler de menü görünürken vardır (ağdaki NPC'ler sadece arama fazında doğar); maç başlayınca silinir.
    /// </summary>
    public class MenuAmbience : MonoBehaviour
    {
        [SerializeField] CharacterSet characters;
        [SerializeField] int npcCount = 130;
        [SerializeField] float cameraSpeed = 1.1f;
        [SerializeField] float cameraHeight = 2.3f;
        [SerializeField] Vector3 cameraStart = new Vector3(-30f, 0f, 10f);   // Cevahir Bedesteni yanı

        class Walker
        {
            public NavMeshAgent agent;
            public HideSpot shop;
            public float waitUntil;
            public bool waiting;
        }

        readonly List<Walker> walkers = new List<Walker>();
        readonly List<Vector3> path = new List<Vector3>();
        int pathIndex;
        Vector3 camPos, lookPos;
        Quaternion camRot;
        bool active, camReady;
        Transform cam;
        ThirdPersonCamera tpc;
        Vector3 savedPos;
        Quaternion savedRot;
        float sway;

        NetworkManager Net => NetworkManager.Singleton;
        bool Connected => Net != null && (Net.IsServer || Net.IsConnectedClient || Net.IsListening);

        bool walkersOn;

        /// <summary>Menü (bağlantı, lobi, maç sonu) görünüyor mu?</summary>
        bool MenuShown
        {
            get
            {
                if (!Connected) return true;
                var gm = GameManager.Instance;
                return gm == null || gm.Phase == GamePhase.Lobby || gm.Phase == GamePhase.End;
            }
        }

        void Update()
        {
            bool want = MenuShown;
            if (want != active)
            {
                if (want) Begin(); else End();
            }
            // ağdaki NPC'ler sadece arama fazında var: menü, lobi ve maç sonunda yerel NPC'ler gezer
            bool wantWalkers = active;
            if (wantWalkers != walkersOn)
            {
                walkersOn = wantWalkers;
                if (walkersOn) SpawnWalkers(); else ClearWalkers();
            }
            if (walkersOn) UpdateWalkers();
        }

        void LateUpdate()
        {
            if (active) UpdateCamera();
        }

        void Begin()
        {
            active = true;
            shops.Clear();
            if (Camera.main == null) return;
            cam = Camera.main.transform;
            tpc = cam.GetComponent<ThirdPersonCamera>();
            if (tpc != null) tpc.enabled = false;   // menüde oyun kamerası kamerayı oyuncuya çekmesin
            savedPos = cam.position; savedRot = cam.rotation;
            camReady = false;
        }

        void End()
        {
            active = false;
            if (tpc != null)
            {
                tpc.enabled = true;
                if (tpc.Target != null) tpc.SnapBehindTarget();
                else if (cam != null) cam.SetPositionAndRotation(savedPos, savedRot);
            }
        }

        void ClearWalkers()
        {
            foreach (var w in walkers) if (w.agent != null) Destroy(w.agent.gameObject);
            walkers.Clear();
        }

        // ------------------------------------------------------------------ NPC'ler

        // örnek alanı (statik değil): düzenleyicide "domain reload" kapalıyken statik liste bir önceki Play'in
        // silinmiş dükkânlarını tutuyordu, kamera rotası hata verip menü kuşbakışı kalıyordu.
        readonly List<HideSpot> shops = new List<HideSpot>();

        HideSpot RandomShop(Vector3 near, float radius)
        {
            shops.RemoveAll(s => s == null);
            if (shops.Count == 0) foreach (var s in HideSpot.All) if (s != null && s.gameObject.activeInHierarchy) shops.Add(s);
            if (shops.Count == 0) return null;
            for (int i = 0; i < 12; i++)
            {
                var s = shops[Random.Range(0, shops.Count)];
                if (radius <= 0 || (s.transform.position - near).sqrMagnitude < radius * radius) return s;
            }
            return shops[Random.Range(0, shops.Count)];
        }

        void SpawnWalkers()
        {
            if (characters == null || characters.models == null || characters.models.Length == 0) return;
            for (int i = 0; i < npcCount; i++)
            {
                // yarısı kameranın başladığı yerin çevresinde, kalanı çarşının her yerinde
                var shop = RandomShop(cameraStart, i < npcCount * 0.85f ? 40f : 0f);
                if (shop == null) return;
                Vector3 p = NpcAgent.StandPoint(shop) + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f));
                if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;

                var go = new GameObject("MenuNpc_" + i);
                go.transform.SetPositionAndRotation(hit.position, Quaternion.Euler(0, Random.Range(0f, 360f), 0));
                var agent = go.AddComponent<NavMeshAgent>();
                agent.speed = Random.Range(1.0f, 1.45f);
                agent.angularSpeed = 300f;
                agent.acceleration = 4f;
                agent.radius = 0.3f;
                agent.height = 1.8f;
                agent.stoppingDistance = 0.3f;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
                agent.avoidancePriority = Random.Range(30, 70);
                var vis = go.AddComponent<CharacterVisual>();
                vis.Configure(characters);
                var w = new Walker { agent = agent, shop = shop };
                // başlangıçta bir kısmı dükkân önünde bakıyor, bir kısmı yürüyor
                if (Random.value < 0.5f) { w.waiting = true; w.waitUntil = Time.time + Random.Range(0f, 6f); FaceShop(w); }
                else NextShop(w);
                walkers.Add(w);
            }
        }

        void NextShop(Walker w)
        {
            // çoğu kameranın gezdiği yerlere yönelsin (kalabalık hep kadrajda)
            bool towardCamera = camReady && Random.value < 0.75f;
            var next = RandomShop(towardCamera ? camPos : w.agent.transform.position, towardCamera ? 22f : 25f);
            if (next == null) return;
            w.shop = next;
            w.waiting = false;
            w.agent.isStopped = false;
            w.agent.SetDestination(NpcAgent.StandPoint(next) + new Vector3(Random.Range(-0.8f, 0.8f), 0, Random.Range(-0.8f, 0.8f)));
        }

        static void FaceShop(Walker w)
        {
            if (w.shop == null) return;
            Vector3 d = w.shop.transform.position - w.agent.transform.position;
            d.y = 0;
            if (d.sqrMagnitude > 0.01f) w.agent.transform.rotation = Quaternion.LookRotation(d);
        }

        float nextRecycle;

        /// <summary>
        /// Kameradan çok uzakta kalan NPC'leri kameranın gideceği yolun ilerisinde, görünmeyen (bir duvarın arkasındaki)
        /// bir dükkân önüne taşır: kalabalık kameranın gezdiği yerde kalır, kimse gözün önünde belirmez.
        /// </summary>
        void Recycle()
        {
            if (!camReady || path.Count < 2 || Time.time < nextRecycle) return;
            nextRecycle = Time.time + 0.5f;
            Vector3 ahead = path[Mathf.Min(pathIndex + 18, path.Count - 1)];
            int moved = 0;
            foreach (var w in walkers)
            {
                if (moved >= 4) break;
                if (w.agent == null) continue;
                Vector3 d = w.agent.transform.position - camPos; d.y = 0;
                if (d.magnitude < 38f) continue;
                for (int tries = 0; tries < 6; tries++)
                {
                    var shop = RandomShop(ahead, 22f);
                    if (shop == null) break;
                    Vector3 p = NpcAgent.StandPoint(shop);
                    if (!NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) continue;
                    if ((hit.position - camPos).magnitude < 12f) continue;
                    // görünmüyor olmalı: kameradan baş hizasına çizgi bir şeye çarpıyor
                    if (!Physics.Linecast(camPos, hit.position + Vector3.up * 1.6f)) continue;
                    w.agent.Warp(hit.position);
                    w.shop = shop;
                    w.waiting = true;
                    w.agent.isStopped = true;
                    w.waitUntil = Time.time + Random.Range(1f, 6f);
                    FaceShop(w);
                    moved++;
                    break;
                }
            }
        }

        void UpdateWalkers()
        {
            Recycle();
            foreach (var w in walkers)
            {
                if (w.agent == null || !w.agent.isOnNavMesh) continue;
                if (w.waiting)
                {
                    if (Time.time >= w.waitUntil) NextShop(w);
                    else if (w.shop != null)
                    {
                        // tezgâha doğru yavaşça dön
                        Vector3 d = w.shop.transform.position - w.agent.transform.position; d.y = 0;
                        if (d.sqrMagnitude > 0.01f)
                            w.agent.transform.rotation = Quaternion.Slerp(w.agent.transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-3f * Time.deltaTime));
                    }
                    continue;
                }
                if (!w.agent.pathPending && w.agent.remainingDistance <= w.agent.stoppingDistance + 0.2f)
                {
                    w.waiting = true;
                    w.agent.isStopped = true;
                    w.waitUntil = Time.time + Random.Range(3f, 9f);
                }
            }
        }

        // ------------------------------------------------------------------ Kamera

        void NewRoute(Vector3 from)
        {
            path.Clear();
            pathIndex = 0;
            var navPath = new NavMeshPath();
            for (int attempt = 0; attempt < 10; attempt++)
            {
                var shop = RandomShop(from, 0f);
                if (shop == null) break;
                Vector3 to = NpcAgent.StandPoint(shop);
                if ((to - from).magnitude < 45f) continue;
                if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, navPath) || navPath.status != NavMeshPathStatus.PathComplete) continue;
                // köşeleri sık noktalara böl (yumuşak takip için)
                var c = navPath.corners;
                for (int i = 0; i < c.Length - 1; i++)
                {
                    float len = Vector3.Distance(c[i], c[i + 1]);
                    int n = Mathf.Max(1, Mathf.CeilToInt(len / 1.5f));
                    for (int k = 0; k < n; k++) path.Add(Vector3.Lerp(c[i], c[i + 1], k / (float)n));
                }
                path.Add(c[c.Length - 1]);
                return;
            }
        }

        void UpdateCamera()
        {
            if (cam == null) { if (Camera.main == null) return; cam = Camera.main.transform; }
            if (!camReady)
            {
                if (!NavMesh.SamplePosition(cameraStart, out var hit, 15f, NavMesh.AllAreas)) return;
                camPos = hit.position + Vector3.up * cameraHeight;
                NewRoute(hit.position);
                lookPos = path.Count > 4 ? path[4] + Vector3.up * 1.7f : camPos + Vector3.forward * 5f;
                camRot = Quaternion.LookRotation(lookPos - camPos);
                camReady = true;
            }
            if (path.Count < 2 || pathIndex >= path.Count - 1)
            {
                NewRoute(camPos - Vector3.up * cameraHeight);
                if (path.Count < 2) return;
            }
            // yol üzerindeki hedef noktaya doğru sabit hızla ilerle (kamera hafif gecikmeyle izler)
            Vector3 target = path[pathIndex] + Vector3.up * cameraHeight;
            Vector3 flat = target - camPos;
            if (flat.magnitude < 1.2f) pathIndex++;
            camPos += flat.normalized * Mathf.Min(flat.magnitude, cameraSpeed * Time.deltaTime);

            // ileriye bak: 4-6 nokta sonrası, baş hizası; yavaş yalpalama
            int ahead = Mathf.Min(pathIndex + 5, path.Count - 1);
            sway += Time.deltaTime * 0.12f;
            Vector3 side = Vector3.Cross(Vector3.up, (path[ahead] - camPos).normalized);
            Vector3 wantLook = path[ahead] + Vector3.up * 1.9f + side * Mathf.Sin(sway) * 1.6f;
            lookPos = Vector3.Lerp(lookPos, wantLook, 1f - Mathf.Exp(-1.2f * Time.deltaTime));
            Quaternion want = Quaternion.LookRotation(lookPos - camPos);
            camRot = Quaternion.Slerp(camRot, want, 1f - Mathf.Exp(-1.5f * Time.deltaTime));
            cam.SetPositionAndRotation(camPos, camRot);
        }
    }
}
