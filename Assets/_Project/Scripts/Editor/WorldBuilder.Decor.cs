using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Süsler (Tools/decor_textures.py dokularıyla):
    /// - Türk bayrakları: sokak kemerlerinden iple asılı, hafif dalgalı, iki yüzlü (lambaya değmesin diye kemerin 1,15 m önünde).
    /// - Posterler: dükkân cephesi olmayan duvar parçalarına göz hizasında, çerçeveli.
    ///   Boş duvar, korniş çizgileri boyunca ışın atılarak bulunur: dükkân (HideSpot) ya da kapı değil, çarşı bloğu duvarı.
    /// - Duvar sıvası: çarşı bloklarına dünya ölçeğinde UV verilir (yatay 4 m'de bir tekrar, dikey 0-5 m) ve
    ///   kum rengi, hafif çatlaklı sıva dokusu (T_DuvarSiva) uygulanır. Kalem işi sadece tonoz/kubbelerde.
    /// Hepsi çarpıştırıcısız, birleştirilmiş mesh. Menü: GrandBazaar → World → Bayrak, Poster ve Çini Süslerini Kur
    /// (Kapalıçarşı Görünümünü Kur da sonunda bunu çağırır).
    /// </summary>
    public static partial class WorldBuilder
    {
        const string DecorTex = TexDir + "Decor/";
        const string DecorMeshPath = "Assets/_Project/Art/Generated/Decor_Meshes.asset";
        const string DecorRoot = "Susler";

        const float FlagH = 1.1f, FlagW = 1.65f;
        const float PosterW = 1.2f, PosterH = 1.5f, PosterCenterY = 2.0f;
        const float PanelY0 = 0.95f, PanelY1 = 3.45f, BandW = 0.09f;
        const int MaxPosters = 0;   // posterler artık dükkânsız duvarların nişlerinde (WorldBuilder.Walls), duvarla çakışmasın

        [MenuItem("GrandBazaar/World/Bayrak, Poster ve Çini Süslerini Kur")]
        public static void BuildDecorMenu()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
            var world = GameObject.Find(RootName);
            if (json == null || world == null) { Debug.LogError("[Süs] Önce Kapalıçarşı Görünümünü Kur."); return; }
            var data = JsonUtility.FromJson<VaultData>(json.text);
            BuildDecor(data, world.transform);
            EditorSceneManager.MarkSceneDirty(world.scene);
        }

        static void BuildDecor(VaultData d, Transform world)
        {
            var old = world.Find(DecorRoot);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(DecorRoot).transform;
            root.SetParent(world, false);
            var meshes = new List<Mesh>();

            foreach (string n in new[] { "T_Bayrak", "T_DuvarSiva", "T_Poster_PMGC" })
            {
                var imp = AssetImporter.GetAtPath(DecorTex + n + ".png") as TextureImporter;
                if (imp == null) continue;
                imp.wrapModeU = n == "T_DuvarSiva" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (n == "T_DuvarSiva") imp.anisoLevel = 8;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.anisoLevel = 4;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            var mFlag = Lit("M_Bayrak", DecorTex + "T_Bayrak.png", Color.white, 0.15f);
            mFlag.SetFloat("_Cull", 0f);
            mFlag.doubleSidedGI = true;
            EditorUtility.SetDirty(mFlag);
            var mRope = Lit("M_Ip", null, new Color(0.55f, 0.48f, 0.38f), 0.2f);   // açık kendir rengi
            mRope.SetFloat("_Cull", 0f);
            mRope.doubleSidedGI = true;
            EditorUtility.SetDirty(mRope);
            var mPoster = Lit("M_Poster", DecorTex + "T_Poster_PMGC.png", Color.white, 0.25f);
            Emissive(mPoster, DecorTex + "T_Poster_PMGC.png", new Color(0.25f, 0.25f, 0.25f));   // loş sokakta da okunsun
            var mFrame = Lit("M_PosterCerceve", null, new Color(0.16f, 0.1f, 0.06f), 0.3f);

            var batches = new Dictionary<Material, Batch>();
            Batch B(Material m) { if (!batches.TryGetValue(m, out var b)) batches[m] = b = new Batch(); return b; }

            int flags = BuildFlags(d, B(mFlag), B(mRope));
            BuildWallDecor(d, B(mPoster), B(mFrame), out int posters);
            int walls = PaintWalls(meshes);

            foreach (var kv in batches)
                Flush(ref kv.Value.part, root, kv.Key, meshes, kv.Value.v, kv.Value.uv, kv.Value.t, kv.Key.name.Replace("M_", ""));
            foreach (Transform c in root)
            {
                var mr = c.GetComponent<MeshRenderer>();
                if (mr != null) mr.shadowCastingMode = ShadowCastingMode.Off;
                if (c.name.StartsWith("Bayrak") && c.GetComponent<FlagWave>() == null) c.gameObject.AddComponent<FlagWave>();   // hafif dalgalanma
            }
            SaveMeshes(meshes, DecorMeshPath);
            Debug.Log($"[Süs] {flags} bayrak, {posters} poster, {walls} duvar bloğuna çatlaklı sıva.");
        }

        // ------------------------------------------------------------------ Bayraklar

        static int BuildFlags(VaultData d, Batch flag, Batch rope)
        {
            int count = 0, idx = 0;
            foreach (var arch in d.arches)
            {
                idx++;
                int n = arch.p.Length / 3;
                if (n < 3 || arch.span < 3f || arch.span > 12f) continue;
                uint h = Fnv("bayrak" + idx);
                if (h % 3 != 0) continue;   // her üç kemerden birinde
                var p = new Vector3[n];
                for (int k = 0; k < n; k++) p[k] = new Vector3(arch.p[3 * k], arch.p[3 * k + 1], arch.p[3 * k + 2]);
                Vector3 across = p[n - 1] - p[0]; across.y = 0; float span = across.magnitude; across /= span;
                Vector3 along = Vector3.Cross(Vector3.up, across).normalized;
                if (((h >> 4) & 1) == 1) along = -along;   // kemerin iki yanından birine
                Vector3 mid = (p[0] + p[n - 1]) * 0.5f; mid.y = 0;

                float crown = 0; foreach (var q in p) crown = Mathf.Max(crown, q.y);
                float underside = crown - ArchDepth;
                float top = Mathf.Min(underside - 0.55f, 5.4f);
                if (top - FlagH < 3.1f) continue;   // alçak kemerde oyuncunun başına gelmesin

                Vector3 c = mid + along * 1.15f;
                float w = Mathf.Min(FlagW, span * 0.55f), fh = w / 1.5f;
                // dalgalı bez: 10 dilim, normal yönde hafif sinüs
                int seg = 10;
                float phase = (h % 100) / 100f * 6.28f;
                int i0 = flag.v.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float t = s / (float)seg;
                    float wave = Mathf.Sin(t * 6.28f * 1.2f + phase) * 0.05f * t;
                    Vector3 x = c + across * (t - 0.5f) * w + along * wave;
                    flag.v.Add(x + Vector3.up * top);
                    flag.v.Add(x + Vector3.up * (top - fh));
                    flag.uv.Add(new Vector2(t, 1)); flag.uv.Add(new Vector2(t, 0));
                }
                for (int s = 0; s < seg; s++)
                {
                    int a = i0 + s * 2;
                    flag.t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
                // kemere çıkan iki ip
                Vector3 l = c - across * w * 0.5f + Vector3.up * top, r = c + across * w * 0.5f + Vector3.up * top;
                // üst çıta yok (siyah çubuk kötü duruyordu): bayrak köşelerinden doğrudan iple asılı
                foreach (var e in new[] { l, r })
                {
                    float off = Vector3.Dot(e - mid, across);
                    float ay = ArchY(p, mid, across, off) - ArchDepth + 0.05f;
                    Stick(rope, e, mid + across * off + Vector3.up * ay, 0.006f);
                }
                count++;
            }
            return count;
        }

        /// <summary>Kemer çizgisinin sokak ortasından 'off' metre yandaki yüksekliği.</summary>
        static float ArchY(Vector3[] p, Vector3 mid, Vector3 across, float off)
        {
            float best = p[0].y, bestD = float.MaxValue;
            for (int k = 0; k < p.Length - 1; k++)
            {
                float a = Vector3.Dot(p[k] - mid, across), b = Vector3.Dot(p[k + 1] - mid, across);
                if ((off - a) * (off - b) <= 0f && Mathf.Abs(b - a) > 1e-4f)
                    return Mathf.Lerp(p[k].y, p[k + 1].y, (off - a) / (b - a));
                float dd = Mathf.Abs(a - off);
                if (dd < bestD) { bestD = dd; best = p[k].y; }
            }
            return best;
        }

        /// <summary>İnce dikdörtgen çubuk (ip/çıta): kesit 'r' kalınlığında, iki dik düzlem.</summary>
        static void Stick(Batch b, Vector3 a, Vector3 e, float r)
        {
            Vector3 dir = (e - a).normalized;
            Vector3 s1 = Vector3.Cross(dir, Vector3.up); if (s1.sqrMagnitude < 1e-4f) s1 = Vector3.right; s1 = s1.normalized * r;
            Vector3 s2 = Vector3.Cross(dir, s1).normalized * r;
            foreach (var s in new[] { s1, s2 })
            {
                int i = b.v.Count;
                b.v.Add(a - s); b.v.Add(a + s); b.v.Add(e + s); b.v.Add(e - s);
                b.uv.Add(Vector2.zero); b.uv.Add(Vector2.right); b.uv.Add(Vector2.one); b.uv.Add(Vector2.up);
                // tek yön: iki yönlü üçgen normalleri sıfırlıyor, aydınlatmada NaN -> bloom'da dev beyaz leke. Malzeme çift taraflı.
                b.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
        }

        // ------------------------------------------------------------------ Duvar süsleri

        struct WallRun { public Vector3 a, b, n; public float len; }

        static void BuildWallDecor(VaultData d, Batch poster, Batch frame, out int posters)
        {
            posters = 0;
            Physics.SyncTransforms();
            var runs = FindEmptyWalls(d);
            runs.Sort((x, y) => Fnv($"{x.a.x:0.0}{x.a.z:0.0}").CompareTo(Fnv($"{y.a.x:0.0}{y.a.z:0.0}")));   // posterler çarşıya dağılsın
            foreach (var run in runs)
            {
                Vector3 dir = (run.b - run.a) / run.len;
                if (posters < MaxPosters && run.len >= PosterW + 0.3f && (posters < 8 || Fnv($"p{run.a.x:0.0}{run.a.z:0.0}") % 3 == 0))
                {
                    Vector3 c = (run.a + run.b) * 0.5f + run.n * 0.025f;
                    AddPoster(poster, frame, c, dir, run.n);
                    posters++;
                    continue;
                }
            }
        }

        static List<WallRun> FindEmptyWalls(VaultData d)
        {
            var list = new List<WallRun>();
            if (d.cornices == null) return list;
            const float step = 0.25f;
            for (int i = 0; i + 5 < d.cornices.Length; i += 6)
            {
                var a = new Vector3(d.cornices[i], 0, d.cornices[i + 1]);
                var b = new Vector3(d.cornices[i + 2], 0, d.cornices[i + 3]);
                var n = new Vector3(d.cornices[i + 4], 0, d.cornices[i + 5]).normalized;
                float len = Vector3.Distance(a, b);
                if (len < 1f) continue;
                Vector3 dir = (b - a) / len;
                float runStart = -1, runDist = 0; int runCount = 0;
                for (float s = step * 0.5f; s <= len; s += step)
                {
                    Vector3 p = a + dir * s;
                    bool ok = WallHit(p, n, out float dist);
                    // aynı düzlemde mi (köşe/girinti değişince parçayı kes)
                    if (ok && runStart >= 0 && Mathf.Abs(dist - runDist / runCount) > 0.06f) ok = false;
                    if (ok)
                    {
                        if (runStart < 0) { runStart = s; runDist = 0; runCount = 0; }
                        runDist += dist; runCount++;
                    }
                    if ((!ok || s + step > len) && runStart >= 0)
                    {
                        float end = ok ? s + step * 0.5f : s - step * 0.5f;
                        float avg = runDist / runCount;
                        float l = end - runStart - 0.3f;   // kenarlardan pay (dükkân kasası, köşe)
                        if (l >= 1.0f)
                        {
                            Vector3 face = -n * (avg - 1.2f);   // ışın 1,2 m önden atıldı
                            list.Add(new WallRun { a = a + dir * (runStart + 0.15f) + face, b = a + dir * (end - 0.15f) + face, n = n, len = l });
                        }
                        runStart = -1;
                        if (!ok && WallHit(p, n, out float d2)) { runStart = s; runDist = d2; runCount = 1; }
                    }
                }
            }
            return list;
        }

        /// <summary>Duvarın önünden (1,2 m) içeri ışın: çarşı bloğu duvarına mı çarpıyor (dükkân ya da kapı değil)? İki yükseklikte bakar.</summary>
        static bool WallHit(Vector3 p, Vector3 n, out float dist)
        {
            dist = 0;
            foreach (float y in new[] { 1.2f, 3.0f })
            {
                if (!Physics.Raycast(p + n * 1.2f + Vector3.up * y, -n, out var h, 2.2f, ~0, QueryTriggerInteraction.Ignore)) return false;
                if (h.collider.GetComponentInParent<HideSpot>() != null) return false;
                if (h.collider.GetComponentInParent<ZoneBarrier>() != null) return false;
                if (h.collider.transform.root.name != "Bazaar_Blocks") return false;
                if (Mathf.Abs(Vector3.Dot(h.normal, n)) < 0.9f) return false;
                if (y < 2f) dist = h.distance;
                else if (Mathf.Abs(h.distance - dist) > 0.05f) return false;   // eğik/girintili
            }
            return true;
        }

        const string WallMeshPath = "Assets/_Project/Art/Generated/Wall_Meshes.asset";

        /// <summary>
        /// Çarşı bloklarının görsel meshlerine dünya ölçeğinde UV verir (çarpıştırıcılar değişmez) ve kalem işi duvar
        /// sıva malzemesini uygular. Duvar: u = duvar boyunca metre / 4, v = yükseklik / 5. Üst yüz: xz / 4.
        /// Tekrar çalıştırılabilir (UV sadece konum ve normalden hesaplanır).
        /// </summary>
        static int PaintWalls(List<Mesh> unused)
        {
            var blocks = GameObject.Find("Bazaar_Blocks");
            if (blocks == null) return 0;
            var mat = Lit("M_DuvarSiva", DecorTex + "T_DuvarSiva.png", Color.white, 0.05f);
            var wallMeshes = new List<Mesh>();
            int count = 0;
            foreach (var mf in blocks.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh;
                if (src == null) continue;
                var t = mf.transform;
                var v = src.vertices;
                var nr = src.normals;
                if (nr == null || nr.Length != v.Length) { src.RecalculateNormals(); nr = src.normals; }
                var uv = new Vector2[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 w = t.TransformPoint(v[i]);
                    Vector3 n = t.TransformDirection(nr[i]).normalized;
                    if (Mathf.Abs(n.y) > 0.5f) { uv[i] = new Vector2(w.x / 4f, w.z / 4f); continue; }
                    Vector3 along = Vector3.Cross(Vector3.up, -new Vector3(n.x, 0, n.z).normalized);   // duvara bakanın sağı
                    uv[i] = new Vector2(Vector3.Dot(w, along) / 4f, w.y / 5f);
                }
                var m = new Mesh { name = "DuvarUV_" + mf.name };
                m.indexFormat = src.indexFormat;
                m.vertices = v;
                m.normals = nr;
                m.uv = uv;
                for (int sm = 0; sm < src.subMeshCount; sm++) { m.subMeshCount = src.subMeshCount; m.SetTriangles(src.GetTriangles(sm), sm); }
                m.RecalculateBounds();
                m.RecalculateTangents();
                wallMeshes.Add(m);
                mf.sharedMesh = m;
                var r = mf.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = mat;
                count++;
            }
            SaveMeshes(wallMeshes, WallMeshPath);
            return count;
        }

        static void AddPoster(Batch poster, Batch frame, Vector3 c, Vector3 dir, Vector3 n)
        {
            Vector3 x = dir * PosterW * 0.5f, y0 = Vector3.up * (PosterCenterY - PosterH * 0.5f), y1 = Vector3.up * (PosterCenterY + PosterH * 0.5f);
            Vector3 right = Vector3.Cross(Vector3.up, -n).normalized;   // duvara bakan kişinin sağı
            x = right * PosterW * 0.5f;
            WallQuad(poster, c - x + y0, c + x + y0, c + x + y1, c - x + y1, n, 0, 1, 0, 1);
            const float f = 0.05f;
            Vector3 fo = n * 0.012f, fx = right * f, fy = Vector3.up * f;
            WallQuad(frame, c - x - fx + y0 - fy + fo, c + x + fx + y0 - fy + fo, c + x + fx + y0 + fo, c - x - fx + y0 + fo, n, 0, 1, 0, 1);
            WallQuad(frame, c - x - fx + y1 + fo, c + x + fx + y1 + fo, c + x + fx + y1 + fy + fo, c - x - fx + y1 + fy + fo, n, 0, 1, 0, 1);
            WallQuad(frame, c - x - fx + y0 + fo, c - x + y0 + fo, c - x + y1 + fo, c - x - fx + y1 + fo, n, 0, 1, 0, 1);
            WallQuad(frame, c + x + y0 + fo, c + x + fx + y0 + fo, c + x + fx + y1 + fo, c + x + y1 + fo, n, 0, 1, 0, 1);
        }

        static void WallQuad(Batch b, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector3 n, float u0, float u1, float v0, float v1)
        {
            int i = b.v.Count;
            b.v.Add(bl); b.v.Add(br); b.v.Add(tr); b.v.Add(tl);
            b.uv.Add(new Vector2(u0, v0)); b.uv.Add(new Vector2(u1, v0)); b.uv.Add(new Vector2(u1, v1)); b.uv.Add(new Vector2(u0, v1));
            Tri(b, i, n);
        }

        static void Tri(Batch b, int i, Vector3 n)
        {
            Vector3 cr = Vector3.Cross(b.v[i + 1] - b.v[i], b.v[i + 2] - b.v[i]);
            if (Vector3.Dot(cr, n) > 0) b.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });   // ön yüz n tarafında
            else b.t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }
    }
}
