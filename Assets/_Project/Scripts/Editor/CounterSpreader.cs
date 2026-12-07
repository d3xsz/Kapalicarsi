using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Tezgâhları (saklama/arama noktaları) haritaya eşit dağıtır: 1) dükkânları dışa aktar, 2) Tools/tezgah_dagit.py seçer
    /// (Data/Tezgahlar.json), 3) uygula. Dükkânların kendisine, duvarlara, satıcılara ve doğma noktalarına dokunmaz.
    /// </summary>
    public static class CounterSpreader
    {
        const string ListPath = "Assets/_Project/Data/Tezgahlar.json";
        [System.Serializable] class Names { public string[] names; }

        [MenuItem("GrandBazaar/World/Tezgâhları Dağıt/1 Dışa Aktar")]
        public static void Export()
        {
            var sb = new StringBuilder();
            string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);
            Physics.SyncTransforms();
            foreach (var h in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude))
            {
                Transform t = h.transform, v = t.Find("Vitrin"), k = t.Find("Tezgah");
                if (v == null || !v.gameObject.activeSelf) continue;
                float w = v.localScale.x, open = 99f;
                foreach (float dx in new[] { -0.4f, 0f, 0.4f })
                    if (Physics.Raycast(t.TransformPoint(new Vector3(v.localPosition.x + dx * w, 1.2f, 1.4f)), t.forward, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore))
                        open = Mathf.Min(open, hit.distance + 1.4f);
                Vector3 c = t.TransformPoint(new Vector3(v.localPosition.x, 0, 0)), s = k != null ? k.localScale : Vector3.zero, p = k != null ? k.localPosition : Vector3.zero;
                sb.AppendLine($"S;{h.name};{h.Zone};{(h.HasCounter ? 1 : 0)};{F(c.x)};{F(c.z)};{F(t.forward.x)};{F(t.forward.z)};{F(w)};{F(open)};{F(s.x)};{F(s.z)};{F(p.x)};{F(p.z)};{(Clear(h, v, k) ? 1 : 0)}");
            }
            void Others<T>(string tag) where T : Component
            {
                foreach (var o in Object.FindObjectsByType<T>(FindObjectsInactive.Exclude)) sb.AppendLine($"{tag};{o.name};{F(o.transform.position.x)};{F(o.transform.position.z)}");
            }
            Others<SellerSpot>("V"); Others<BeggarSpot>("B"); Others<SpawnPoint>("P");
            var zones = Object.FindAnyObjectByType<ZoneManager>();
            for (int x = -98; x < 98; x++)
            for (int z = -90; z < 90; z++)
                if (NavMesh.SamplePosition(new Vector3(x, 0, z), out var n, 0.5f, NavMesh.AllAreas))
                    sb.AppendLine($"N;{x};{z};{(zones.GetZoneAt(n.position) is ZoneId q ? (int)q : -1)}");
            File.WriteAllText("Tools/spots.txt", sb.ToString());
            Debug.Log($"[Tezgâh] Önü dolu: {string.Join(", ", blockers)}");
            blockers.Clear();
            Debug.Log("[Tezgâh] Tools/spots.txt yazıldı. Şimdi: python Tools/tezgah_dagit.py");
        }

        /// <summary>Tezgâhın yeri ve önündeki duruş noktaları boş ve yürünebilir mi? (duvar dibi eşyası, kesim duvarı, söve olmasın)</summary>
        static bool Clear(HideSpot h, Transform vit, Transform counter)
        {
            Transform t = h.transform;
            Vector3 lp = counter != null ? counter.localPosition : new Vector3(vit.localPosition.x, 0.5f, 0.46f);
            Vector3 ls = counter != null ? counter.localScale : new Vector3(Mathf.Clamp(vit.localScale.x - 0.8f, 1f, 3.2f), 1f, 0.6f);
            float front = lp.z + ls.z / 2f;
            foreach (float u in new[] { -0.35f, 0f, 0.35f })
                if (!NavMesh.SamplePosition(t.TransformPoint(new Vector3(lp.x + u * ls.x, 0f, front + 0.75f)), out var n, 0.5f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(t.position + t.forward * (front + 0.7f), out _, 0.5f, NavMesh.AllAreas)) return false;   // NpcAgent.StandPoint
            var half = new Vector3(ls.x / 2f - 0.05f, 0.35f, ls.z / 2f + 0.3f);
            foreach (var c in Physics.OverlapBox(t.TransformPoint(new Vector3(lp.x, 0.6f, lp.z + 0.4f)), half, t.rotation, ~0, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(t) && !c.name.StartsWith("Block") && !c.transform.root.name.StartsWith("Zemin")) { blockers.Add(c.name); return false; }
            return true;
        }
        static readonly List<string> blockers = new List<string>();

        [MenuItem("GrandBazaar/World/Tezgâhları Dağıt/2 Uygula")]
        public static void Apply()
        {
            var chosen = new HashSet<string>(JsonUtility.FromJson<Names>(File.ReadAllText(ListPath)).names);
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_Tezgah.mat");
            int on = 0, made = 0;
            var perZone = new int[3];
            foreach (var h in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude))
            {
                bool counter = chosen.Contains(h.name);
                Transform tez = h.transform.Find("Tezgah"), vit = h.transform.Find("Vitrin");
                if (counter && tez == null)
                {
                    var c = GameObject.CreatePrimitive(PrimitiveType.Cube);   // dar sokak: ince tezgâh
                    c.name = "Tezgah";
                    tez = c.transform;
                    tez.SetParent(h.transform, false);
                    tez.localPosition = new Vector3(vit.localPosition.x, 0.5f, 0.46f);
                    tez.localScale = new Vector3(Mathf.Clamp(vit.localScale.x - 0.8f, 1f, 3.2f), 1f, 0.6f);
                    c.GetComponent<Renderer>().sharedMaterial = mat;
                    c.isStatic = true;
                    made++;
                }
                if (tez != null) tez.gameObject.SetActive(counter);
                var so = new SerializedObject(h);
                so.FindProperty("counter").boolValue = counter;
                so.ApplyModifiedProperties();
                if (counter) { on++; perZone[(int)h.Zone]++; }
            }
            WorldBuilder.RefreshShopDecor();
            Debug.Log(NavSetup.Bake());
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log($"[Tezgâh] {on} tezgâh (yeni {made}): İç {perZone[0]}, Orta {perZone[1]}, Dış {perZone[2]}.");
        }
    }
}
