using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Mermi sehpasının yerlerini hesaplar. Sahnedeki bütün görünen modellerin (çarpıştırıcısı olmayan süsler dahil) sehpa yüksekliğindeki
    /// izi 5 cm'lik ızgaraya işlenir; sehpa hiçbirine değmeyen, ama sırtı duvara yakın, sokaktan en çok görünen noktalara konur.
    /// Dükkânlar, duvar süsleri, satıcılar ya da NavMesh değişirse tekrar çalıştırılmalı.
    /// </summary>
    public static class AmmoSpotBaker
    {
        const string AssetPath = "Assets/_Project/Resources/Veri/MermiYerleri.asset";
        const float Cell = 0.05f, X0 = -102f, Z0 = -94f;
        const int W = 4080, D = 3760;
        const float Low = 0.05f, High = 1.75f;      // sehpa ve üstünde dönen mermi
        const float ClearMin = 0.4f, ClearMax = 0.48f;   // sehpanın yarıçapı 0,32
        const float Spacing = 5f;

        [MenuItem("GrandBazaar/World/Mermi Yerlerini Hesapla")]
        public static void Bake()
        {
            float[] dist = Distances();
            var counters = Object.FindObjectsByType<HideSpot>().SelectMany(h => h.GetComponentsInChildren<Collider>()).ToArray();
            var keepOut = new List<(Vector3 p, float r)>();
            foreach (var s in Object.FindObjectsByType<SellerSpot>()) keepOut.Add((s.transform.position, 4f));
            foreach (var s in Object.FindObjectsByType<BeggarSpot>()) keepOut.Add((s.transform.position, 2.5f));
            foreach (var s in Object.FindObjectsByType<SpawnPoint>()) keepOut.Add((s.transform.position, 1.2f));
            foreach (var b in Object.FindObjectsByType<ZoneBarrier>()) keepOut.Add((b.transform.position, 2.5f));
            foreach (var c in Object.FindObjectsByType<MoneyCart>()) foreach (Vector3 p in c.Route) keepOut.Add((p, 1.7f));
            var zones = Object.FindAnyObjectByType<ZoneManager>();

            var no = new int[5];   // elenme nedenleri: bölge dışı, yasak alan, tezgâh, çarpıştırıcı, görünmez/duvarsız
            var found = new List<(Vector3 p, float score)>();
            for (int z = 0; z < D; z += 3)
                for (int x = 0; x < W; x += 3)
                {
                    float d = dist[z * W + x];
                    if (d < ClearMin || d > ClearMax) continue;
                    var p = new Vector3(X0 + (x + 0.5f) * Cell, 0f, Z0 + (z + 0.5f) * Cell);
                    if (!NavMesh.SamplePosition(p + Vector3.up * NavSetup.WalkY, out NavMeshHit nh, 0.6f, NavMesh.AllAreas)) continue;
                    if (Physics.Linecast(p + Vector3.up * 0.9f, nh.position + Vector3.up * 0.82f, ~0, QueryTriggerInteraction.Ignore)) continue;   // sokak tarafında
                    if (zones.GetZoneAt(p) == null) { no[0]++; continue; }
                    if (keepOut.Any(k => Flat(k.p - p).sqrMagnitude < k.r * k.r)) { no[1]++; continue; }
                    if (counters.Any(c => Flat(c.ClosestPoint(p) - p).sqrMagnitude < 0.85f * 0.85f)) { no[2]++; continue; }   // tezgâhın önü ve yanı boş kalsın
                    if (Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.4f, 0.36f, ~0, QueryTriggerInteraction.Ignore)) { no[3]++; continue; }
                    if (Score(p, out float score)) found.Add((p, score)); else no[4]++;
                }

            found.Sort((a, b) => b.score.CompareTo(a.score));
            var chosen = new List<Vector3>();
            foreach (var f in found)
                if (chosen.All(c => (c - f.p).sqrMagnitude > Spacing * Spacing)) chosen.Add(f.p);

            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            var asset = AssetDatabase.LoadAssetAtPath<AmmoSpots>(AssetPath);
            if (asset == null) { asset = ScriptableObject.CreateInstance<AmmoSpots>(); AssetDatabase.CreateAsset(asset, AssetPath); }
            asset.points = chosen.ToArray();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Mermi] elenen {string.Join("/", no)}, {found.Count} aday, {chosen.Count} yer seçildi: " +
                string.Join(", ", chosen.GroupBy(c => zones.GetZoneAt(c)).Select(g => $"{g.Key} {g.Count()}")));
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>Sırtı duvarda mı, önü açık mı ve ne kadar uzaktan görünüyor?</summary>
        static bool Score(Vector3 p, out float score)
        {
            score = 0f;
            const int N = 24;
            bool wall = false;
            int open = 0;
            for (int i = 0; i < N; i++)
            {
                Vector3 dir = Quaternion.Euler(0, i * 360f / N, 0) * Vector3.forward;
                float d = 14f;
                if (Physics.Raycast(p + Vector3.up * 0.9f, dir, out RaycastHit h, 14f, ~0, QueryTriggerInteraction.Ignore))
                {
                    d = h.distance;
                    if (d < 0.85f && Mathf.Abs(h.normal.y) < 0.3f) wall = true;
                }
                if (d > 2.2f) open++;
                score += d;
            }
            return wall && open >= 8;   // önünde en az 120° açıklık: girintiye saklanmaz, sokağı da tıkamaz
        }

        /// <summary>Izgaranın her hücresi için en yakın modele uzaklık (m).</summary>
        static float[] Distances()
        {
            var dist = new float[W * D];
            System.Array.Fill(dist, 99f);
            var poly = new List<Vector3>();
            var tmp = new List<Vector3>();
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>())
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (!mr.enabled || mr.name == "Huzme" /* ışık huzmesi */ || mf == null || mf.sharedMesh == null || mr.bounds.min.y > High || mr.bounds.max.y < Low) continue;
                var m = mr.transform.localToWorldMatrix;
                var v = mf.sharedMesh.vertices.Select(q => m.MultiplyPoint3x4(q)).ToArray();
                var t = mf.sharedMesh.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    poly.Clear();
                    poly.Add(v[t[i]]); poly.Add(v[t[i + 1]]); poly.Add(v[t[i + 2]]);
                    Clip(poly, tmp, Low, 1f);
                    Clip(poly, tmp, High, -1f);
                    for (int k = 2; k < poly.Count; k++) Mark(dist, poly[0], poly[k - 1], poly[k]);
                }
            }
            // iki geçişli uzaklık dönüşümü
            float s = Cell, g = Cell * 1.41421f;
            for (int z = 1; z < D - 1; z++)
                for (int x = 1; x < W - 1; x++)
                {
                    int i = z * W + x;
                    dist[i] = Mathf.Min(dist[i], Mathf.Min(Mathf.Min(dist[i - 1], dist[i - W]) + s, Mathf.Min(dist[i - W - 1], dist[i - W + 1]) + g));
                }
            for (int z = D - 2; z > 0; z--)
                for (int x = W - 2; x > 0; x--)
                {
                    int i = z * W + x;
                    dist[i] = Mathf.Min(dist[i], Mathf.Min(Mathf.Min(dist[i + 1], dist[i + W]) + s, Mathf.Min(dist[i + W + 1], dist[i + W - 1]) + g));
                }
            return dist;
        }

        // y = h düzleminin bir yanını keser (sign 1: üstü kalır)
        static void Clip(List<Vector3> poly, List<Vector3> tmp, float h, float sign)
        {
            tmp.Clear();
            for (int i = 0; i < poly.Count; i++)
            {
                Vector3 a = poly[i], b = poly[(i + 1) % poly.Count];
                float da = (a.y - h) * sign, db = (b.y - h) * sign;
                if (da >= 0) tmp.Add(a);
                if (da >= 0 != db >= 0) tmp.Add(Vector3.Lerp(a, b, da / (da - db)));
            }
            poly.Clear();
            poly.AddRange(tmp);
        }

        static void Mark(float[] dist, Vector3 a, Vector3 b, Vector3 c)
        {
            a.y = b.y = c.y = 0f;   // üstten iz
            float longest = Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude);
            int n = Mathf.Max(1, Mathf.CeilToInt(longest / (Cell * 0.7f)));
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n - i; j++)
                {
                    Vector3 p = a + (b - a) * ((float)i / n) + (c - a) * ((float)j / n);
                    int x = (int)((p.x - X0) / Cell), z = (int)((p.z - Z0) / Cell);
                    if (x > 0 && z > 0 && x < W && z < D) dist[z * W + x] = 0f;
                }
        }
    }
}
