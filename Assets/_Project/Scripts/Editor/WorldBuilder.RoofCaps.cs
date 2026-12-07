using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrandBazaar.EditorTools
{
    public static partial class WorldBuilder
    {
        const string RoofCapMeshPath = "Assets/_Project/Art/Generated/CatiKapak_Meshes.asset";
        const float CapCell = 0.5f;
        const int CapMinCluster = 20;   // küçük aralıklar (kapı açıklıkları vb.) kapatılmaz

        /// <summary>
        /// Dış duvar ile sokak tonozu arasında açık kalan şeritleri (tonoz ızgarası duvara kadar uzanmıyor) kapatır:
        /// tonozun kenar yüksekliğinden duvar tepesine uzanan kapak; üstü kiremit, altı tavan sıvası.
        /// </summary>
        [MenuItem("GrandBazaar/World/Çatı Boşluklarını Kapat")]
        public static void CapRoofGapsMenu()
        {
            var root = GameObject.Find(RootName);
            if (root == null) { Debug.LogError("[Çatı] " + RootName + " yok."); return; }
            CapRoofGaps(root.transform, Materials());
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        }

        static void CapRoofGaps(Transform root, Mats mats)
        {
            var old = root.Find("CatiKapaklari");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var blocks = GameObject.Find("Bazaar_Blocks");
            if (blocks == null) return;

            // dış duvarlar
            var walls = new List<Collider>();
            foreach (Transform g in blocks.transform)
                if (g.name.Contains("Duvar"))
                    foreach (Transform w in g) { var c = w.GetComponent<Collider>(); if (c != null) walls.Add(c); }

            // çatı yüzeyleri: geçici çarpıştırıcılar. Tonoz/kubbe yüzeyleri Ignore Raycast (2), diğerleri (blok, duvar, kornis) Water (4)
            const int vaultLayer = 2, otherLayer = 4;
            var temps = new List<GameObject>();
            void AddTemps(Transform t, int tmpLayer)
            {
                foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    var g = new GameObject("_tmpCati") { layer = tmpLayer, hideFlags = HideFlags.HideAndDontSave };
                    g.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                    g.transform.localScale = mf.transform.lossyScale;
                    g.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    temps.Add(g);
                }
            }
            foreach (var n in new[] { "Tonozlar", "Catilar", "Bedestenler", "Kornisler", "Kemerler", "Bordurler" })
            {
                var t = root.Find(n);
                if (t != null) AddTemps(t, n == "Tonozlar" || n == "Catilar" || n == "Bedestenler" ? vaultLayer : otherLayer);
            }
            AddTemps(blocks.transform, otherLayer);
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            Physics.SyncTransforms();
            int mask = (1 << vaultLayer) | (1 << otherLayer), vaultMask = 1 << vaultLayer;

            bool Roofed(float x, float z, out float y)
            {
                bool hit = Physics.Raycast(new Vector3(x, 30f, z), Vector3.down, out RaycastHit h, 26.4f, mask, QueryTriggerInteraction.Ignore);
                y = hit ? h.point.y : 0f;
                return hit;
            }
            // sadece tonoz/kubbe yüzeyi (kapak yüksekliği bunlardan alınır; duvar tepesi zikzak yaptırmasın)
            bool Vaulted(float x, float z, out float y)
            {
                bool hit = Physics.Raycast(new Vector3(x, 30f, z), Vector3.down, out RaycastHit h, 26.4f, vaultMask, QueryTriggerInteraction.Ignore);
                y = hit ? h.point.y : 0f;
                return hit;
            }

            try
            {
                // 1) duvar dibindeki açık hücreler
                var gap = new HashSet<Vector2Int>();
                foreach (var w in walls)
                {
                    var b = w.bounds; b.Expand(new Vector3(8, 0, 8));
                    for (int ix = Mathf.FloorToInt(b.min.x / CapCell); ix <= Mathf.CeilToInt(b.max.x / CapCell); ix++)
                    for (int iz = Mathf.FloorToInt(b.min.z / CapCell); iz <= Mathf.CeilToInt(b.max.z / CapCell); iz++)
                    {
                        var key = new Vector2Int(ix, iz);
                        if (gap.Contains(key)) continue;
                        float x = (ix + 0.5f) * CapCell, z = (iz + 0.5f) * CapCell;
                        var p = new Vector3(x, 3f, z);
                        var cp = w.ClosestPoint(p);
                        var d = new Vector2(x - cp.x, z - cp.z);
                        if (d.magnitude > 4f || d.sqrMagnitude < 1e-6f) continue;
                        if (Roofed(x, z, out _)) continue;
                        Vector3 away = new Vector3(d.x, 0, d.y).normalized;
                        bool roofNear = false;
                        for (float s = 0.5f; s <= 4f && !roofNear; s += 0.5f) roofNear = Roofed(x + away.x * s, z + away.z * s, out _);
                        if (roofNear) gap.Add(key);
                    }
                }

                // 2) küçük kümeleri at
                var keep = new HashSet<Vector2Int>();
                var seen = new HashSet<Vector2Int>();
                var dirs4 = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
                foreach (var s in gap)
                {
                    if (seen.Contains(s)) continue;
                    var cluster = new List<Vector2Int>();
                    var q = new Queue<Vector2Int>(); q.Enqueue(s); seen.Add(s);
                    while (q.Count > 0)
                    {
                        var c = q.Dequeue(); cluster.Add(c);
                        foreach (var dd in dirs4) { var n = c + dd; if (gap.Contains(n) && seen.Add(n)) q.Enqueue(n); }
                    }
                    if (cluster.Count >= CapMinCluster) foreach (var c in cluster) keep.Add(c);
                    Debug.Log($"[Çatı] açık küme {cluster.Count} hücre, ~({cluster[0].x * CapCell:0},{cluster[0].y * CapCell:0}) {(cluster.Count >= CapMinCluster ? "kapatılıyor" : "atlandı")}");
                }
                if (keep.Count == 0) { Debug.Log("[Çatı] kapatılacak boşluk yok."); return; }

                // 3) bir hücre genişlet (tonoz ve duvarın üstüne biner, ince yarık kalmaz)
                var cells = new HashSet<Vector2Int>(keep);
                foreach (var c in keep)
                    for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                        cells.Add(c + new Vector2Int(dx, dz));

                // 4) köşe yükseklikleri: tonozun üstündeki köşeler tonoz yüzeyinde; açıktaki köşeler en yakın tonoz
                //    kenarından alınır ve komşularıyla yumuşatılır (duvar tarafında kapak duvarın yüzüne dayanır)
                var cornerY = new Dictionary<Vector2Int, float>();
                var fixedCorner = new HashSet<Vector2Int>();
                foreach (var c in cells)
                    foreach (var k in new[] { c, c + Vector2Int.right, c + Vector2Int.up, c + Vector2Int.one })
                    {
                        if (cornerY.ContainsKey(k)) continue;
                        float x = k.x * CapCell, z = k.y * CapCell;
                        if (Vaulted(x, z, out float y0)) { cornerY[k] = y0 + 0.03f; fixedCorner.Add(k); continue; }
                        float best = float.NaN;
                        for (float r = 0.25f; r <= 5f && float.IsNaN(best); r += 0.25f)
                        {
                            float sum = 0; int cnt = 0;
                            for (int a2 = 0; a2 < 24; a2++)
                            {
                                float ang = a2 * Mathf.PI * 2f / 24f;
                                if (Vaulted(x + Mathf.Cos(ang) * r, z + Mathf.Sin(ang) * r, out float yy)) { sum += yy; cnt++; }
                            }
                            if (cnt > 0) best = sum / cnt;
                        }
                        cornerY[k] = (float.IsNaN(best) ? 5f : best) + 0.03f;
                    }
                var free = new List<Vector2Int>();
                foreach (var k in cornerY.Keys) if (!fixedCorner.Contains(k)) free.Add(k);
                for (int it = 0; it < 12; it++)
                {
                    var next = new Dictionary<Vector2Int, float>();
                    foreach (var k in free)
                    {
                        float sum = cornerY[k]; int cnt = 1;
                        foreach (var dd in dirs4) if (cornerY.TryGetValue(k + dd, out float yn)) { sum += yn; cnt++; }
                        next[k] = sum / cnt;
                    }
                    foreach (var kv in next) cornerY[kv.Key] = kv.Value;
                }
                float CornerHeight(Vector2Int k) => Mathf.Clamp(cornerY[k], 4.0f, 6.2f);

                var tv = new List<Vector3>(); var tuv = new List<Vector2>(); var tt = new List<int>();
                var index = new Dictionary<Vector2Int, int>();
                int V(Vector2Int k)
                {
                    if (index.TryGetValue(k, out int i)) return i;
                    float x = k.x * CapCell, z = k.y * CapCell;
                    tv.Add(new Vector3(x, CornerHeight(k), z));
                    tuv.Add(new Vector2(x / 4f, z / 4f));   // tonozla aynı doku ölçeği
                    index[k] = tv.Count - 1;
                    return tv.Count - 1;
                }
                foreach (var c in cells)
                {
                    int a = V(c), b = V(c + Vector2Int.right), cc = V(c + Vector2Int.one), e = V(c + Vector2Int.up);
                    tt.AddRange(new[] { a, e, cc, a, cc, b });
                }
                var meshes = new List<Mesh>();
                var parent = new GameObject("CatiKapaklari").transform;
                parent.SetParent(root, false);

                var top = MakeMesh("CatiKapak_Ust", tv, tuv, tt);
                FixWinding(top, Vector3.up);
                meshes.Add(top);
                var topGo = Spawn("CatiKapak_Ust", parent, top, mats.kiremit, ShadowCastingMode.Off);
                topGo.GetComponent<MeshRenderer>().renderingLayerMask = 1u | ExteriorLayer;   // güneş sadece dış yüzü aydınlatır

                // alt yüz: içeriden bakınca tavan sıvası
                var bv = new List<Vector3>(tv.Count);
                foreach (var v in tv) bv.Add(v - Vector3.up * 0.04f);
                var bt = new List<int>(tt.Count);
                for (int i = 0; i < tt.Count; i += 3) bt.AddRange(new[] { tt[i], tt[i + 2], tt[i + 1] });
                var bottom = MakeMesh("CatiKapak_Alt", bv, tuv, bt);
                FixWinding(bottom, Vector3.down);
                meshes.Add(bottom);
                Spawn("CatiKapak_Alt", parent, bottom, mats.tonoz, ShadowCastingMode.Off);

                SaveMeshes(meshes, RoofCapMeshPath);
                Debug.Log($"[Çatı] {keep.Count} açık hücre kapatıldı ({cells.Count} kapak hücresi).");
            }
            finally
            {
                Physics.queriesHitBackfaces = backfaces;
                foreach (var g in temps) Object.DestroyImmediate(g);
                Physics.SyncTransforms();
            }
        }
    }
}
