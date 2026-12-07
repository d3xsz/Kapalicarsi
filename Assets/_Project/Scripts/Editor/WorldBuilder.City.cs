using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Çarşının çevresine hafif şehir dokusu (sadece görünüm, kuşbakışı ve tanıtım görüntüleri için):
    /// - Çarşı yönüne hizalı sokak ızgarası, adaların kenarında 2–4 katlı renkli sıvalı evler, kiremit kırma çatılar.
    /// - Ada içlerinde birkaç ağaç; doğuda kurşun kubbeli, iki minareli bir cami silueti.
    /// Hepsi "Cevre_Sehir" altında, çarpıştırıcısız; güneş katmanında (dış ışık). Oynanışa etkisi yok.
    /// Kur: GrandBazaar → World → Çevre Şehri Kur. Kaldır: GrandBazaar → World → Çevre Şehri Kaldır.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string CityRoot = "Cevre_Sehir";
        const string CityMeshPath = "Assets/_Project/Art/Generated/City_Meshes.asset";
        const float CityRing = 150f;       // çarşıdan ne kadar uzağa kadar ev konur (m)
        const float CityMargin = 9f;       // çarşı duvarı ile ilk evler arası sokak
        const float BlockU = 36f, BlockV = 28f, Street = 7f;

        static readonly Color[] HouseColors =
        {
            new Color(0.95f, 0.9f, 0.78f), new Color(0.93f, 0.78f, 0.52f), new Color(0.93f, 0.76f, 0.72f),
            new Color(0.74f, 0.81f, 0.86f), new Color(0.97f, 0.96f, 0.93f), new Color(0.86f, 0.58f, 0.45f),
            new Color(0.77f, 0.83f, 0.71f)
        };

        [MenuItem("GrandBazaar/World/Çevre Şehri Kaldır")]
        public static void RemoveCity()
        {
            var old = GameObject.Find(CityRoot);
            if (old != null) Object.DestroyImmediate(old);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        [MenuItem("GrandBazaar/World/Çevre Şehri Kur")]
        public static void BuildCity()
        {
            RemoveCity();
            var blocks = GameObject.Find("Bazaar_Blocks");
            if (blocks == null) { Debug.LogError("[Şehir] Bazaar_Blocks yok."); return; }
            var root = new GameObject(CityRoot).transform;
            var meshes = new List<Mesh>();
            var rng = new System.Random(21);

            // --- çarşının dış sınırı (dışbükey zarf) ve ızgara yönü
            var pts = new List<Vector2>();
            // gerçek köşe noktaları (döndürülmüş blokların eksen hizalı kutuları duvar dışına taşar)
            foreach (var mf in blocks.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                foreach (var lv in mf.sharedMesh.vertices)
                {
                    var w = mf.transform.TransformPoint(lv);
                    pts.Add(new Vector2(w.x, w.z));
                }
            }
            var hull = ConvexHull(pts);
            Vector2 center = Vector2.zero;
            foreach (var p in hull) center += p;
            center /= hull.Count;

            Vector3 u = Vector3.right;
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
            if (json != null)
            {
                var data = JsonUtility.FromJson<VaultData>(json.text);
                if (data.halls != null && data.halls.Length > 0)
                {
                    u = new Vector3(data.halls[0].ux, 0, data.halls[0].uz).normalized;
                    if (Mathf.Abs(u.x) < Mathf.Abs(u.z)) u = new Vector3(-u.z, 0, u.x);   // uzun ekseni doğu-batıya yakın al
                    if (u.x < 0) u = -u;
                }
            }
            Vector3 v = new Vector3(-u.z, 0, u.x);

            // --- malzemeler
            var wallMats = new Material[HouseColors.Length];
            for (int i = 0; i < wallMats.Length; i++)
                wallMats[i] = Lit($"M_Ev_{i}", TexDir + "T_EvCephe.png", HouseColors[i], 0.08f);
            var roofMat = Lit("M_EvCati", TexDir + "T_Kiremit.png", new Color(0.92f, 0.9f, 0.88f), 0.15f);
            var leadMat = Lit("M_CamiKursun", TexDir + "T_Kursun.png", new Color(0.88f, 0.9f, 0.93f), 0.4f);
            var stoneMat = Lit("M_CamiTas", TexDir + "T_Siva.png", new Color(0.93f, 0.91f, 0.86f), 0.1f);
            var leafMat = Lit("M_AgacYaprak", null, new Color(0.3f, 0.45f, 0.24f), 0.05f);
            var barkMat = Lit("M_AgacGovde", null, new Color(0.35f, 0.25f, 0.18f), 0.05f);
            var groundMat = Lit("M_SehirZemin", TexDir + "T_Zemin.png", new Color(0.8f, 0.78f, 0.74f), 0.2f);
            groundMat.mainTextureScale = new Vector2(800, 800);
            var streetMat = Lit("M_SokakZemin", TexDir + "T_Zemin.png", new Color(0.8f, 0.78f, 0.74f), 0.2f);
            streetMat.mainTextureScale = Vector2.one;

            // --- zemin (çarşı zemininin hemen altında, geniş)
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "SehirZemin";
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.transform.SetParent(root, false);
            ground.transform.position = new Vector3(center.x, -0.05f, center.y);
            ground.transform.localScale = new Vector3(320, 1, 320);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            // çarşı duvarının dışında kalan iç zemini (güneş almayan) örten sokak zemini: 1 m ızgara, zarf dışındaki hücreler
            {
                var gb = new Batch();
                float ext = 40f;
                Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
                foreach (var p in hull) { mn = Vector2.Min(mn, p); mx = Vector2.Max(mx, p); }
                for (float x = mn.x - ext; x < mx.x + ext; x += 1f)
                for (float z = mn.y - ext; z < mx.y + ext; z += 1f)
                {
                    if (HullDistance(hull, new Vector2(x + 0.5f, z + 0.5f)) < 0.6f) continue;
                    int i = gb.v.Count;
                    gb.v.Add(new Vector3(x, 0.02f, z)); gb.v.Add(new Vector3(x + 1, 0.02f, z));
                    gb.v.Add(new Vector3(x + 1, 0.02f, z + 1)); gb.v.Add(new Vector3(x, 0.02f, z + 1));
                    gb.uv.Add(new Vector2(x, z) / 2.5f); gb.uv.Add(new Vector2(x + 1, z) / 2.5f);
                    gb.uv.Add(new Vector2(x + 1, z + 1) / 2.5f); gb.uv.Add(new Vector2(x, z + 1) / 2.5f);
                    AddFaced(gb, i, i + 1, i + 2, Vector3.up); AddFaced(gb, i, i + 2, i + 3, Vector3.up);
                    if (gb.v.Count > 60000) Flush(ref gb.part, root, streetMat, meshes, gb.v, gb.uv, gb.t, "SokakZemin");
                }
                Flush(ref gb.part, root, streetMat, meshes, gb.v, gb.uv, gb.t, "SokakZemin");
            }

            // --- cami (doğu tarafı, çarşının kuzeydoğusu)
            float maxU = float.MinValue, maxV = float.MinValue;
            foreach (var p in hull)
            {
                var d = new Vector3(p.x - center.x, 0, p.y - center.y);
                maxU = Mathf.Max(maxU, Vector3.Dot(d, u));
                maxV = Mathf.Max(maxV, Vector3.Dot(d, v));
            }
            Vector3 c3 = new Vector3(center.x, 0, center.y);
            Vector3 mosque = c3 + u * (maxU + CityMargin + 30f) + v * (maxV * 0.45f);
            BuildMosque(root, mosque, u, v, stoneMat, leadMat, roofMat);

            // --- ızgara: adalar, kenarlarda evler
            var batches = new Dictionary<Material, Batch>();
            Batch B(Material m) { if (!batches.TryGetValue(m, out var b)) batches[m] = b = new Batch(); return b; }
            var treeRoot = new GameObject("Agaclar").transform;
            treeRoot.SetParent(root, false);
            var cyl = Resources.GetBuiltinResource<Mesh>("New-Cylinder.fbx");
            var sph = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            float pu = BlockU + Street, pv = BlockV + Street;
            int nu = Mathf.CeilToInt((maxU + CityRing) / pu), nv = Mathf.CeilToInt((maxV + CityRing) / pv);
            int houses = 0, trees = 0;
            for (int gi = -nu; gi <= nu; gi++)
            for (int gj = -nv; gj <= nv; gj++)
            {
                Vector3 bc = c3 + u * (gi * pu + Street / 2) + v * (gj * pv + Street / 2);
                if (HullDistance(hull, new Vector2(bc.x, bc.z)) > CityRing) continue;
                if (Vector3.Distance(bc, mosque) < 48f) continue;
                var placed = new List<Vector2[]>();
                for (int side = 0; side < 4; side++)
                {
                    // kenar: başlangıç köşesi, boyunca yön, içe doğru yön, uzunluk
                    Vector3 along, inward, start; float len, depthMax;
                    switch (side)
                    {
                        case 0: along = u; inward = v; start = bc - u * BlockU / 2 - v * BlockV / 2; len = BlockU; depthMax = BlockV / 2; break;
                        case 1: along = v; inward = -u; start = bc + u * BlockU / 2 - v * BlockV / 2; len = BlockV; depthMax = BlockU / 2; break;
                        case 2: along = -u; inward = -v; start = bc + u * BlockU / 2 + v * BlockV / 2; len = BlockU; depthMax = BlockV / 2; break;
                        default: along = -v; inward = u; start = bc - u * BlockU / 2 + v * BlockV / 2; len = BlockV; depthMax = BlockU / 2; break;
                    }
                    float t = 0;
                    while (t < len - 4f)
                    {
                        float w = Mathf.Min(6f + (float)rng.NextDouble() * 4f, len - t);
                        float d = Mathf.Min(9f + (float)rng.NextDouble() * 3f, depthMax - 1f);
                        Vector3 hc = start + along * (t + w / 2) + inward * (d / 2);
                        t += w;
                        var poly = Rect2D(hc, along, inward, w / 2, d / 2);
                        bool ok = true;
                        foreach (var q in poly)
                            if (HullDistance(hull, q) < CityMargin) { ok = false; break; }
                        if (!ok || Vector3.Distance(hc, mosque) < 46f) continue;
                        foreach (var other in placed)
                            if (Overlap(poly, other)) { ok = false; break; }
                        if (!ok) continue;
                        placed.Add(poly);
                        int floors = 2 + rng.Next(3);
                        float h = floors * 3f + 0.4f;
                        AddHouse(B(wallMats[rng.Next(wallMats.Length)]), B(roofMat), hc, along, inward, w, d, h);
                        houses++;
                    }
                }
                // ada içi: 0-2 ağaç
                int nt = rng.Next(3);
                for (int k = 0; k < nt; k++)
                {
                    Vector3 tp = bc + u * ((float)rng.NextDouble() - 0.5f) * 8f + v * ((float)rng.NextDouble() - 0.5f) * 4f;
                    if (HullDistance(hull, new Vector2(tp.x, tp.z)) < CityMargin) continue;
                    float s = 0.8f + (float)rng.NextDouble() * 0.5f;
                    var tr = new GameObject($"Agac_{trees++}").transform;
                    tr.SetParent(treeRoot, false);
                    tr.position = tp;
                    Child(tr, "Govde", cyl, barkMat, new Vector3(0, 2f * s, 0), new Vector3(0.4f, 2f * s, 0.4f) );
                    Child(tr, "Tac", sph, leafMat, new Vector3(0, 5f * s, 0), new Vector3(5f, 4.2f, 5f) * s);
                }
            }
            var housesRoot = new GameObject("Evler").transform;
            housesRoot.SetParent(root, false);
            foreach (var kv in batches)
                Flush(ref kv.Value.part, housesRoot, kv.Key, meshes, kv.Value.v, kv.Value.uv, kv.Value.t, kv.Key.name.Replace("M_", ""));

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.renderingLayerMask = 1u | ExteriorLayer;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.gameObject.isStatic = true;
            }
            root.gameObject.AddComponent<CityVisibility>();   // oyunda sadece kamera çatı üstündeyken çizilir
            SaveMeshes(meshes, CityMeshPath);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Debug.Log($"[Şehir] {houses} ev, {trees} ağaç, 1 cami kuruldu.");
        }

        // ------------------------------------------------------------------ ev

        static void AddHouse(Batch walls, Batch roof, Vector3 c, Vector3 a, Vector3 n, float w, float d, float h)
        {
            Vector3 ha = a * (w / 2), hn = n * (d / 2), up = Vector3.up;
            Vector3 p00 = c - ha - hn, p10 = c + ha - hn, p11 = c + ha + hn, p01 = c - ha + hn;
            // dört cephe (u: yatay metre / 3, v: kat)
            WallQuad(walls, p00, p10, h, -n);
            WallQuad(walls, p10, p11, h, a);
            WallQuad(walls, p11, p01, h, n);
            WallQuad(walls, p01, p00, h, -a);

            // kırma çatı, saçak 0,4 m
            const float o = 0.4f;
            float W = w + 2 * o, D = d + 2 * o;
            Vector3 e00 = c - a * (W / 2) - n * (D / 2) + up * h, e10 = c + a * (W / 2) - n * (D / 2) + up * h;
            Vector3 e11 = c + a * (W / 2) + n * (D / 2) + up * h, e01 = c - a * (W / 2) + n * (D / 2) + up * h;
            float rh = 0.33f * Mathf.Min(W, D);
            Vector3 top = c + up * (h + rh);
            Vector3 r0, r1;
            if (W >= D) { r0 = top - a * ((W - D) / 2); r1 = top + a * ((W - D) / 2); }
            else { r0 = top - n * ((D - W) / 2); r1 = top + n * ((D - W) / 2); }
            Vector3 cc = c + up * h;
            if (W >= D)
            {
                RoofQuad(roof, e00, e10, r1, r0, cc);
                RoofQuad(roof, e11, e01, r0, r1, cc);
                RoofTri(roof, e01, e00, r0, cc);
                RoofTri(roof, e10, e11, r1, cc);
            }
            else
            {
                RoofQuad(roof, e10, e11, r1, r0, cc);
                RoofQuad(roof, e01, e00, r0, r1, cc);
                RoofTri(roof, e00, e10, r0, cc);
                RoofTri(roof, e11, e01, r1, cc);
            }
        }

        static void WallQuad(Batch b, Vector3 a, Vector3 c, float h, Vector3 facing)
        {
            float len = Vector3.Distance(a, c);
            int i = b.v.Count;
            b.v.Add(a); b.v.Add(c); b.v.Add(c + Vector3.up * h); b.v.Add(a + Vector3.up * h);
            float u1 = Mathf.Max(1, Mathf.Round(len / 3f));
            b.uv.Add(new Vector2(0, 0)); b.uv.Add(new Vector2(u1, 0)); b.uv.Add(new Vector2(u1, h / 3f)); b.uv.Add(new Vector2(0, h / 3f));
            AddFaced(b, i, i + 1, i + 2, facing); AddFaced(b, i, i + 2, i + 3, facing);
        }

        static void RoofQuad(Batch b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 houseCenter)
        {
            int i = b.v.Count;
            foreach (var p in new[] { p0, p1, p2, p3 }) { b.v.Add(p); b.uv.Add(new Vector2(p.x / 4f + p.y / 4f, p.z / 4f)); }
            Vector3 facing = ((p0 + p1 + p2 + p3) / 4 - houseCenter).normalized + Vector3.up * 0.5f;
            AddFaced(b, i, i + 1, i + 2, facing); AddFaced(b, i, i + 2, i + 3, facing);
        }

        static void RoofTri(Batch b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 houseCenter)
        {
            int i = b.v.Count;
            foreach (var p in new[] { p0, p1, p2 }) { b.v.Add(p); b.uv.Add(new Vector2(p.x / 4f + p.y / 4f, p.z / 4f)); }
            Vector3 facing = ((p0 + p1 + p2) / 3 - houseCenter).normalized + Vector3.up * 0.5f;
            AddFaced(b, i, i + 1, i + 2, facing);
        }

        static void AddFaced(Batch b, int i0, int i1, int i2, Vector3 facing)
        {
            var n = Vector3.Cross(b.v[i1] - b.v[i0], b.v[i2] - b.v[i0]);
            if (Vector3.Dot(n, facing) >= 0) b.t.AddRange(new[] { i0, i1, i2 });
            else b.t.AddRange(new[] { i0, i2, i1 });
        }

        // ------------------------------------------------------------------ cami

        static void BuildMosque(Transform root, Vector3 pos, Vector3 u, Vector3 v, Material stone, Material lead, Material roof)
        {
            var m = new GameObject("Cami").transform;
            m.SetParent(root, false);
            m.SetPositionAndRotation(pos, Quaternion.LookRotation(v, Vector3.up));   // yerel x = u yönünün tersi olabilir, simetrik
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var cyl = Resources.GetBuiltinResource<Mesh>("New-Cylinder.fbx");
            var sph = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            var cone = ConeMesh(16);

            Child(m, "Avlu", cube, stone, new Vector3(0, 0.25f, 0), new Vector3(62, 0.5f, 50));
            // harim (ana mekân) ve kubbe
            Child(m, "Harim", cube, stone, new Vector3(0, 8f, 6f), new Vector3(32, 16, 32));
            Child(m, "Kasnak", cyl, stone, new Vector3(0, 17.5f, 6f), new Vector3(27, 1.5f, 27));
            Child(m, "Kubbe", sph, lead, new Vector3(0, 19f, 6f), new Vector3(26, 22, 26));
            Child(m, "Alem", cyl, lead, new Vector3(0, 31f, 6f), new Vector3(0.3f, 1.2f, 0.3f));
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
            {
                var p = new Vector3(sx * 14.5f, 17.5f, 6f + sz * 14.5f);
                Child(m, "Agirlik", cyl, stone, p, new Vector3(2.4f, 2f, 2.4f));
                Child(m, "AgirlikKubbe", sph, lead, p + Vector3.up * 2f, new Vector3(2.4f, 2f, 2.4f));
            }
            // son cemaat yeri / avlu revakları: küçük kubbeler
            Child(m, "Revak", cube, stone, new Vector3(0, 3.5f, -17f), new Vector3(32, 7, 12));
            for (int i = 0; i < 5; i++)
                Child(m, "RevakKubbe", sph, lead, new Vector3(-12.8f + i * 6.4f, 7f, -17f), new Vector3(5.6f, 3.6f, 5.6f));
            // iki minare
            foreach (var sx in new[] { -1f, 1f })
            {
                var b = new Vector3(sx * 18.5f, 0, -22f);
                Child(m, "Minare", cyl, stone, b + Vector3.up * 22f, new Vector3(2.6f, 22f, 2.6f));
                Child(m, "Serefe", cyl, stone, b + Vector3.up * 34f, new Vector3(3.8f, 0.4f, 3.8f));
                Child(m, "Serefe2", cyl, stone, b + Vector3.up * 40f, new Vector3(3.4f, 0.35f, 3.4f));
                Child(m, "Kulah", cone, lead, b + Vector3.up * 44f, new Vector3(2.7f, 8f, 2.7f));
            }
        }

        static Mesh ConeMesh(int seg)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                v.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f)); uv.Add(new Vector2(i / (float)seg, 0));
                v.Add(new Vector3(0, 1, 0)); uv.Add(new Vector2(i / (float)seg, 1));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2;
                Vector3 n = Vector3.Cross(v[a + 2] - v[a], v[a + 1] - v[a]);
                Vector3 mid = (v[a] + v[a + 2]) * 0.5f;
                if (Vector3.Dot(n, new Vector3(mid.x, 0, mid.z)) >= 0) t.AddRange(new[] { a, a + 2, a + 1 });
                else t.AddRange(new[] { a, a + 1, a + 2 });
            }
            return MakeMesh("MinareKulah", v, uv, t);
        }

        // ------------------------------------------------------------------ 2B geometri

        static List<Vector2> ConvexHull(List<Vector2> p)
        {
            p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                for (int i = 0; i < p.Count; i++)
                {
                    var q = pass == 0 ? p[i] : p[p.Count - 1 - i];
                    while (h.Count >= start + 2 && Cross(h[h.Count - 2], h[h.Count - 1], q) <= 0) h.RemoveAt(h.Count - 1);
                    h.Add(q);
                }
                h.RemoveAt(h.Count - 1);
            }
            return h;   // saat yönünün tersi
        }

        /// <summary>Dışbükey zarfa uzaklık: dışarıda pozitif, içeride negatif.</summary>
        static float HullDistance(List<Vector2> hull, Vector2 q)
        {
            float best = float.MaxValue;
            bool inside = true;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i], b = hull[(i + 1) % hull.Count];
                Vector2 ab = b - a;
                float cross = ab.x * (q.y - a.y) - ab.y * (q.x - a.x);
                if (cross < 0) inside = false;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
            }
            return inside ? -best : best;
        }

        static Vector2[] Rect2D(Vector3 c, Vector3 a, Vector3 n, float ha, float hn)
        {
            Vector3[] p = { c - a * ha - n * hn, c + a * ha - n * hn, c + a * ha + n * hn, c - a * ha + n * hn };
            return new[] { new Vector2(p[0].x, p[0].z), new Vector2(p[1].x, p[1].z), new Vector2(p[2].x, p[2].z), new Vector2(p[3].x, p[3].z) };
        }

        /// <summary>İki dışbükey dörtgen çakışıyor mu (ayırıcı eksen testi, 0,3 m tolerans).</summary>
        static bool Overlap(Vector2[] a, Vector2[] b)
        {
            foreach (var poly in new[] { a, b })
                for (int i = 0; i < poly.Length; i++)
                {
                    Vector2 e = poly[(i + 1) % poly.Length] - poly[i];
                    Vector2 ax = new Vector2(-e.y, e.x).normalized;
                    float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
                    foreach (var p in a) { float d = Vector2.Dot(p, ax); minA = Mathf.Min(minA, d); maxA = Mathf.Max(maxA, d); }
                    foreach (var p in b) { float d = Vector2.Dot(p, ax); minB = Mathf.Min(minB, d); maxB = Mathf.Max(maxB, d); }
                    if (maxA < minB + 0.3f || maxB < minA + 0.3f) return false;
                }
            return true;
        }
    }
}
