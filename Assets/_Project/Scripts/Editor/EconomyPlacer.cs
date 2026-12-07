using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Para ekonomisinin sahne kısmı: köşe satıcıları (bölge başına 2) ve para arabasının rotası (Data/CartRoute.json,
    /// Tools/cart_route.py üretir). Yeniden çalıştırınca eskisini siler. NavMesh değişirse tekrar çalıştırılmalı.
    /// </summary>
    public static class EconomyPlacer
    {
        // İstenen köşeler (dünya x, z): kavşaklara yakın; gerçek yer en yakın duvar köşesine oturur
        static readonly (ZoneId zone, Vector2 at)[] Corners =
        {
            (ZoneId.Inner, new Vector2(-31f, 7f)), (ZoneId.Inner, new Vector2(3f, -3f)),
            (ZoneId.Middle, new Vector2(-52f, 18f)), (ZoneId.Middle, new Vector2(17f, 9f)),
            (ZoneId.Outer, new Vector2(-42f, -33f)), (ZoneId.Outer, new Vector2(10f, 40f)),
        };

        [System.Serializable] class RouteJson { public float spacing; public float[] points; }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        [MenuItem("GrandBazaar/World/Satıcı ve Para Arabası")]
        public static string Place()
        {
            EnsureMaterials();
            var set = AssetDatabase.LoadAssetAtPath<CharacterSet>("Assets/_Project/Art/Characters/KarakterSeti.asset");
            foreach (string n in new[] { "ParaArabasi", "Saticilar" })
            {
                var old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }
            var log = new System.Text.StringBuilder();

            // rota
            var json = JsonUtility.FromJson<RouteJson>(File.ReadAllText("Assets/_Project/Data/CartRoute.json"));
            var pts = new Vector3[json.points.Length / 3];
            for (int i = 0; i < pts.Length; i++)
            {
                var p = new Vector3(json.points[i * 3], json.points[i * 3 + 1], json.points[i * 3 + 2]);
                if (GameManager.Ground(p + Vector3.up * 0.3f, out float gy)) p.y = gy;
                pts[i] = p;
            }
            var cart = new GameObject("ParaArabasi").AddComponent<MoneyCart>();
            var so = new SerializedObject(cart);
            so.FindProperty("set").objectReferenceValue = set;
            so.FindProperty("guardModel").intValue = 0;
            so.FindProperty("spacing").floatValue = json.spacing;
            var arr = so.FindProperty("route");
            arr.arraySize = pts.Length;
            for (int i = 0; i < pts.Length; i++) arr.GetArrayElementAtIndex(i).vector3Value = pts[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            // rota denetimi: araba kutusu herhangi bir şeye değiyor mu?
            int hits = 0;
            for (float d = 0; d < cart.RouteLength; d += 0.5f)
            {
                Quaternion q = cart.Facing(d);
                Vector3 c = cart.Evaluate(d) + q * new Vector3(0, 0.7f, -0.08f);
                foreach (var col in Physics.OverlapBox(c, new Vector3(0.56f, 0.45f, 0.95f), q, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hits++ < 12) log.AppendLine($"değiyor: {d:0.0} m ({c.x:0.0}, {c.z:0.0}) {col.name} / {col.transform.parent?.name}");
                    break;
                }
            }
            log.AppendLine($"rota {cart.RouteLength:0} m, değen yer {hits}");

            // satıcılar
            var root = new GameObject("Saticilar").transform;
            int k = 0;
            foreach (var (zone, at) in Corners)
            {
                if (!FindCorner(zone, at, cart, out Vector3 pos, out Vector3 normal)) { log.AppendLine($"köşe bulunamadı: {zone} {at}"); continue; }
                var go = new GameObject($"Satici_{k:00}");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(normal));
                var s = new SerializedObject(go.AddComponent<SellerSpot>());
                s.FindProperty("set").objectReferenceValue = set;
                s.FindProperty("modelIndex").intValue = 7;   // güneş gözlüklü amca: satıcı hep aynı adam, uzaktan tanınır
                s.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine($"{go.name}: {zone} ({pos.x:0.0}, {pos.z:0.0})");
                k++;
            }
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            return log.ToString();
        }

        /// <summary>İstenen yerin çevresinde, sırtı duvara dayalı ve yanı açık (sokak köşesi) bir nokta.</summary>
        static bool FindCorner(ZoneId zone, Vector2 at, MoneyCart cart, out Vector3 pos, out Vector3 normal)
        {
            pos = normal = default;
            var zones = Object.FindAnyObjectByType<ZoneManager>();
            var counters = new List<HideSpot>();
            foreach (var h in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude)) if (h.HasCounter) counters.Add(h);
            var beggars = Object.FindObjectsByType<BeggarSpot>(FindObjectsInactive.Exclude);
            float best = float.MaxValue;
            for (float dx = -12f; dx <= 12f; dx += 0.5f)
            for (float dz = -12f; dz <= 12f; dz += 0.5f)
            {
                Vector3 p = new Vector3(at.x + dx, 0f, at.y + dz);
                if (!NavMesh.SamplePosition(p, out NavMeshHit h, 0.4f, NavMesh.AllAreas) || zones.GetZoneAt(h.position) != zone) continue;
                if (!NavMesh.FindClosestEdge(h.position, out NavMeshHit e, NavMesh.AllAreas) || e.distance > 1f) continue;
                Vector3 o = e.position + Vector3.up * 1.1f;
                Vector3 toWall = Flat(e.position - h.position);
                if (toWall.sqrMagnitude < 0.01f) continue;
                toWall.Normalize();
                if (!Physics.Raycast(o, toWall, out RaycastHit w, 1.2f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(w.normal.y) > 0.2f) continue;
                Vector3 n = Flat(w.normal).normalized, side = Vector3.Cross(Vector3.up, n);
                Vector3 stand = w.point + n * 0.45f;
                // önü açık olmalı (en az 1,6 m)
                if (Physics.Raycast(stand + Vector3.up * 0.3f, n, 1.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                // sandık tarafı (sağı) düz duvar ve boş
                Vector3 right = Vector3.Cross(Vector3.up, n);
                if (!Physics.Raycast(o + (stand - o) - Vector3.up * 0f + right * 0.9f, -n, 1.1f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckBox(new Vector3(stand.x, h.position.y + 0.75f, stand.z) + right * 0.5f + n * 0.12f, new Vector3(0.8f, 0.45f, 0.28f), Quaternion.LookRotation(n), ~0, QueryTriggerInteraction.Ignore)) continue;
                bool bad = false;
                foreach (var c in counters) if ((Flat(NpcAgent.StandPoint(c)) - Flat(stand)).magnitude < 5f) { bad = true; break; }
                foreach (var b in beggars) if ((Flat(b.transform.position) - Flat(stand)).magnitude < 6f) { bad = true; break; }
                foreach (var r in cart.Route) if ((Flat(r) - Flat(stand)).magnitude < 1.7f) { bad = true; break; }
                if (bad) continue;
                // köşe: duvarın bittiği yer 2 m içinde
                float score = new Vector2(dx, dz).magnitude;
                bool corner = false;
                foreach (float s in new[] { -1f, 1f })
                    if (!Physics.Raycast(stand + Vector3.up * 1.1f + side * s * 2f, -n, 1.6f, ~0, QueryTriggerInteraction.Ignore)) corner = true;
                if (!corner) score += 8f;
                if (score >= best) continue;
                best = score;
                if (!GameManager.Ground(stand + Vector3.up * 0.3f, out float gy)) gy = h.position.y;
                pos = new Vector3(stand.x, gy, stand.z);
                normal = n;
            }
            return best < float.MaxValue;
        }

        static void EnsureMaterials()
        {
            Make("M_ParaKese", new Color(0.72f, 0.58f, 0.38f), 0f, 0.1f);
            Make("M_ParaDemir", new Color(0.36f, 0.38f, 0.44f), 0f, 0.35f);
            Make("M_Guvenlik", new Color(0.14f, 0.21f, 0.46f), 0f, 0.2f);
            AssetDatabase.SaveAssets();
        }

        static void Make(string name, Color color, float metallic, float smooth)
        {
            string path = $"Assets/_Project/Resources/Malzeme/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var m = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Resources/Malzeme/M_Sandik.mat"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            AssetDatabase.CreateAsset(m, path);
        }
    }
}
