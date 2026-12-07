using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Dükkân ve tezgâhların 3B süslemesi (DecorateShops'tan sonra çalışır, oynanış nesnelerine dokunmaz):
    /// - Vitrin çevresinde ahşap dikmeler ve üst kiriş (cepheye derinlik).
    /// - Tezgâh: ahşap pano ön yüz, üst pervaz; üstünde dükkân türüne göre 3B mallar
    ///   (baharat tepeleri, kutular/mücevher, katlı kumaş, kaseler, ışıklı lambalar, rulo kilimler).
    /// - Dükkân önüne asılanlar: lambacıda sarkan lambalar, kumaşçıda şallar, bakırcıda bakır kaplar, halıcıda asılı halı.
    /// Tek renk paleti dokusu (T_Palet) ile birleştirilmiş meshler; çarpıştırıcı yok, asılı her şey baş hizasının üstünde.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string PalettePath = TexDir + "T_Palet.png";

        enum Pal
        {
            Wood, WoodDark, Brass, Copper, SpiceRed, SpiceOrange, SpiceYellow, SpiceBrown,
            SpiceGreen, Cream, CeramicBlue, CeramicTeal, White, Pink, Purple, Gold,
            FabricRed, FabricBlue, FabricGreen, FabricOrange, FabricPurple, FabricYellow, Velvet, Chain,
            LampOrange, LampRed, LampBlue, LampGreen, LampYellow, LampPurple, PastelGreen, PastelYellow
        }

        static readonly Color32[] PaletteColors =
        {
            new Color32(120, 78, 46, 255), new Color32(62, 38, 22, 255), new Color32(196, 156, 72, 255), new Color32(184, 104, 56, 255),
            new Color32(170, 40, 28, 255), new Color32(214, 120, 30, 255), new Color32(222, 186, 50, 255), new Color32(110, 66, 38, 255),
            new Color32(96, 120, 44, 255), new Color32(236, 226, 204, 255), new Color32(36, 80, 160, 255), new Color32(26, 126, 140, 255),
            new Color32(244, 242, 236, 255), new Color32(236, 150, 172, 255), new Color32(120, 52, 120, 255), new Color32(232, 190, 80, 255),
            new Color32(170, 30, 42, 255), new Color32(40, 70, 150, 255), new Color32(30, 120, 80, 255), new Color32(214, 126, 36, 255),
            new Color32(120, 40, 112, 255), new Color32(226, 196, 110, 255), new Color32(96, 18, 30, 255), new Color32(40, 32, 26, 255),
            new Color32(255, 150, 60, 255), new Color32(255, 70, 60, 255), new Color32(90, 150, 255, 255), new Color32(100, 230, 130, 255),
            new Color32(255, 214, 90, 255), new Color32(220, 100, 230, 255), new Color32(170, 210, 150, 255), new Color32(246, 226, 150, 255)
        };

        static readonly Pal[] SpiceColors = { Pal.SpiceRed, Pal.SpiceOrange, Pal.SpiceYellow, Pal.SpiceBrown, Pal.SpiceGreen, Pal.SpiceRed };
        static readonly Pal[] FabricColors = { Pal.FabricRed, Pal.FabricBlue, Pal.FabricGreen, Pal.FabricOrange, Pal.FabricPurple, Pal.FabricYellow, Pal.Cream };
        static readonly Pal[] LampColorsPal = { Pal.LampOrange, Pal.LampRed, Pal.LampBlue, Pal.LampGreen, Pal.LampYellow, Pal.LampPurple };
        static readonly Pal[] CeramicColors = { Pal.CeramicBlue, Pal.CeramicTeal, Pal.White, Pal.SpiceRed };
        static readonly Pal[] BoxColors = { Pal.Pink, Pal.Cream, Pal.PastelGreen, Pal.PastelYellow };

        class Prim { public Vector3[] v; public int[] t; }
        static Prim pBox, pCyl, pSph, pCone, pOnion, pSack, pHeap, pVase;

        static Texture2D PaletteTexture()
        {
            const int cell = 16, cols = 8;
            int rows = Mathf.CeilToInt(PaletteColors.Length / (float)cols);
            var tex = new Texture2D(cols * cell, rows * cell, TextureFormat.RGBA32, false);
            for (int i = 0; i < PaletteColors.Length; i++)
            {
                int cx = i % cols, cy = i / cols;
                for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                    tex.SetPixel(cx * cell + x, cy * cell + y, PaletteColors[i]);
            }
            tex.Apply();
            File.WriteAllBytes(PalettePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(PalettePath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(PalettePath);
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath);
        }

        static Vector2 PalUV(Pal p)
        {
            int i = (int)p, cols = 8;
            int rows = Mathf.CeilToInt(PaletteColors.Length / (float)cols);
            return new Vector2((i % cols + 0.5f) / cols, (i / cols + 0.5f) / rows);
        }

        // ------------------------------------------------------------------ ilkel şekiller (dışbükey, dışa bakan)

        static void BuildPrims()
        {
            if (pBox != null) return;
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            pBox = new Prim { v = cube.vertices, t = cube.triangles };
            pCyl = Revolve(10, new[] { new Vector2(0, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f) });
            var prof = new List<Vector2>();
            for (int i = 0; i <= 6; i++) { float a = -Mathf.PI / 2 + Mathf.PI * i / 6; prof.Add(new Vector2(Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f)); }
            pSph = Revolve(10, prof.ToArray());
            pCone = Revolve(10, new[] { new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(0, 1) });
            // mozaik lamba gövdesi (soğan biçimi; küre yerine)
            pOnion = Revolve(12, new[] { new Vector2(0, -0.5f), new Vector2(0.2f, -0.44f), new Vector2(0.42f, -0.22f), new Vector2(0.5f, 0f),
                                         new Vector2(0.42f, 0.2f), new Vector2(0.22f, 0.36f), new Vector2(0.1f, 0.46f), new Vector2(0, 0.5f) });
            // ağzı kıvrık çuval (üstüne baharat tepesi oturur)
            pSack = Revolve(12, new[] { new Vector2(0, -0.5f), new Vector2(0.4f, -0.5f), new Vector2(0.5f, -0.38f), new Vector2(0.5f, 0.3f),
                                        new Vector2(0.45f, 0.38f), new Vector2(0.55f, 0.44f), new Vector2(0.52f, 0.5f), new Vector2(0, 0.5f) });
            // yuvarlak tepe (baharat yığını)
            pHeap = Revolve(12, new[] { new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(0.42f, 0.25f), new Vector2(0.25f, 0.6f), new Vector2(0, 0.75f) });
            // vazo / küp
            pVase = Revolve(12, new[] { new Vector2(0, 0), new Vector2(0.3f, 0), new Vector2(0.48f, 0.3f), new Vector2(0.5f, 0.5f), new Vector2(0.36f, 0.75f),
                                        new Vector2(0.22f, 0.86f), new Vector2(0.28f, 1f), new Vector2(0, 1f) });
        }

        /// <summary>Profil (yarıçap, y) eksen etrafında döndürülür; kapaklar profilin 0 yarıçaplı uçlarıyla oluşur.</summary>
        static Prim Revolve(int seg, Vector2[] prof)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int s = 0; s <= seg; s++)
            {
                float a = s * Mathf.PI * 2 / seg;
                foreach (var p in prof) v.Add(new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x));
            }
            int n = prof.Length;
            Vector3 center = Vector3.zero;
            foreach (var p in v) center += p;
            center /= v.Count;
            // dış yön profilden: profiller alttan üste tarar, dış normal (dy, -dr) (içbükey boyun/ağız da doğru yönlenir)
            for (int s = 0; s < seg; s++)
            for (int k = 0; k < n - 1; k++)
            {
                int a = s * n + k, b = a + 1, c = a + n + 1, d = a + n;
                float am = (s + 0.5f) * Mathf.PI * 2 / seg;
                Vector2 e = prof[k + 1] - prof[k];
                var dir = new Vector3(Mathf.Cos(am), 0, Mathf.Sin(am)) * e.y + Vector3.up * -e.x;
                AddDir(v, t, a, b, c, dir);
                AddDir(v, t, a, c, d, dir);
            }
            return new Prim { v = v.ToArray(), t = t.ToArray() };
        }

        static void AddDir(List<Vector3> v, List<int> t, int a, int b, int c, Vector3 dir)
        {
            var nrm = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (nrm.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(nrm, dir) >= 0) t.AddRange(new[] { a, b, c });
            else t.AddRange(new[] { a, c, b });
        }

        static void AddOut(List<Vector3> v, List<int> t, int a, int b, int c, Vector3 center)
        {
            var nrm = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (nrm.sqrMagnitude < 1e-10f) return;
            var mid = (v[a] + v[b] + v[c]) / 3f;
            if (Vector3.Dot(nrm, mid - center) >= 0) t.AddRange(new[] { a, b, c });
            else t.AddRange(new[] { a, c, b });
        }

        static void Put(Batch b, Prim p, Matrix4x4 m, Pal color)
        {
            int k = b.v.Count;
            var uv = PalUV(color);
            foreach (var v in p.v) { b.v.Add(m.MultiplyPoint3x4(v)); b.uv.Add(uv); }
            foreach (int i in p.t) b.t.Add(k + i);
        }

        /// <summary>Dükkân yerel uzayında konum/boyut ile şekil ekler.</summary>
        static void PutLocal(Batch b, Prim p, Transform shop, Vector3 pos, Vector3 size, Pal color, Quaternion? rot = null)
        {
            var m = shop.localToWorldMatrix * Matrix4x4.TRS(pos, rot ?? Quaternion.identity, size);
            Put(b, p, m, color);
        }

        // ------------------------------------------------------------------ ana kurulum

        const string ShopDecorMeshPath = "Assets/_Project/Art/Generated/DukkanSusleme_Meshes.asset";

        /// <summary>
        /// Sahnedeki tabelaları yeni ölçüye getirir (0,75 m yükseklik, HideSpotPlacer.SignWidth genişlik).
        /// Bir kez uygulanır: yüksekliği zaten 0,75 olanlara dokunmaz. Alt kenar yerinde kalır.
        /// </summary>
        [MenuItem("GrandBazaar/World/Tabelaları Yeni Ölçüye Getir")]
        public static void ResizeSigns()
        {
            int n = 0;
            foreach (var hs in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Include))
            {
                var t = hs.transform.Find("Tabela");
                if (t == null || t.localScale.y >= HideSpotPlacer.SignHeight - 0.01f) continue;
                Undo.RecordObject(t, "Tabela ölçüsü");
                var s = t.localScale; var p = t.localPosition;
                float bottom = p.y - s.y / 2f;
                t.localScale = new Vector3(HideSpotPlacer.SignWidth(s.x), HideSpotPlacer.SignHeight, s.z);
                t.localPosition = new Vector3(p.x, bottom + HideSpotPlacer.SignHeight / 2f, p.z);
                n++;
            }
            Debug.Log($"[World] {n} tabela yeni ölçüye getirildi.");
            if (n > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        /// <summary>
        /// Kapı kırpmasından (ZoneBarrierPlacer) kalan tutarsızlıkları onarır: tezgâh ve tabela vitrinin dışına taşmasın,
        /// köşede komşu dükkânın tezgâhına giren tezgâh kısalsın (sığmazsa kaldırılır). Sonuç günlüğe yazılır.
        /// </summary>
        [MenuItem("GrandBazaar/World/Dükkân Cephelerini Onar")]
        public static void RepairShopFronts()
        {
            int clampedCounter = 0, clampedSign = 0, shortened = 0, removed = 0;
            var spots = Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude);
            foreach (var hs in spots)
            {
                var st = hs.transform;
                var v = st.Find("Vitrin");
                if (v == null) continue;
                float vx0 = v.localPosition.x - v.localScale.x / 2f, vx1 = v.localPosition.x + v.localScale.x / 2f;
                foreach (var (name, margin) in new[] { ("Tezgah", 0.3f), ("Tabela", 0.15f) })
                {
                    var t = st.Find(name);
                    if (t == null || !t.gameObject.activeSelf) continue;
                    float x0 = t.localPosition.x - t.localScale.x / 2f, x1 = t.localPosition.x + t.localScale.x / 2f;
                    float nx0 = Mathf.Max(x0, vx0 + margin), nx1 = Mathf.Min(x1, vx1 - margin);
                    if (nx0 <= x0 + 0.001f && nx1 >= x1 - 0.001f) continue;
                    Undo.RecordObject(t, "Cephe onarımı");
                    if (nx1 - nx0 < 0.8f) { t.gameObject.SetActive(false); removed++; continue; }
                    t.localPosition = new Vector3((nx0 + nx1) / 2f, t.localPosition.y, t.localPosition.z);
                    t.localScale = new Vector3(nx1 - nx0, t.localScale.y, t.localScale.z);
                    if (name == "Tezgah") clampedCounter++; else clampedSign++;
                }
            }
            Physics.SyncTransforms();
            // komşu tezgâha giren tezgâhlar: çakışan uçtan 0,2 m'lik adımlarla kısalt
            foreach (var hs in spots)
            {
                var c = hs.transform.Find("Tezgah");
                if (c == null || !c.gameObject.activeSelf) continue;
                for (int step = 0; step < 15; step++)
                {
                    Collider other = null;
                    foreach (var col in Physics.OverlapBox(c.position, Vector3.Scale(c.lossyScale, new Vector3(0.49f, 0.45f, 0.45f)), c.rotation))
                        if (col.transform != c && !col.isTrigger && col.GetComponentInParent<HideSpot>() != hs && col.GetComponentInParent<HideSpot>() != null) { other = col; break; }
                    if (other == null) break;
                    Undo.RecordObject(c, "Cephe onarımı");
                    float side = Mathf.Sign(c.InverseTransformPoint(other.bounds.center).x);   // çakışma hangi uçta
                    float w = c.localScale.x - 0.2f;
                    if (w < 0.8f) { c.gameObject.SetActive(false); removed++; break; }
                    c.localScale = new Vector3(w, c.localScale.y, c.localScale.z);
                    c.localPosition -= new Vector3(side * 0.1f, 0, 0);
                    Physics.SyncTransforms();
                    if (step == 0) shortened++;
                }
            }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log($"[Cephe] tezgâh vitrine sığdırıldı {clampedCounter}, tabela {clampedSign}, çakışan tezgâh kısaltıldı {shortened}, kaldırılan {removed}");
        }

        /// <summary>Sadece dükkân cephelerini ve süslemelerini yeniden kurar (dünyayı baştan kurmadan).</summary>
        [MenuItem("GrandBazaar/World/Dükkân Süslemelerini Yenile")]
        public static void RefreshShopDecor()
        {
            var root = GameObject.Find(RootName);
            if (root == null) { Debug.LogError("[World] " + RootName + " yok."); return; }
            foreach (var n in new[] { "Dukkanlar", "DukkanSuslemeleri" })
            {
                var old = root.transform.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            pBox = null;   // ilkel şekiller yeniden üretilsin
            var meshes = new List<Mesh>();
            DecorateShops(root.transform, meshes);     // vitrin, iç oda, tabela, tezgâh üstü
            DecorateShops3D(root.transform, meshes);   // 3B süslemeler
            SaveMeshes(meshes, ShopDecorMeshPath);
            CounterGoodsBuilder.Build();               // tezgâh üstündeki mallar
            SignTrimBuilder.Build();                   // tabela çerçeveleri
            CounterTrimBuilder.Build();                // tezgâh süsleri (tezgâhların yeri değişmiş olabilir)
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        }

        static void DecorateShops3D(Transform root, List<Mesh> meshes)
        {
            BuildPrims();
            var parent = new GameObject("DukkanSuslemeleri").transform;
            parent.SetParent(root, false);
            var pal = PaletteTexture();
            var mGoods = LitTex("M_Esya", pal, 0.35f);
            var mGlow = LitTex("M_EsyaIsik", pal, 0.6f);
            mGlow.EnableKeyword("_EMISSION");
            mGlow.SetTexture("_EmissionMap", pal);
            mGlow.SetColor("_EmissionColor", GlowEmission);   // fazla parlak olunca pastel lekelere dönüşüyordu
            EditorUtility.SetDirty(mGlow);
            var mPanel = Lit("M_TezgahPano", ShopTex + "T_TezgahAhsap.png", Color.white, 0.25f);
            var mCarpet = Lit("M_HaliAsili", ShopTex + "T_Mal_5.png", Color.white, 0.1f);
            foreach (var path in new[] { ShopTex + "T_TezgahAhsap.png", ShopTex + "T_OrtuKeten.png", ShopTex + "T_OrtuKadife.png" })
            {
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp != null) { imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
            }

            // gövde: düz koyu ahşap (pano kaplaması önüne gelir)
            var tezMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_Tezgah.mat");
            if (tezMat != null) { tezMat.SetColor("_BaseColor", new Color(0.36f, 0.22f, 0.13f)); EditorUtility.SetDirty(tezMat); }

            var goods = new Batch(); var glow = new Batch(); var panel = new Batch(); var carpet = new Batch();
            int gp = 0, lp = 0, pp = 0, cp = 0;
            var spots = new List<HideSpot>(Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Include));
            spots.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            int shops = 0;
            foreach (var spot in spots)
            {
                if (!spot.gameObject.activeInHierarchy) continue;
                var st = spot.transform;
                uint h = Fnv(spot.name);
                var rng = new System.Random((int)(h & 0x7fffffff));
                ShopKinds(h, out int vk, out int signK, out int goodsK);
                shops++;

                // --- vitrin çerçevesi
                Transform vit = st.Find("Vitrin");
                if (vit != null && vit.gameObject.activeSelf)
                {
                    Vector3 vp = vit.localPosition, vs = vit.localScale;
                    float w = vs.x, y0 = vp.y - vs.y / 2, y1 = vp.y + vs.y / 2, zf = vp.z + vs.z / 2;
                    foreach (float sx in new[] { -1f, 1f })
                        PutLocal(goods, pBox, st, new Vector3(vp.x + sx * (w / 2 + 0.05f), (y0 + y1) / 2, zf + 0.06f), new Vector3(0.22f, y1 - y0, 0.2f), Pal.WoodDark);
                    PutLocal(goods, pBox, st, new Vector3(vp.x, 3.48f, zf + 0.08f), new Vector3(w + 0.55f, 0.2f, 0.24f), Pal.WoodDark);
                    // camın altında denizlik: kasa dokusunun dibindeki açık çizgiyi örter (cam 3,5 m'lik vitrinin 0,2057'sinde başlar)
                    float sill = y0 + vs.y * 0.2057f;
                    PutLocal(goods, pBox, st, new Vector3(vp.x, sill - 0.01f, zf + 0.035f), new Vector3(w, 0.07f, 0.07f), Pal.WoodDark);
                    PutLocal(goods, pBox, st, new Vector3(vp.x, sill + 0.005f, zf + 0.072f), new Vector3(w, 0.016f, 0.01f), Pal.Brass);
                    if (spot.PermanentlyClosed) goto Tabela;   // kepenkli dükkân: sadece kasa ve tabela
                    // kirişin altında dilimli kumaş saçak (iki renk sırayla, uçları sivri)
                    {
                        Pal ca = FabricColors[rng.Next(FabricColors.Length)], cb = rng.Next(2) == 0 ? Pal.Cream : Pal.Gold;
                        if (ca == cb) cb = Pal.FabricRed;
                        int n = Mathf.Max(6, Mathf.RoundToInt((w + 0.4f) / 0.32f));
                        float tw = (w + 0.4f) / n;
                        for (int i = 0; i < n; i++)
                        {
                            float x = vp.x - (w + 0.4f) / 2 + (i + 0.5f) * tw;
                            Pal c = i % 2 == 0 ? ca : cb;
                            PutLocal(goods, pBox, st, new Vector3(x, 3.3f, zf + 0.215f), new Vector3(tw * 0.98f, 0.16f, 0.012f), c);
                            // sivri uç: 45° dönük küçük kare
                            PutLocal(goods, pBox, st, new Vector3(x, 3.22f, zf + 0.215f), new Vector3(tw * 0.69f, tw * 0.69f, 0.012f), c, Quaternion.Euler(0, 0, 45));
                        }
                        PutLocal(goods, pBox, st, new Vector3(vp.x, 3.385f, zf + 0.22f), new Vector3(w + 0.45f, 0.035f, 0.03f), Pal.Brass);   // pirinç çubuk
                    }

                    // --- dükkân önüne asılanlar (kirişin altı 3,38 m; en alçak nokta ~2,2 m)
                    bool photo = PhotoInterior(vk);   // kullanıcı görseli olan dükkânda kaba 3B kopyaları konmaz
                    if (false && vk == 1 && !photo)   // (eski lambacı lamba kümesi; lambacı artık yok)
                    {
                        int n = 5 + rng.Next(4);
                        for (int i = 0; i < n; i++)
                        {
                            float x = vp.x + (float)(rng.NextDouble() - 0.5) * (w - 0.8f);
                            float len = 0.25f + (float)rng.NextDouble() * 0.7f;
                            float r = 0.11f + (float)rng.NextDouble() * 0.06f;
                            float z = zf + 0.4f + (float)rng.NextDouble() * 0.2f;
                            PutLocal(goods, pCyl, st, new Vector3(x, 3.38f - len / 2, z), new Vector3(0.012f, len, 0.012f), Pal.Chain);
                            MosaicLamp(goods, glow, st, new Vector3(x, 3.38f - len, z), r, LampColorsPal[rng.Next(LampColorsPal.Length)]);
                        }
                    }
                    else if (vk == 3 && signK != SSaraciye)   // manifaturacı/tuhafiyeci: iki yanda asılı şallar
                    {
                        foreach (float sx in new[] { -1f, 1f })
                            for (int i = 0; i < 3; i++)
                            {
                                float x = vp.x + sx * (w / 2 - 0.25f - i * 0.3f);
                                float len = 1.0f + (float)rng.NextDouble() * 0.3f;
                                PutLocal(goods, pBox, st, new Vector3(x, 3.36f - len / 2, zf + 0.14f + i * 0.02f), new Vector3(0.28f, len, 0.012f), FabricColors[rng.Next(FabricColors.Length)]);
                            }
                    }
                    else if (vk == 4 && (signK == SBakirci || signK == SAntika))   // bakırcı/antikacı: kirişten sarkan bakır kaplar
                    {
                        int n = 4 + rng.Next(3);
                        for (int i = 0; i < n; i++)
                        {
                            float x = vp.x - (w - 1f) / 2 + i * (w - 1f) / Mathf.Max(1, n - 1);
                            float len = 0.2f + (float)rng.NextDouble() * 0.4f;
                            float s = 0.22f + (float)rng.NextDouble() * 0.12f;
                            PutLocal(goods, pCyl, st, new Vector3(x, 3.38f - len / 2, zf + 0.35f), new Vector3(0.01f, len, 0.01f), Pal.Chain);
                            PutLocal(goods, pSph, st, new Vector3(x, 3.38f - len - s * 0.4f, zf + 0.35f), new Vector3(s, s * 0.8f, s), Pal.Copper);
                        }
                    }
                    if (false)   // (eski halıcı: önde asılı halı)
                    {
                        float hw = Mathf.Min(1.4f, w * 0.3f);
                        var m = st.localToWorldMatrix * Matrix4x4.TRS(new Vector3(vp.x - w / 2 + hw / 2 + 0.25f, 2.25f, zf + 0.1f), Quaternion.identity, new Vector3(hw, 2.1f, 0.02f));
                        int k = carpet.v.Count;
                        foreach (var v in pBox.v) carpet.v.Add(m.MultiplyPoint3x4(v));
                        foreach (var v in pBox.v) carpet.uv.Add(new Vector2(v.x + 0.5f, v.y + 0.5f));
                        foreach (int i in pBox.t) carpet.t.Add(k + i);
                    }
                }

                Tabela:
                // tabela çerçevesi: SignTrimBuilder

                // --- tezgâh: pano ön yüz, pervaz, mallar
                Transform tez = st.Find("Tezgah");
                if (tez != null && tez.gameObject.activeSelf)
                {
                    Vector3 tp = tez.localPosition, ts = tez.localScale;
                    float L = ts.x, top = tp.y + ts.y / 2, zFront = tp.z + ts.z / 2, zBack = tp.z - ts.z / 2;
                    // ön pano (1 m'lik modül)
                    {
                        Vector3 a = new Vector3(tp.x - L / 2, 0, zFront + 0.004f), b = new Vector3(tp.x + L / 2, 0, zFront + 0.004f);
                        AddLocalQuad(panel, st, a, b, b + Vector3.up * (top - 0.0f), a + Vector3.up * (top - 0.0f), 0, L / 1f, 0, 1);
                    }
                    PutLocal(goods, pBox, st, new Vector3(tp.x, top + 0.025f, tp.z), new Vector3(L + 0.06f, 0.05f, ts.z + 0.06f), Pal.WoodDark);
                    // pirinç kenar şeridi ve alt süpürgelik
                    PutLocal(goods, pBox, st, new Vector3(tp.x, top - 0.02f, zFront + 0.035f), new Vector3(L + 0.08f, 0.035f, 0.025f), Pal.Brass);
                    PutLocal(goods, pBox, st, new Vector3(tp.x, 0.06f, zFront + 0.03f), new Vector3(L + 0.04f, 0.12f, 0.05f), Pal.WoodDark);
                    // tezgâhın önüne sarkan kilim örtü (kumaşçı/halıcı hep, diğerleri bazen)
                    if (goodsK == 2 || goodsK == 5 || rng.Next(3) == 0)
                    {
                        float kw = Mathf.Min(1.6f, L * 0.36f);
                        float kx = tp.x + (float)(rng.NextDouble() - 0.5) * (L - kw - 0.4f);
                        CarpetBox(carpet, st, new Vector3(kx, top - 0.3f, zFront + 0.018f), new Vector3(kw, 0.6f, 0.012f));
                        CarpetBox(carpet, st, new Vector3(kx, top + 0.054f, zFront - 0.25f), new Vector3(kw, 0.008f, 0.5f));
                    }
                    FloorGoods(goods, carpet, st, rng, goodsK, signK, tp.x - L / 2, tp.x + L / 2, zFront, vit != null ? vit.localScale.x : L + 2f);
                    // üstündeki mallar: CounterGoodsBuilder
                }

                if (goods.v.Count > 60000) Flush(ref gp, parent, mGoods, meshes, goods.v, goods.uv, goods.t, "Esya");
                if (glow.v.Count > 60000) Flush(ref lp, parent, mGlow, meshes, glow.v, glow.uv, glow.t, "EsyaIsik");
                if (panel.v.Count > 60000) Flush(ref pp, parent, mPanel, meshes, panel.v, panel.uv, panel.t, "TezgahPano");
                if (carpet.v.Count > 60000) Flush(ref cp, parent, mCarpet, meshes, carpet.v, carpet.uv, carpet.t, "HaliAsili");
            }
            Flush(ref gp, parent, mGoods, meshes, goods.v, goods.uv, goods.t, "Esya");
            Flush(ref lp, parent, mGlow, meshes, glow.v, glow.uv, glow.t, "EsyaIsik");
            Flush(ref pp, parent, mPanel, meshes, panel.v, panel.uv, panel.t, "TezgahPano");
            Flush(ref cp, parent, mCarpet, meshes, carpet.v, carpet.uv, carpet.t, "HaliAsili");
            Debug.Log($"[World] Dükkân süslemesi: {shops} dükkân.");
        }

        static readonly Color GlowEmission = new Color(1.25f, 1.15f, 1.05f);

        /// <summary>Mozaik cam lamba: pirinç başlık + renkli soğan gövde + alt topuz. pos = asıldığı (ya da durduğu) üst nokta.</summary>
        static void MosaicLamp(Batch goods, Batch glow, Transform st, Vector3 pos, float r, Pal color, bool standing = false)
        {
            Vector3 c = standing ? pos + new Vector3(0, r * 1.15f, 0) : pos - new Vector3(0, r * 1.2f, 0);
            PutLocal(goods, pCone, st, c + new Vector3(0, r * 0.95f, 0), new Vector3(r * 0.9f, r * 0.45f, r * 0.9f), Pal.Brass);
            PutLocal(glow, pOnion, st, c, new Vector3(r * 2f, r * 2.3f, r * 2f), color);
            PutLocal(goods, pSph, st, c - new Vector3(0, r * 1.2f, 0), new Vector3(r * 0.35f, r * 0.35f, r * 0.35f), Pal.Brass);
        }

        static void CarpetBox(Batch carpet, Transform st, Vector3 pos, Vector3 size)
        {
            var m = st.localToWorldMatrix * Matrix4x4.TRS(pos, Quaternion.identity, size);
            int k = carpet.v.Count;
            foreach (var v in pBox.v) carpet.v.Add(m.MultiplyPoint3x4(v));
            foreach (var v in pBox.v) carpet.uv.Add(new Vector2(v.x + 0.5f, v.y + v.z + 0.5f));
            foreach (int i in pBox.t) carpet.t.Add(k + i);
        }

        /// <summary>
        /// Tezgâhın iki ucunda, vitrin önünde yere konan mallar (çuvallar, vazolar, kumaş topları, katlı kilimler, bakır kazanlar).
        /// Tezgâhın yanındaki boşlukta, tezgâh önünden taşmadan durur; yol daralmaz.
        /// </summary>
        static void FloorGoods(Batch goods, Batch carpet, Transform st, System.Random rng, int goodsK, int signK, float xL, float xR, float zFront, float vitW)
        {
            float room = Mathf.Max(0f, (vitW - (xR - xL)) / 2f - 0.15f);   // tezgâh ucu ile vitrin kenarı arası
            if (room < 0.45f) return;
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            foreach (float side in new[] { -1f, 1f })
            {
                float xEdge = side < 0 ? xL : xR;
                float span = Mathf.Min(room, 1.5f);
                switch (goodsK)
                {
                    case 0:   // baharat çuvalları
                    {
                        int n = Mathf.Clamp(Mathf.FloorToInt(span / 0.5f), 1, 3);
                        for (int i = 0; i < n; i++)
                        {
                            float x = xEdge + side * (0.32f + i * 0.48f);
                            float z = zFront - 0.3f - (i % 2) * 0.12f;
                            float hgt = R(0.42f, 0.55f);
                            PutLocal(goods, pSack, st, new Vector3(x, hgt / 2, z), new Vector3(0.42f, hgt, 0.42f), Pal.Cream);
                            PutLocal(goods, pHeap, st, new Vector3(x, hgt - 0.02f, z), new Vector3(0.4f, R(0.14f, 0.2f), 0.4f), SpiceColors[rng.Next(SpiceColors.Length)]);
                        }
                        break;
                    }
                    case 2:   // dik duran kumaş topları
                    {
                        int n = Mathf.Clamp(Mathf.FloorToInt(span / 0.16f), 2, 7);
                        for (int i = 0; i < n; i++)
                        {
                            float hgt = R(1.0f, 1.35f);
                            PutLocal(goods, pCyl, st, new Vector3(xEdge + side * (0.15f + i * 0.15f), hgt / 2, zFront - 0.35f), new Vector3(0.14f, hgt, 0.14f),
                                     FabricColors[rng.Next(FabricColors.Length)], Quaternion.Euler(R(-6, 6), 0, side * R(4, 10)));
                        }
                        break;
                    }
                    case 3:   // büyük çini vazolar
                    {
                        int n = Mathf.Clamp(Mathf.FloorToInt(span / 0.45f), 1, 3);
                        for (int i = 0; i < n; i++)
                        {
                            float s = R(0.32f, 0.42f);
                            PutLocal(goods, pVase, st, new Vector3(xEdge + side * (0.3f + i * 0.45f), 0, zFront - 0.3f), new Vector3(s, s * R(1.5f, 2f), s), CeramicColors[rng.Next(CeramicColors.Length)]);
                        }
                        break;
                    }
                    case 5:   // katlı kilim yığını
                    {
                        int n = 3 + rng.Next(4);
                        float x = xEdge + side * 0.55f;
                        for (int i = 0; i < n; i++)
                            CarpetBox(carpet, st, new Vector3(x + R(-0.03f, 0.03f), 0.04f + i * 0.075f, zFront - 0.35f), new Vector3(0.85f, 0.07f, 0.6f));
                        break;
                    }
                    default:
                        if (signK == SBakirci || signK == SAntika)   // bakır kazan ve ibrikler
                        {
                            float s = R(0.42f, 0.5f);
                            PutLocal(goods, pSph, st, new Vector3(xEdge + side * 0.4f, s * 0.38f, zFront - 0.3f), new Vector3(s, s * 0.8f, s), Pal.Copper);
                            PutLocal(goods, pVase, st, new Vector3(xEdge + side * 0.85f, 0, zFront - 0.25f), new Vector3(0.22f, 0.42f, 0.22f), Pal.Brass);
                        }
                        break;
                }
            }
        }

        static Material LitTex(string name, Texture2D tex, float smooth)
        {
            var mat = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Esnaf adları (tabela sırası; Tools/tabela.py ile aynı).</summary>
        public static readonly string[] ShopNames =
            { "Kuyumcu", "Sarraf", "Gümüşçü", "Saraciye", "Manifaturacı", "Tuhafiyeci", "Aktar", "Lokumcu", "Antikacı", "Seramikçi", "Bakırcı", "Tesbihçi" };
        const int SKuyumcu = 0, SSarraf = 1, SGumuscu = 2, SSaraciye = 3, SManifatura = 4, STuhafiye = 5, SAktar = 6,
                  SLokumcu = 7, SAntika = 8, SSeramik = 9, SBakirci = 10, STesbih = 11;

        static bool IsJeweller(int signK) => signK == SKuyumcu || signK == SSarraf || signK == SGumuscu || signK == STesbih;

        /// <summary>
        /// DecorateShops ile aynı seçim: vitrin (iç oda) türü, tabela ve tezgâh malı.
        /// Oda türleri: 0 kuyumcu odası, 1 lokumcu odası, 2 seramik odası, 3 kumaş odası, 4 bakır/antika odası.
        /// Tezgâh malı: 0 baharat tepeleri, 1 kutu/mücevher, 2 katlı kumaş, 3 çini kase/vazo, 5 rulo, 6 lokum tepsileri.
        /// </summary>
        /// <summary>Dükkânın tabelasındaki esnaf adı (DecorateShops ile aynı seçim).</summary>
        public static string ShopNameFor(string spotName)
        {
            if (spotName == KebabShopBuilder.Spot) return KebabShopBuilder.Trade;   // Gel Gör Kebap (tek dükkân)
            ShopKinds(Fnv(spotName), out _, out int signK, out _);
            return ShopNames[signK];
        }

        static void ShopKinds(uint h, out int vk, out int signK, out int goodsK)
        {
            int[][] signFor =
            {
                new[] { SKuyumcu, SSarraf, SGumuscu, STesbih },   // kuyumcu odası
                new[] { SLokumcu },                                // lokumcu odası
                new[] { SSeramik },                                // seramik odası
                new[] { SManifatura, STuhafiye, SSaraciye },       // kumaş odası
                new[] { SBakirci, SAntika, SAktar },               // bakır/antika odası
            };
            vk = (int)(h % 5);
            int pick = (int)((h / 5) % 12);
            signK = signFor[vk][pick % signFor[vk].Length];
            switch (signK)
            {
                case SLokumcu: goodsK = 6; break;
                case SSeramik: case SBakirci: goodsK = 3; break;
                case SManifatura: case SSaraciye: goodsK = 2; break;
                case SAktar: goodsK = 0; break;
                default: goodsK = 1; break;   // kuyumcu, sarraf, gümüşçü, tesbihçi, tuhafiye, antikacı
            }
        }
    }
}
