using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// World design: Kapalıçarşı görünümünü kurar (Tools/vault_build.py ve Tools/textures_build.py çıktılarından).
    /// - Tonozlu tavan (içi kalem işi sıva, dışı kurşun), tavan pencereleri (ışık huzmesi + spot ışık)
    /// - Kırmızı-beyaz almaşık kemerler, kemerlerden sarkan çini lambalar (nokta ışık)
    /// - Taş zemin, sıvalı bloklar, ortam ışığı, sis ve post-process
    /// Hepsi "World_Kapalicarsi" altında; tekrar kurunca eskisi silinir. Sadece iç tonoza çarpıştırıcı eklenir
    /// (kamera tavanın dışına çıkmasın diye); oyuncu ve NPC tavana ulaşamaz, NavMesh yeniden pişirilmez.
    /// Sıra: Tools/vault_build.py, Tools/textures_build.py, Tools/shop_textures.py, sonra bu menü.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string DataPath = "Assets/_Project/Data/Vaults.json";
        const string TexDir = "Assets/_Project/Art/Textures/";
        const string MatDir = "Assets/_Project/Materials/World/";
        const string MeshPath = "Assets/_Project/Art/Generated/World_Meshes.asset";
        const string ProfilePath = "Assets/_Project/Settings/World_Volume.asset";
        const string RootName = "World_Kapalicarsi";

        const int Chunk = 40;
        const float ArchDepth = 0.45f;
        const float ArchHalfWidth = 0.3f;
        const float ArchStone = 1.2f;   // bir kırmızı + bir beyaz taş uzunluğu (m)
        const float RoofOuterOffset = 0.25f;

        [Serializable] class Sky { public float x, z, y, r; }
        [Serializable] class Arch { public float[] p; public float span; }
        [Serializable] class Lamp { public float x, z, y; }
        [Serializable]
        class VaultData
        {
            public float cell; public int cols, rows; public float originX, originZ;
            public float @base;
            public float[] heights;
            public float[] cornices;   // 6'lı gruplar: ax, az, bx, bz, nx, nz
            public Sky[] skylights; public Arch[] arches; public Lamp[] lamps;
            public Hall[] halls;
        }

        [Serializable]
        class Hall
        {
            public float cx, cz, ux, uz, lu, lv, spring;
            public int nu, nv;
            public float[] piers;   // x, z çiftleri
        }

        static readonly Color[] LampColors =
        {
            new Color(1f, 0.62f, 0.25f), new Color(1f, 0.35f, 0.2f), new Color(0.35f, 0.55f, 1f),
            new Color(0.4f, 0.9f, 0.5f), new Color(1f, 0.8f, 0.4f), new Color(0.9f, 0.4f, 0.8f)
        };

        [MenuItem("GrandBazaar/World/Kapalıçarşı Görünümünü Kur")]
        public static void Build()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
            if (json == null) { Debug.LogError("[World] " + DataPath + " yok. Önce Tools/vault_build.py çalıştır."); return; }
            var data = JsonUtility.FromJson<VaultData>(json.text);

            var old = GameObject.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(RootName);

            var mats = Materials();
            var meshes = new List<Mesh>();
            streetArchCount = data.arches.Length;   // BuildHalls bedesten kemerlerini sona ekler

            BuildHalls(data, root.transform, mats, meshes);   // kemer/lamba/pencere listelerine de ekler
            BuildRoof(data, root.transform, mats, meshes);
            BuildArches(data, root.transform, mats, meshes);
            BuildCornices(data, root.transform, mats, meshes);
            BuildSkylights(data, root.transform, mats, meshes);
            BuildLamps(data, root.transform, mats, meshes);
            DecorateShops(root.transform, meshes);
            DecorateShops3D(root.transform, meshes);
            DecorateBareWalls(root.transform, mats, meshes);   // dükkânsız duvarlar: ayak, kemerli niş, aplik, eşya (çarpıştırıcılı)
            BuildBlockRoofs(root.transform, mats, meshes);
            CapRoofGaps(root.transform, mats);   // dış duvar ile tonoz arasındaki açık şeritler
            MarkExterior(root.transform);
            SaveMeshes(meshes);
            ApplySurfaces(mats);
            BuildDecor(data, root.transform);   // bayrak, poster, duvar kalem işi (ApplySurfaces'tan sonra: duvar malzemesini değiştirir)
            ApplyLighting();
            BakeReflectionProbes();   // ~1 dk: zemin vitrin ve fenerleri yansıtsın

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"[World] Kuruldu: {meshes.Count} mesh, {data.skylights.Length} pencere, {data.arches.Length} kemer, {data.lamps.Length} lamba.");
        }

        // ------------------------------------------------------------------ Malzemeler

        class Mats { public Material tonoz, kursun, kiremit, kemer, zemin, siva, lamba, zincir, isik, pencere, cerceve, korinis, bordur; }

        static Mats Materials()
        {
            Directory.CreateDirectory(MatDir);
            ImportSettings();
            var m = new Mats
            {
                tonoz = Lit("M_Tonoz", TexDir + "T_TavanSiva.png", Color.white, 0.08f),
                bordur = Lit("M_Bordur", TexDir + "T_Bordur.png", Color.white, 0.08f),
                kursun = Lit("M_Kursun", TexDir + "T_Kursun.png", new Color(0.92f, 0.93f, 0.95f), 0.4f),
                kiremit = Lit("M_Kiremit", TexDir + "T_Kiremit.png", Color.white, 0.15f),
                kemer = Lit("M_Kemer", TexDir + "T_Kemer.png", Color.white, 0.12f),
                zemin = Lit("M_Zemin", TexDir + "T_Zemin.png", new Color(1f, 0.9f, 0.76f), 0.45f),   // sıcak taş, fenerleri hafif yansıtır
                siva = Lit("M_Siva", TexDir + "T_Siva.png", Color.white, 0.05f),
                zincir = Lit("M_Zincir", null, new Color(0.18f, 0.14f, 0.1f), 0.6f),
                cerceve = Lit("M_PencereCerceve", TexDir + "T_Kemer.png", new Color(0.95f, 0.9f, 0.82f), 0.1f),
                lamba = Lit("M_Lamba", TexDir + "T_Cini.png", Color.white, 0.7f),
                korinis = Lit("M_Kornis", TexDir + "T_Siva.png", new Color(0.78f, 0.72f, 0.62f), 0.1f),
            };
            m.kursun.SetFloat("_Metallic", 0.3f);
            // Çatılar dışarıdan güneşte görünsün diye hafif kendi ışığı (güneş içeriyi aydınlatmasın diye kısık).
            Emissive(m.kursun, TexDir + "T_Kursun.png", new Color(0.12f, 0.12f, 0.12f));
            Emissive(m.kiremit, TexDir + "T_Kiremit.png", new Color(0.12f, 0.12f, 0.12f));
            Emissive(m.lamba, TexDir + "T_Cini.png", new Color(2.2f, 2.0f, 1.8f));
            // pencere: bloom eşiğinin hemen üstünde (uzaktan büyük hale yapmasın)
            m.pencere = Unlit("M_PencereGok", null, new Color(1.45f, 1.4f, 1.3f), false);
            m.isik = BeamMaterial();
            m.zemin.mainTextureScale = new Vector2(100f, 91.5f);   // 200 x 183 m zemin, 2 m'lik döşeme
            return m;
        }

        /// <summary>Işık huzmesi: GrandBazaar/LightBeam (yandan bakınca ve uzaklaştıkça söner; üst üste binip parlamaz).</summary>
        static Material BeamMaterial()
        {
            var mat = LoadOrCreate("M_IsikHuzmesi", "GrandBazaar/LightBeam");
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "T_Isik.png"));
            mat.SetColor("_BaseColor", new Color(1f, 0.93f, 0.78f, 0.13f));
            mat.SetFloat("_FadeStart", 10f);
            mat.SetFloat("_FadeEnd", 26f);
            mat.SetFloat("_NearFade", 2.5f);
            mat.SetFloat("_EdgePower", 1.5f);
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void ImportSettings()
        {
            foreach (string name in new[] { "T_Zemin", "T_Siva", "T_Tavan", "T_TavanSiva", "T_Bordur", "T_Kemer", "T_Cini", "T_Isik", "T_Kiremit", "T_Kursun" })
            {
                var imp = AssetImporter.GetAtPath(TexDir + name + ".png") as TextureImporter;
                if (imp == null) continue;
                imp.wrapMode = name == "T_Isik" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.alphaIsTransparency = name == "T_Isik";
                imp.anisoLevel = name == "T_Zemin" ? 8 : 2;
                imp.SaveAndReimport();
            }
        }

        static Material Lit(string name, string tex, Color color, float smooth)
        {
            var mat = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", 0f);
            var t = tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(tex) : null;
            mat.SetTexture("_BaseMap", t);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Emissive(Material mat, string tex, Color hdr)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(tex) : null);
            mat.SetColor("_EmissionColor", hdr);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
        }

        static Material Unlit(string name, string tex, Color color, bool additive)
        {
            var mat = LoadOrCreate(name, "Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(tex) : null);
            if (additive)
            {
                mat.SetFloat("_Surface", 1);
                mat.SetFloat("_Blend", 2);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.One);
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_ZWrite", 0);
                mat.SetFloat("_Cull", 0);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material LoadOrCreate(string name, string shader)
        {
            string path = MatDir + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader.name != shader) mat.shader = Shader.Find(shader);
            return mat;
        }

        // ------------------------------------------------------------------ Tavan

        static void BuildRoof(VaultData d, Transform root, Mats mats, List<Mesh> meshes)
        {
            var parent = new GameObject("Tonozlar").transform;
            parent.SetParent(root, false);
            int vc = d.cols + 1;
            float H(int i, int j) => d.heights[j * vc + i];

            bool InHole(float x, float z)
            {
                foreach (var s in d.skylights)
                    if ((s.x - x) * (s.x - x) + (s.z - z) * (s.z - z) < s.r * s.r) return true;
                return false;
            }

            for (int cj = 0; cj < d.rows; cj += Chunk)
            for (int ci = 0; ci < d.cols; ci += Chunk)
            {
                var verts = new List<Vector3>();
                var uvs = new List<Vector2>();
                var tris = new List<int>();
                var index = new Dictionary<int, int>();
                int V(int i, int j)
                {
                    int key = j * vc + i;
                    if (index.TryGetValue(key, out int k)) return k;
                    float x = d.originX + i * d.cell, z = d.originZ + j * d.cell;
                    float y = H(i, j);
                    if (SnapOutOfHall(d, ref x, ref z, out Vector3 outw))   // bedesten sınırında düz kenar
                    {
                        // yükseklik: sınırın hemen dışındaki sokak tavanı (geçiş duvarıyla aynı)
                        y = StreetHeight(d, x + outw.x * 0.6f, z + outw.z * 0.6f);
                    }
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(x / 4f, z / 4f));
                    index[key] = verts.Count - 1;
                    return verts.Count - 1;
                }

                for (int j = cj; j < Mathf.Min(cj + Chunk, d.rows); j++)
                for (int i = ci; i < Mathf.Min(ci + Chunk, d.cols); i++)
                {
                    if (H(i, j) < 0 || H(i + 1, j) < 0 || H(i, j + 1) < 0 || H(i + 1, j + 1) < 0) continue;
                    float cx = d.originX + (i + 0.5f) * d.cell, cz = d.originZ + (j + 0.5f) * d.cell;
                    if (InHole(cx, cz)) continue;
                    if (AllInHall(d, i, j)) continue;   // bedesten içi kubbelerle örtülür
                    int a = V(i, j), b = V(i + 1, j), c = V(i + 1, j + 1), e = V(i, j + 1);
                    // içeriden (aşağıdan) bakınca ön yüz: normal aşağı
                    tris.AddRange(new[] { a, b, c, a, c, e });
                }
                if (tris.Count == 0) continue;

                var inner = MakeMesh($"Tonoz_{ci}_{cj}", verts, uvs, tris);
                FixWinding(inner, Vector3.down);
                meshes.Add(inner);
                var innerGo = Spawn($"Tonoz_{ci}_{cj}", parent, inner, mats.tonoz, ShadowCastingMode.Off);
                // Kamera çarpışması için (üçüncü şahıs kamera tavanın dışına çıkmasın). Oyuncu/NPC tavana ulaşamaz.
                innerGo.AddComponent<MeshCollider>().sharedMesh = inner;

                // dış yüz (kuşbakışı görünüm için kurşun kaplama), biraz yukarıda, normal yukarı
                var outerVerts = new List<Vector3>(verts.Count);
                foreach (var v in verts) outerVerts.Add(v + Vector3.up * RoofOuterOffset);
                var outerTris = new List<int>(tris.Count);
                for (int t = 0; t < tris.Count; t += 3) outerTris.AddRange(new[] { tris[t], tris[t + 2], tris[t + 1] });
                var outer = MakeMesh($"Kursun_{ci}_{cj}", outerVerts, uvs, outerTris);
                FixWinding(outer, Vector3.up);
                meshes.Add(outer);
                Spawn($"Kiremit_{ci}_{cj}", parent, outer, mats.kiremit, ShadowCastingMode.Off);
            }
        }

        // ------------------------------------------------------------------ Kemerler

        static void BuildArches(VaultData d, Transform root, Mats mats, List<Mesh> meshes)
        {
            var parent = new GameObject("Kemerler").transform;
            parent.SetParent(root, false);
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var bv = new List<Vector3>();
            var buv = new List<Vector2>();
            var bt = new List<int>();
            int part = 0, bpart = 0;
            var bparent = new GameObject("Bordurler").transform;
            bparent.SetParent(root, false);

            foreach (var arch in d.arches)
            {
                int n = arch.p.Length / 3;
                if (n < 3) continue;
                var p = new Vector3[n];
                for (int k = 0; k < n; k++) p[k] = new Vector3(arch.p[3 * k], arch.p[3 * k + 1] - 0.03f, arch.p[3 * k + 2]);
                Vector3 across = p[n - 1] - p[0]; across.y = 0; across.Normalize();
                Vector3 along = Vector3.Cross(Vector3.up, across).normalized;   // sokak yönü
                Vector3 center = (p[0] + p[n - 1]) * 0.5f;

                var inner = new Vector3[n];
                var len = new float[n];
                for (int k = 0; k < n; k++)
                {
                    Vector3 tan = (p[Mathf.Min(n - 1, k + 1)] - p[Mathf.Max(0, k - 1)]).normalized;
                    Vector3 nor = Vector3.Cross(along, tan).normalized;
                    Vector3 toC = center - p[k];
                    if (Vector3.Dot(nor, toC) < 0) nor = -nor;
                    if (k == 0 || k == n - 1) nor = Vector3.down * 0.3f + (toC.y == 0 ? toC : new Vector3(toC.x, 0, toC.z)).normalized * 0.7f;
                    inner[k] = p[k] + nor.normalized * ArchDepth;
                    len[k] = k == 0 ? 0 : len[k - 1] + Vector3.Distance(p[k], p[k - 1]);
                }

                Vector3 w = along * ArchHalfWidth;
                for (int k = 0; k < n - 1; k++)
                {
                    float u0 = len[k] / ArchStone, u1 = len[k + 1] / ArchStone;
                    // ön ve arka yüz
                    Quad(verts, uvs, tris, p[k] + w, p[k + 1] + w, inner[k + 1] + w, inner[k] + w, u0, u1, along);
                    Quad(verts, uvs, tris, p[k] - w, p[k + 1] - w, inner[k + 1] - w, inner[k] - w, u0, u1, -along);
                    // alt yüz (kemer içi)
                    Vector3 down = ((inner[k] + inner[k + 1]) * 0.5f - (p[k] + p[k + 1]) * 0.5f).normalized;
                    Quad(verts, uvs, tris, inner[k] - w, inner[k + 1] - w, inner[k + 1] + w, inner[k] + w, u0, u1, down);

                    // kemerin iki yanında tonoz yüzeyine yapışık kalem işi bordür (0,4 m genişlik)
                    float b0 = len[k] / 1.0f, b1 = len[k + 1] / 1.0f;
                    foreach (float side in new[] { 1f, -1f })
                    {
                        Vector3 s0 = along * side * (ArchHalfWidth + 0.02f), s1 = along * side * (ArchHalfWidth + 0.42f);
                        Vector3 lift = Vector3.down * 0.015f;
                        Vector3 face = ((center + Vector3.up * 0.5f) - (p[k] + p[k + 1]) * 0.5f).normalized;
                        Quad(bv, buv, bt, p[k] + s0 + lift, p[k + 1] + s0 + lift, p[k + 1] + s1 + lift, p[k] + s1 + lift, b0, b1, face);
                    }
                }

                if (verts.Count > 60000) Flush(ref part, parent, mats.kemer, meshes, verts, uvs, tris);
                if (bv.Count > 60000) Flush(ref bpart, bparent, mats.bordur, meshes, bv, buv, bt);
            }
            Flush(ref part, parent, mats.kemer, meshes, verts, uvs, tris);
            Flush(ref bpart, bparent, mats.bordur, meshes, bv, buv, bt);
        }

        static void Flush(ref int part, Transform parent, Material mat, List<Mesh> meshes, List<Vector3> verts, List<Vector2> uvs, List<int> tris, string prefix = null)
        {
            if (tris.Count == 0) return;
            string nm = (prefix ?? parent.name) + "_" + part;
            var mesh = MakeMesh(nm, verts, uvs, tris);
            meshes.Add(mesh);
            Spawn(nm, parent, mesh, mat, ShadowCastingMode.Off);
            part++;
            verts.Clear(); uvs.Clear(); tris.Clear();
        }

        static void Quad(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                         float u0, float u1, Vector3 facing)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(new Vector2(u0, 1)); uv.Add(new Vector2(u1, 1)); uv.Add(new Vector2(u1, 0)); uv.Add(new Vector2(u0, 0));
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0;
            if (flip) t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            else t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        // ------------------------------------------------------------------ Korniş

        /// <summary>Duvarın tonozla birleştiği çizgide taş silme şeridi (birleşim çizgisini düz gösterir).</summary>
        static void BuildCornices(VaultData d, Transform root, Mats mats, List<Mesh> meshes)
        {
            if (d.cornices == null || d.cornices.Length < 6) return;
            var parent = new GameObject("Kornisler").transform;
            parent.SetParent(root, false);
            const float bottom = 4.72f, top = 5.22f, outV = 0.22f, ext = 0.15f;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            int part = 0;
            for (int i = 0; i + 5 < d.cornices.Length; i += 6)
            {
                var a = new Vector3(d.cornices[i], 0, d.cornices[i + 1]);
                var b = new Vector3(d.cornices[i + 2], 0, d.cornices[i + 3]);
                var n = new Vector3(d.cornices[i + 4], 0, d.cornices[i + 5]);
                var dir = (b - a).normalized;
                a -= dir * ext; b += dir * ext;   // köşelerde boşluk kalmasın
                float len = Vector3.Distance(a, b);
                var o = n * outV;
                // ön yüz
                Quad(v, uv, t, a + o + Vector3.up * bottom, b + o + Vector3.up * bottom,
                     b + o + Vector3.up * top, a + o + Vector3.up * top, 0, len / 2f, n);
                // alt yüz
                Quad(v, uv, t, a + Vector3.up * bottom, b + Vector3.up * bottom,
                     b + o + Vector3.up * bottom, a + o + Vector3.up * bottom, 0, len / 2f, Vector3.down);
                // üst eğim (tonoza doğru)
                Quad(v, uv, t, a + o + Vector3.up * top, b + o + Vector3.up * top,
                     b + Vector3.up * (top + 0.04f), a + Vector3.up * (top + 0.04f), 0, len / 2f, Vector3.up);
                if (v.Count > 60000) Flush(ref part, parent, mats.korinis, meshes, v, uv, t);
            }
            Flush(ref part, parent, mats.korinis, meshes, v, uv, t);
            foreach (Transform c in parent) c.name = c.name.Replace("Kemerler", "Kornis");
        }

        // ------------------------------------------------------------------ Tavan pencereleri

        static void BuildSkylights(VaultData d, Transform root, Mats mats, List<Mesh> meshes)
        {
            var parent = new GameObject("TavanPencereleri").transform;
            parent.SetParent(root, false);

            var ring = RingMesh(0.5f, 0.95f, 32);
            var disc = RingMesh(0f, 0.9f, 32);
            var beam = BeamMesh(0.75f, 1.6f, 3);
            meshes.Add(ring); meshes.Add(disc); meshes.Add(beam);

            var cylM = Resources.GetBuiltinResource<Mesh>("New-Cylinder.fbx");
            var sphM = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            int k = 0;
            foreach (var s in d.skylights)
            {
                // sokak tavan penceresinin dışına küçük fener (bedestendekilerin feneri ayrıca kurulur)
                if (!InAnyHall(d, s.x, s.z))
                {
                    var fen = new GameObject($"Fener_Sokak_{k:000}").transform;
                    fen.SetParent(parent, false);
                    fen.position = new Vector3(s.x, s.y + RoofOuterOffset + 0.25f, s.z);
                    Child(fen, "Govde", cylM, mats.kursun, new Vector3(0, 0.25f, 0), new Vector3(1.7f, 0.25f, 1.7f));
                    Child(fen, "Kapak", sphM, mats.kursun, new Vector3(0, 0.5f, 0), new Vector3(1.8f, 0.6f, 1.8f));
                }
                var go = new GameObject($"Pencere_{k++:000}");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(s.x, 0, s.z);

                Child(go.transform, "Cerceve", ring, mats.cerceve, new Vector3(0, s.y - 0.04f, 0), Vector3.one);
                Child(go.transform, "Gok", disc, mats.pencere, new Vector3(0, s.y + 0.35f, 0), Vector3.one);
                var b = Child(go.transform, "Huzme", beam, mats.isik, Vector3.zero, new Vector3(1, s.y, 1));
                b.transform.localRotation = Quaternion.Euler(0, (k * 37) % 360, 0);

                var lgo = new GameObject("Isik");
                lgo.transform.SetParent(go.transform, false);
                lgo.transform.localPosition = new Vector3(0, s.y - 0.1f, 0);
                lgo.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(1f, 0.9f, 0.74f);
                l.intensity = 16f;
                l.range = s.y + 3f;
                l.spotAngle = 60f;
                l.innerSpotAngle = 20f;
                l.shadows = LightShadows.None;
            }
        }

        static Mesh RingMesh(float r0, float r1, int seg)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(dir * r0); v.Add(dir * r1);
                uv.Add(new Vector2(i / (float)seg * 6f, 0)); uv.Add(new Vector2(i / (float)seg * 6f, 1));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2;
                t.AddRange(new[] { a, a + 1, a + 3, a, a + 3, a + 2 });
            }
            var m = MakeMesh(r0 > 0 ? "PencereCerceve" : "PencereGok", v, uv, t);
            FixWinding(m, Vector3.down);
            return m;
        }

        /// <summary>Birbirini kesen dikey yarı saydam şeritler: tepe y=1 (ölçeklenir), taban y=0.</summary>
        static Mesh BeamMesh(float topR, float bottomR, int planes)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int k = 0; k < planes; k++)
            {
                float a = k * Mathf.PI / planes;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                int i = v.Count;
                v.Add(-dir * bottomR); v.Add(dir * bottomR);
                v.Add(dir * topR + Vector3.up); v.Add(-dir * topR + Vector3.up);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            return MakeMesh("IsikHuzmesi", v, uv, t);
        }

        // ------------------------------------------------------------------ Lambalar

        static void BuildLamps(VaultData d, Transform root, Mats mats, List<Mesh> meshes)
        {
            // Kemerlerden sarkan pirinç fenerler (WorldBuilder.Lanterns.cs). Eski çini küre gövde (disko topu gibi) kaldırıldı.
            var parent = new GameObject("Lambalar").transform;
            parent.SetParent(root, false);
            PrepareLanterns(true);
            int k = 0;
            foreach (var lamp in d.lamps)
            {
                var go = new GameObject($"Lamba_{k:000}");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(lamp.x, lamp.y - ArchDepth, lamp.z);
                AddLantern(go.transform, k++);
            }
            k = AddStreetLanterns(d.arches, streetArchCount, parent, k);
        }

        // ------------------------------------------------------------------ Dükkânlar

        const string ShopTex = TexDir + "Shops/";

        class Batch { public List<Vector3> v = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); public int part; }

        /// <summary>
        /// Dükkânların önüne vitrin (ışıklı), tabela (esnaf adı) ve tezgâh üstüne mal kaplamaları ekler.
        /// Kaplamalar dükkân nesnelerine dokunmaz; birleştirilmiş, çarpıştırıcısız meshlerdir.
        /// Kepenk vitrin kaplamasının önünde kaldığı için bölge kapanınca vitrin görünmez olur.
        /// </summary>
        static void DecorateShops(Transform root, List<Mesh> meshes)
        {
            var parent = new GameObject("Dukkanlar").transform;
            parent.SetParent(root, false);

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ShopTex.TrimEnd('/') }))
            {
                var imp = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                if (imp == null) continue;
                bool sign = imp.assetPath.Contains("T_Tabela");
                imp.wrapModeU = sign ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (sign)
                {
                    imp.maxTextureSize = 4096;   // 4096 x 256 bant; 2048'e küçülürse yazı bulanıklaşır
                    imp.textureCompression = TextureImporterCompression.CompressedHQ;
                    imp.mipmapEnabled = true;
                }
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }

            var vitrin = new Material[5];
            var interior = new Material[5, RoomHWs.Length];
            for (int k = 0; k < vitrin.Length; k++)
            {
                // İç mekân açıkken: kasa dokusunun cam kısmı saydam (alfa kırpma), arkasında InteriorMapping yüzeyi.
                vitrin[k] = Lit($"M_Vitrin_{k}", ShopTex + (UseInteriors ? $"T_VitrinCerceve_{k}.png" : $"T_Vitrin_{k}.png"), Color.white, 0.55f);
                Emissive(vitrin[k], ShopTex + $"T_VitrinIsik_{k}.png", new Color(1.5f, 1.35f, 1.1f));
                SetAlphaClip(vitrin[k], UseInteriors);
                for (int vi = 0; vi < RoomHWs.Length; vi++) interior[k, vi] = InteriorMaterial(k, vi);
            }
            var tabela = new Material[ShopNames.Length];
            for (int k = 0; k < tabela.Length; k++)
            {
                tabela[k] = Lit($"M_TabelaYazi_{k}", ShopTex + $"T_Tabela_{k}.png", Color.white, 0.35f);
                // tabela vitrin ışığının üstünde kalıyor: kendi dokusuyla hafif ışısın ki okunsun (bloom eşiğinin altında)
                Emissive(tabela[k], ShopTex + $"T_Tabela_{k}.png", new Color(0.42f, 0.4f, 0.36f));
            }
            // tezgâh örtüsü (üstüne 3B mallar gelir: DecorateShops3D)
            var keten = Lit("M_OrtuKeten", ShopTex + "T_OrtuKeten.png", Color.white, 0.1f);
            var kadife = Lit("M_OrtuKadife", ShopTex + "T_OrtuKadife.png", Color.white, 0.25f);
            var kilim = Lit("M_Mal_5", ShopTex + "T_Mal_5.png", Color.white, 0.15f);
            // mal türü: 0 baharat 1 kutu/mücevher 2 kumaş 3 çini 4 lamba 5 rulo kilim
            // 6: lokum tepsileri (keten örtü)
            var mal = new[] { keten, kadife, keten, kilim, kadife, keten, keten };

            var kepenk = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_Kepenk.mat");
            if (kepenk != null)
            {
                kepenk.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ShopTex + "T_Kepenk.png"));
                kepenk.SetColor("_BaseColor", Color.white);
                kepenk.SetFloat("_Metallic", 0.5f);
                kepenk.SetFloat("_Smoothness", 0.45f);
                EditorUtility.SetDirty(kepenk);
            }

            var batches = new Dictionary<Material, Batch>();
            Batch B(Material m) { if (!batches.TryGetValue(m, out var b)) batches[m] = b = new Batch(); return b; }

            var spots = new List<HideSpot>(UnityEngine.Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            spots.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            // vitrin türüne uygun tabela ve tezgâh malı
            // tabela: ShopNames sırası (Tools/tabela.py ile aynı)
            // mal:    0 baharat 1 kutular 2 kumaş 3 çini kase 4 lamba 5 kilim

            foreach (var spot in spots)
            {
                if (!spot.gameObject.activeInHierarchy) continue;   // kapı yüzünden kaldırılan dükkân
                uint h = Fnv(spot.name);
                Transform st = spot.transform;
                ShopKinds(h, out int vk, out int signK, out int goodsK);

                Transform vit = st.Find("Vitrin");
                if (vit != null && vit.gameObject.activeSelf && !spot.PermanentlyClosed)   // kapalı dükkânın önünde kepenk: vitrin/iç oda yok
                {
                    Vector3 lp = vit.localPosition, ls = vit.localScale;
                    float z = lp.z + ls.z / 2f + 0.012f, w = ls.x;
                    float y0 = lp.y - ls.y / 2f, y1 = lp.y + ls.y / 2f;
                    float u1 = w / 3f, off = (Mathf.Ceil(u1) - u1) / 2f;
                    // kapı açıklığına göre kırpılmış dükkânlarda vitrin ortada değil: lp.x kadar kaydır (yoksa kaplama kayıyordu)
                    float cx = lp.x;
                    AddLocalQuad(B(vitrin[vk]), st, new Vector3(cx - w / 2, y0, z), new Vector3(cx + w / 2, y0, z),
                                 new Vector3(cx + w / 2, y1, z), new Vector3(cx - w / 2, y1, z), off, u1 + off, 0, 1);
                    if (UseInteriors)
                    {
                        // dükkân başına tek oda: vitrin genişliğine en yakın oda çeşidi, yarısında aynalı
                        int vi = 0;
                        for (int j = 1; j < RoomHWs.Length; j++)
                            if (Mathf.Abs(RoomHWs[j] * 2 - w) < Mathf.Abs(RoomHWs[vi] * 2 - w)) vi = j;
                        var im = interior[vk, vi];
                        if (im != null)
                        {
                            float zi = z - 0.006f;   // kasanın hemen arkasında
                            bool mirror = ((h >> 8) & 1) == 1;
                            AddLocalQuad(B(im), st, new Vector3(cx - w / 2, y0, zi), new Vector3(cx + w / 2, y0, zi),
                                         new Vector3(cx + w / 2, y1, zi), new Vector3(cx - w / 2, y1, zi), mirror ? 1f : 0f, mirror ? 0f : 1f, 0, 1);
                        }
                    }
                }

                Transform tab = st.Find("Tabela");
                if (tab != null && tab.gameObject.activeSelf)
                {
                    Vector3 lp = tab.localPosition, ls = tab.localScale;
                    float z = lp.z + ls.z / 2f + 0.012f, w = ls.x;
                    // doku 8 m x 0,5 m'lik bant (Tools/tabela.py): ortası tabela genişliği kadar kesilir, yazı hep aynı ölçüde
                    float span = Mathf.Clamp(w, 3f, 8f);   // 3 m'den dar tabelada yazı biraz sıkışır ama tamamı görünür
                    float ua = 0.5f - span / 16f, ub = 0.5f + span / 16f;
                    float cx = lp.x;   // kırpılmış dükkânda tabela ortada değil
                    AddLocalQuad(B(tabela[signK]), st, new Vector3(cx - w / 2, lp.y - ls.y / 2, z), new Vector3(cx + w / 2, lp.y - ls.y / 2, z),
                                 new Vector3(cx + w / 2, lp.y + ls.y / 2, z), new Vector3(cx - w / 2, lp.y + ls.y / 2, z), ua, ub, 0, 1);
                }

                Transform tez = st.Find("Tezgah");
                if (tez != null && tez.gameObject.activeSelf)
                {
                    Vector3 lp = tez.localPosition, ls = tez.localScale;
                    float y = lp.y + ls.y / 2f + 0.056f;   // pervazın (0,05 m) üstü
                    float x0 = lp.x - ls.x / 2f, x1 = lp.x + ls.x / 2f, z0 = lp.z - ls.z / 2f, z1 = lp.z + ls.z / 2f;
                    AddLocalQuad(B(mal[goodsK]), st, new Vector3(x0, y, z0), new Vector3(x1, y, z0),
                                 new Vector3(x1, y, z1), new Vector3(x0, y, z1), 0, ls.x / 1.25f, 0, 1, up: true);
                }
            }

            foreach (var kv in batches)
                Flush(ref kv.Value.part, parent, kv.Key, meshes, kv.Value.v, kv.Value.uv, kv.Value.t, kv.Key.name.Replace("M_", ""));

            var tabelaBoard = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_Tabela.mat");
            if (tabelaBoard != null) { tabelaBoard.SetColor("_BaseColor", new Color(0.12f, 0.1f, 0.08f)); EditorUtility.SetDirty(tabelaBoard); }
        }

        static void AddLocalQuad(Batch b, Transform t, Vector3 a, Vector3 c1, Vector3 c2, Vector3 d,
                                 float u0, float u1, float v0, float v1, bool up = false)
        {
            Vector3 wa = t.TransformPoint(a), wb = t.TransformPoint(c1), wc = t.TransformPoint(c2), wd = t.TransformPoint(d);
            Vector3 facing = up ? Vector3.up : t.forward;
            int i = b.v.Count;
            b.v.Add(wa); b.v.Add(wb); b.v.Add(wc); b.v.Add(wd);
            b.uv.Add(new Vector2(u1, v0)); b.uv.Add(new Vector2(u0, v0)); b.uv.Add(new Vector2(u0, v1)); b.uv.Add(new Vector2(u1, v1));
            bool flip = Vector3.Dot(Vector3.Cross(wb - wa, wc - wa), facing) < 0;
            if (flip) b.t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            else b.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        /// <summary>Vitrin iç mekânları (InteriorMapping). Kapatmak için false yapıp World menüsünü yeniden çalıştırın.</summary>
        const bool UseInteriors = true;

        static Material InteriorMaterial(int k, int vi)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ShopTex + $"T_IcMekan_{k}_{vi}.png");
            var shader = Shader.Find("GrandBazaar/InteriorMapping");
            if (tex == null || shader == null) return null;
            float hw = RoomHWs[vi];
            var mat = LoadOrCreate($"M_IcMekan_{k}_{vi}", "GrandBazaar/InteriorMapping");
            mat.SetTexture("_RoomTex", tex);
            // kullanıcı görseli: gerçek kutu odası değil; orta derinlik hafif ve tutarlı bir paralaks verir
            bool photo = PhotoInterior(k);
            mat.SetVector("_Room", new Vector4(hw, RoomHH, photo ? 3f : RoomDepth(hw), RoomD));
            mat.SetVector("_GlassRect", new Vector4(0f, 1f, 0.2057f, 0.8595f));
            mat.SetFloat("_Brightness", photo ? 0.8f : 0.85f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SetAlphaClip(Material m, bool on)
        {
            m.SetFloat("_AlphaClip", on ? 1 : 0);
            m.SetFloat("_Cutoff", 0.5f);
            if (on) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = on ? (int)RenderQueue.AlphaTest : -1;
            EditorUtility.SetDirty(m);
        }

        static uint Fnv(string s)
        {
            uint h = 2166136261;
            foreach (char ch in s) { h ^= ch; h *= 16777619; }
            return h;
        }

        // ------------------------------------------------------------------ Yüzeyler ve ışık

        static void ApplySurfaces(Mats mats)
        {
            var ground = GameObject.Find("Ground_CarsiPlan");
            if (ground != null) ground.GetComponent<Renderer>().sharedMaterial = mats.zemin;

            var blocks = GameObject.Find("Bazaar_Blocks");
            if (blocks != null)
                foreach (var r in blocks.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = mats.siva;
        }

        static void ApplyLighting()
        {
            // Çarşının içi kapalı: güneş yerine ortam ışığı + tavan pencereleri + lambalar.
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
                if (l.type == LightType.Directional)
                {
                    // Güneş sadece dış katmandaki çatıları aydınlatır (Light Layer 1); çarşının içi güneş almaz.
                    l.intensity = 2.2f;
                    l.color = new Color(1f, 0.92f, 0.8f);
                    l.shadows = LightShadows.None;
                    l.renderingLayerMask = (int)ExteriorLayer;
                    // URP ışık katmanını kendi bileşeninden okur
                    var lad = l.GetComponent<UniversalAdditionalLightData>();
                    if (lad == null) lad = l.gameObject.AddComponent<UniversalAdditionalLightData>();
                    lad.renderingLayers = ExteriorLayer;
                    EditorUtility.SetDirty(lad);
                    l.transform.rotation = Quaternion.Euler(38, 55, 0);
                }

            // Gökyüzü: varsayılan (pozlama 1,3) dış kapılardan bakınca bloom eşiğini aşıp büyük beyaz leke yapıyordu.
            // Kısık, sıcak tonlu kendi gökyüzü (ufuk HDR ~0,5). Sis gökyüzünü etkilemez, bu yüzden kısık tutulur.
            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_Gokyuzu.mat");
            if (skyMat == null) { skyMat = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(skyMat, MatDir + "M_Gokyuzu.mat"); }
            skyMat.SetFloat("_SunDisk", 1); skyMat.SetFloat("_SunSize", 0.03f); skyMat.SetFloat("_SunSizeConvergence", 6f);
            skyMat.SetFloat("_AtmosphereThickness", 0.9f);
            skyMat.SetColor("_SkyTint", new Color(0.55f, 0.52f, 0.5f));
            skyMat.SetColor("_GroundColor", new Color(0.42f, 0.38f, 0.34f));
            skyMat.SetFloat("_Exposure", 0.55f);
            EditorUtility.SetDirty(skyMat);
            RenderSettings.skybox = skyMat;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Tavan aşağı baktığı için "ground" rengini alır: taş zeminden yansıyan ışık gibi açık tutulur.
            // Kısık, sıcak ortam: fenerler, vitrinler ve tavan pencereleri ışık havuzları oluşturur (düz gri dolgu yerine).
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.40f, 0.33f);
            RenderSettings.ambientEquatorColor = new Color(0.43f, 0.36f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.31f, 0.23f);
            // yansıma kaynağı gökyüzü (mavi): parlak zemin maviye çalmasın
            RenderSettings.reflectionIntensity = 0.3f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.011f;
            RenderSettings.fogColor = new Color(0.42f, 0.34f, 0.26f);   // sıcak, tozlu hava

            // Post-process
            Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath));
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            var tm = Get<Tonemapping>(profile); tm.mode.Override(TonemappingMode.ACES);
            var bloom = Get<Bloom>(profile); bloom.threshold.Override(1.1f); bloom.intensity.Override(0.6f); bloom.scatter.Override(0.5f);
            var ca = Get<ColorAdjustments>(profile); ca.postExposure.Override(0.55f); ca.saturation.Override(12f); ca.contrast.Override(14f);
            var wb = Get<WhiteBalance>(profile); wb.temperature.Override(10f);
            var vig = Get<Vignette>(profile); vig.intensity.Override(0.32f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var vgo = GameObject.Find("World_Volume");
            if (vgo == null) vgo = new GameObject("World_Volume");
            var vol = vgo.GetComponent<Volume>();
            if (vol == null) vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (data == null) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.stopNaN = true;   // tek bir NaN pikseli bloom'da ekran boyu beyaz lekeye dönüşmesin
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, 300f);
                EditorUtility.SetDirty(cam);
            }
        }

        /// <summary>Rendering layer: 1 = Default (iç mekân ışıkları), 2 = Light Layer 1 (güneş, dış çatılar).</summary>
        const uint ExteriorLayer = 1u << 1;

        static readonly string[] ExteriorPrefixes = { "Kiremit", "KubbeKursun", "Kubbecik", "Fener_" };

        /// <summary>Dışarıdan görünen çatı parçalarını güneşin aydınlattığı katmana alır.</summary>
        static void MarkExterior(Transform root)
        {
            int n = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                Transform t = r.transform;
                bool ext = false;
                for (var x = t; x != null && x != root && !ext; x = x.parent)
                    foreach (var p in ExteriorPrefixes)
                        if (x.name.StartsWith(p)) { ext = true; break; }
                if (!ext) continue;
                r.renderingLayerMask = 1u | ExteriorLayer;
                n++;
            }
            Debug.Log($"[World] Dış katmana alınan parça: {n}");
        }

        static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            // Kaydedilmemiş (boş kalmış) bileşenleri temizle
            p.components.RemoveAll(x => x == null);
            if (!p.TryGet(out T c))
            {
                c = p.Add<T>(true);
                c.name = typeof(T).Name;
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            }
            // Profil bir asset ise bileşen alt nesne olarak kaydedilmeli, yoksa yeniden yüklemede boş kalır.
            if (AssetDatabase.Contains(p) && !AssetDatabase.Contains(c))
                AssetDatabase.AddObjectToAsset(c, p);
            c.active = true;
            return c;
        }

        // ------------------------------------------------------------------ Yardımcılar

        static Mesh MakeMesh(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Üçgenlerin ön yüzünü verilen yöne çevirir (gerekirse ters çevirir).</summary>
        static void FixWinding(Mesh m, Vector3 desired)
        {
            var v = m.vertices;
            var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (Vector3.Dot(n, desired) < 0) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; }
            }
            m.triangles = t;
            m.RecalculateNormals();
            m.RecalculateTangents();
        }

        static GameObject Spawn(string name, Transform parent, Mesh mesh, Material mat, ShadowCastingMode shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows;
            go.isStatic = true;
            return go;
        }

        static GameObject Child(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 scale)
        {
            var go = Spawn(name, parent, mesh, mat, ShadowCastingMode.Off);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            return go;
        }

        static void SaveMeshes(List<Mesh> meshes) => SaveMeshes(meshes, MeshPath);

        static void SaveMeshes(List<Mesh> meshes, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var holder = AssetDatabase.LoadMainAssetAtPath(path);
            if (holder == null)
            {
                holder = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(holder, path);
            }
            else
            {
                // eski alt mesh'leri çıkar (dosyayı silmeden)
                foreach (var sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
                    AssetDatabase.RemoveObjectFromAsset(sub);
            }
            foreach (var m in meshes) AssetDatabase.AddObjectToAsset(m, holder);
            AssetDatabase.SaveAssets();
        }
    }
}
