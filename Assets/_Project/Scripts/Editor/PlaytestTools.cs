using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Playtest sonrası araçlar:
    /// - Dükkân adlarını yaz: her dükkânın tabelasındaki esnaf adı (Lokumcu, Kuyumcu...) HideSpot'a yazılır (ipucu ve mesajlar).
    /// - Dilencileri yerleştir: her bölgeye 2 dilenci, açık dükkânlardan uzak kepenkli dükkânların önüne, birbirinden uzak.
    /// </summary>
    public static class PlaytestTools
    {
        [MenuItem("GrandBazaar/World/Dükkân Adlarını Yaz")]
        public static void WriteShopNames()
        {
            int n = 0;
            var counts = new Dictionary<string, int>();
            foreach (var hs in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Include))
            {
                string name = WorldBuilder.ShopNameFor(hs.name);
                var so = new SerializedObject(hs);
                so.FindProperty("shopName").stringValue = name;
                so.ApplyModifiedProperties();
                if (!hs.PermanentlyClosed && hs.gameObject.activeInHierarchy) counts[name] = counts.TryGetValue(name, out int c) ? c + 1 : 1;
                n++;
            }
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            var sb = new System.Text.StringBuilder($"[Dükkân] {n} dükkânın adı yazıldı. Açık dükkânlar: ");
            foreach (var kv in counts) sb.Append($"{kv.Key} {kv.Value}, ");
            Debug.Log(sb.ToString());
        }

        const int BeggarsPerZone = 2;

        [MenuItem("GrandBazaar/World/Dilencileri Yerleştir")]
        public static void PlaceBeggars()
        {
            var old = GameObject.Find("Dilenciler");
            if (old != null) Object.DestroyImmediate(old);
            var set = AssetDatabase.LoadAssetAtPath<CharacterSet>("Assets/_Project/Art/Characters/KarakterSeti.asset");
            var spots = Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude);
            var open = new List<HideSpot>();
            var closed = new List<HideSpot>();
            foreach (var s in spots) (s.HasCounter ? open : closed).Add(s);   // kepenkli dükkân kalmadı: tezgâhsızların önü
            closed.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            // aday: kepenkli dükkânın önü; açık dükkânın duruş noktasına 5 m'den uzak, NavMesh üzerinde
            var cands = new List<(HideSpot s, Vector3 p)>();
            foreach (var s in closed)
            {
                Vector3 p = s.transform.position + s.transform.forward * 0.55f;
                if (!NavMesh.SamplePosition(p, out NavMeshHit h, 1.2f, NavMesh.AllAreas)) continue;
                bool nearOpen = false;
                foreach (var o in open)
                    if ((Flat(NpcAgent.StandPoint(o)) - Flat(p)).sqrMagnitude < 5f * 5f) { nearOpen = true; break; }
                if (!nearOpen) cands.Add((s, p));
            }

            var root = new GameObject("Dilenciler").transform;
            var chosen = new List<Vector3>();
            int k = 0;
            foreach (ZoneId zone in new[] { ZoneId.Inner, ZoneId.Middle, ZoneId.Outer })
            {
                var zc = cands.FindAll(c => c.s.Zone == zone);
                for (int i = 0; i < BeggarsPerZone && zc.Count > 0; i++)
                {
                    // önceki dilencilere en uzak aday
                    int best = 0; float bestD = -1f;
                    for (int j = 0; j < zc.Count; j++)
                    {
                        float d = float.MaxValue;
                        foreach (var c in chosen) d = Mathf.Min(d, (c - zc[j].p).sqrMagnitude);
                        if (chosen.Count == 0) d = -(zc[j].p - zc[0].p).sqrMagnitude + 1e6f;
                        if (d > bestD) { bestD = d; best = j; }
                    }
                    var pick = zc[best];
                    zc.RemoveAt(best);
                    chosen.Add(pick.p);
                    var go = new GameObject($"Dilenci_{k:00}");
                    go.transform.SetParent(root, false);
                    go.transform.SetPositionAndRotation(new Vector3(pick.p.x, pick.s.transform.position.y, pick.p.z), Quaternion.LookRotation(pick.s.transform.forward));
                    var b = go.AddComponent<BeggarSpot>();
                    var so = new SerializedObject(b);
                    so.FindProperty("set").objectReferenceValue = set;
                    so.FindProperty("modelIndex").intValue = 3 + k * 5;
                    so.ApplyModifiedProperties();
                    Debug.Log($"[Dilenci] {go.name}: {zone} bölge, {pick.s.name} önü ({pick.s.ShopName})");
                    k++;
                }
            }
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Debug.Log($"[Dilenci] {k} dilenci yerleştirildi ({cands.Count} aday).");
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
