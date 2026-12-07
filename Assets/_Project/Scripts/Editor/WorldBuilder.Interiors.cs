using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Vitrin iç mekânları: her dükkân türü için 3B bir oda kurulur (sahnenin çok altında, geçici),
    /// ön açıklığın önündeki kameradan tek perspektif görüntüsü çekilir ve T_IcMekan_k.png olarak kaydedilir.
    /// Bu görüntü InteriorMapping shader'ı ile vitrin camının arkasında derinlikli oda olarak gösterilir.
    /// Oda ölçüleri shader'daki _Room ile aynı olmalı: yarı genişlik, yarı yükseklik, derinlik, kamera uzaklığı.
    /// </summary>
    public static partial class WorldBuilder
    {
        public const float RoomHH = 1.1442f, RoomD = 2.2f;
        /// <summary>Oda genişlik çeşitleri (yarı genişlik, m): dükkân başına tek oda, vitrine en yakın olan seçilir.</summary>
        public static readonly float[] RoomHWs = { 2.2f, 3.3f, 4.8f };
        public static float RoomDepth(float hw) => Mathf.Lerp(2.4f, 3.2f, Mathf.InverseLerp(2.2f, 4.8f, hw));
        static readonly Vector3 RoomOrigin = new Vector3(0, -300, 0);

        // tek dükkân odaları için (KebabShopBuilder): aynı yer ve aynı kamera
        internal static Vector3 RoomOriginForShop => RoomOrigin;
        internal static void RenderRoomForShop(string path, float hw) => RenderRoom(path, hw);

        /// <summary>Vitrin türü -> kullanıcının dükkân içi görseli (Tools/dukkan_ic/&lt;ad&gt;.webp/png/jpg). Varsa oda çekilmez.</summary>
        static readonly string[] PhotoInteriorNames = { "kuyumcu", "lokumcu", "seramikci", "kumasci", "bakirci" };

        static bool PhotoInterior(int k)
        {
            foreach (var ext in new[] { ".webp", ".png", ".jpg" })
                if (File.Exists("Tools/dukkan_ic/" + PhotoInteriorNames[k] + ext)) return true;
            return false;
        }

        /// <summary>Kullanıcı görsellerini içe alır (Tools/dukkan_ic.py çıktıları) ve oda malzemelerini günceller.</summary>
        [MenuItem("GrandBazaar/World/Dükkân İç Görsellerini Uygula")]
        public static void ApplyPhotoInteriors()
        {
            for (int k = 0; k < 5; k++)
            for (int vi = 0; vi < RoomHWs.Length; vi++)
            {
                string path = ShopTex + $"T_IcMekan_{k}_{vi}.png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (imp != null && PhotoInterior(k))
                {
                    imp.wrapMode = TextureWrapMode.Clamp;
                    imp.mipmapEnabled = true;
                    imp.npotScale = TextureImporterNPOTScale.None;
                    imp.textureCompression = TextureImporterCompression.CompressedHQ;
                    imp.anisoLevel = 4;
                    imp.SaveAndReimport();
                }
                InteriorMaterial(k, vi);
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("GrandBazaar/World/Dükkân İç Mekânlarını Çek")]
        public static void CaptureInteriors()
        {
            BuildPrims();
            var pal = PaletteTexture();
            var mGoods = LitTex("M_Esya", pal, 0.35f);
            var mGlow = LitTex("M_EsyaIsik", pal, 0.6f);
            mGlow.EnableKeyword("_EMISSION");
            mGlow.SetTexture("_EmissionMap", pal);
            mGlow.SetColor("_EmissionColor", GlowEmission * 0.6f);   // oda çekiminde post-process yok: cam lambalar pastel lekeye dönmesin
            PrepareLanterns(false);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            try
            {
                for (int k = 0; k < 5; k++)
                for (int vi = 0; vi < RoomHWs.Length; vi++)
                {
                    if (PhotoInterior(k)) continue;   // kullanıcı görseli var (Tools/dukkan_ic.py üretir)
                    float hw = RoomHWs[vi];
                    var root = new GameObject("TmpOda_" + k);
                    var temps = new List<Object>();
                    BuildRoom(k, hw, root.transform, mGoods, mGlow, temps);
                    string path = ShopTex + $"T_IcMekan_{k}_{vi}.png";
                    RenderRoom(path, hw);
                    Object.DestroyImmediate(root);
                    foreach (var o in temps) Object.DestroyImmediate(o);
                    var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                    if (imp != null)
                    {
                        imp.wrapMode = TextureWrapMode.Clamp;
                        imp.mipmapEnabled = true;
                        imp.maxTextureSize = 4096;
                        imp.npotScale = TextureImporterNPOTScale.ToNearest;   // 4'ün katı olmayan ölçü sıkıştırılamıyor
                        imp.textureCompression = TextureImporterCompression.CompressedHQ;
                        imp.SaveAndReimport();
                    }
                }
            }
            finally
            {
                RenderSettings.fog = fog;
                mGlow.SetColor("_EmissionColor", GlowEmission);   // sokaktaki eşyalar için asıl değer
                EditorUtility.SetDirty(mGlow);
            }
            Debug.Log("[World] Dükkân iç mekânları çekildi (5 tür x 3 genişlik: T_IcMekan_k_v).");
        }

        static void RenderRoom(string path, float hw)
        {
            int h = 960;
            int w = Mathf.RoundToInt(h * hw / RoomHH);
            var go = new GameObject("TmpOdaKamera");
            var cam = go.AddComponent<Camera>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.fieldOfView = 2f * Mathf.Atan(RoomHH / RoomD) * Mathf.Rad2Deg;
            cam.aspect = hw / RoomHH;
            go.transform.SetPositionAndRotation(RoomOrigin + new Vector3(0, 0, RoomD), Quaternion.LookRotation(Vector3.back));
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        static void BuildRoom(int k, float hw, Transform root, Material mGoods, Material mGlow, List<Object> temps)
        {
            float hh = RoomHH, L = RoomDepth(hw);
            var goods = new Batch(); var glow = new Batch();
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            // sıcak tonlar: kuyumcu bordo kadife, lambacı koyu ahşap, çinici ve kumaşçı sıcak sıva, bakırcı koyu ahşap
            Color[] wallCols = { new Color(0.42f, 0.08f, 0.12f), new Color(0.82f, 0.66f, 0.6f), new Color(0.84f, 0.74f, 0.58f), new Color(0.86f, 0.76f, 0.6f), new Color(0.32f, 0.22f, 0.15f) };
            Material Mat(string tex, Color c, float sm)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", c);
                if (tex != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
                m.SetFloat("_Smoothness", sm);
                temps.Add(m);
                return m;
            }
            var wall = Mat(TexDir + "T_Siva.png", wallCols[k], 0.15f);
            var floor = Mat(TexDir + "T_Zemin.png", new Color(0.7f, 0.6f, 0.5f), 0.3f);
            floor.mainTextureScale = new Vector2(2, 2);
            var ceil = Mat(TexDir + "T_TavanSiva.png", new Color(0.5f, 0.4f, 0.29f), 0.05f);   // açık tavan ışığın altında beyaz şeritlere dönüşüyordu

            void Shell(string n, Material m, Vector3 pos, Vector3 size)
            {
                var g = new GameObject(n);
                g.transform.SetParent(root, false);
                g.transform.position = RoomOrigin + pos;
                g.transform.localScale = size;
                g.AddComponent<MeshFilter>().sharedMesh = cube;
                g.AddComponent<MeshRenderer>().sharedMaterial = m;
            }
            float zc = -L / 2 + 0.1f, lenZ = L + 0.4f;
            Shell("Zemin", floor, new Vector3(0, -hh - 0.05f, zc), new Vector3(2 * hw + 0.4f, 0.1f, lenZ));
            Shell("Tavan", ceil, new Vector3(0, hh + 0.05f, zc), new Vector3(2 * hw + 0.4f, 0.1f, lenZ));
            Shell("Arka", wall, new Vector3(0, 0, -L - 0.05f), new Vector3(2 * hw + 0.4f, 2 * hh + 0.4f, 0.1f));
            Shell("Sol", wall, new Vector3(-hw - 0.05f, 0, zc), new Vector3(0.1f, 2 * hh + 0.4f, lenZ));
            Shell("Sag", wall, new Vector3(hw + 0.05f, 0, zc), new Vector3(0.1f, 2 * hh + 0.4f, lenZ));

            // duvar eteği (0,7 m): çinici/kumaşçıda çini, diğerlerinde ahşap lambri
            {
                float wy = -hh + 0.35f;
                var tileTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "T_IznikKaro.png");
                var etek = (k == 2 || k == 3) && tileTex != null ? Mat(TexDir + "T_IznikKaro.png", Color.white, 0.6f) : Mat(ShopTex + "T_TezgahAhsap.png", new Color(0.75f, 0.6f, 0.45f), 0.3f);
                bool tile = (k == 2 || k == 3) && tileTex != null;
                etek.mainTextureScale = tile ? new Vector2(2 * hw / 0.35f, 2f) : new Vector2(2 * hw / 0.7f, 1f);   // karo 35 cm
                Shell("EtekArka", etek, new Vector3(0, wy, -L + 0.01f), new Vector3(2 * hw, 0.7f, 0.02f));
                var etekYan = Mat(tile ? TexDir + "T_IznikKaro.png" : ShopTex + "T_TezgahAhsap.png",
                                  (k == 2 || k == 3) ? Color.white : new Color(0.75f, 0.6f, 0.45f), 0.4f);
                etekYan.mainTextureScale = tile ? new Vector2(lenZ / 0.35f, 2f) : new Vector2(lenZ / 0.7f, 1f);
                Shell("EtekSol", etekYan, new Vector3(-hw + 0.01f, wy, zc), new Vector3(0.02f, 0.7f, lenZ));
                Shell("EtekSag", etekYan, new Vector3(hw - 0.01f, wy, zc), new Vector3(0.02f, 0.7f, lenZ));
                // tavan kirişleri
                var kiris = Mat(ShopTex + "T_TezgahAhsap.png", new Color(0.45f, 0.3f, 0.2f), 0.2f);
                for (float bz = -L + 0.3f; bz < 0; bz += 0.8f)
                    Shell("Kiris", kiris, new Vector3(0, hh - 0.06f, bz), new Vector3(2 * hw, 0.12f, 0.14f));
                // yerde kilim
                var kilim = Mat(ShopTex + "T_Mal_5.png", Color.white, 0.1f);
                Shell("Kilim", kilim, new Vector3(0, -hh + 0.005f, -L * 0.45f), new Vector3(Mathf.Min(2 * hw - 0.8f, 3f), 0.01f, L * 0.5f));
            }
            // tavandan sarkan pirinç fener(ler)
            void Lantern(Vector3 top)
            {
                var f = new GameObject("OdaFener");
                f.transform.SetParent(root, false);
                f.transform.position = RoomOrigin + top - new Vector3(0, 0.62f * 0.8f, 0);
                f.transform.localScale = Vector3.one * 0.8f;
                foreach (var (mesh, mat) in new[] { (lanternBrass, brassMat), (lanternGlass, glassAmber) })
                {
                    var g = new GameObject("Parca");
                    g.transform.SetParent(f.transform, false);
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                }
            }

            void G(Prim p, Vector3 pos, Vector3 size, Pal c, bool lit = false, Quaternion? rot = null) =>
                Put(lit ? glow : goods, p, Matrix4x4.TRS(RoomOrigin + pos, rot ?? Quaternion.identity, size), c);
            // raflar: arka duvar ve iki yan duvar (kalın raf + ön pervaz + konsol)
            float[] shelfY = { -0.45f, 0.1f, 0.62f };
            const Pal shelfCol = Pal.WoodDark;
            foreach (float y in shelfY)
            {
                G(pBox, new Vector3(0, y, -L + 0.18f), new Vector3(2 * hw - 0.1f, 0.05f, 0.34f), shelfCol);
                G(pBox, new Vector3(0, y + 0.03f, -L + 0.345f), new Vector3(2 * hw - 0.1f, 0.03f, 0.02f), k == 0 ? Pal.Gold : Pal.Brass);
                for (float bx = -hw + 0.4f; bx < hw - 0.2f; bx += 1.1f)
                    G(pBox, new Vector3(bx, y - 0.08f, -L + 0.06f), new Vector3(0.04f, 0.12f, 0.1f), Pal.WoodDark);
                foreach (float sx in new[] { -1f, 1f })
                {
                    G(pBox, new Vector3(sx * (hw - 0.17f), y, -L / 2 - 0.25f), new Vector3(0.32f, 0.05f, L - 0.6f), shelfCol);
                    G(pBox, new Vector3(sx * (hw - 0.33f), y + 0.03f, -L / 2 - 0.25f), new Vector3(0.02f, 0.03f, L - 0.6f), k == 0 ? Pal.Gold : Pal.Brass);
                }
            }
            // raflardaki mallar, arka duvar dolabı ve arkadaki tezgâh
            CounterGoodsBuilder.Room(k, hw, hh, L, shelfY, root, RoomOrigin, temps);

            if (k == 3)   // kumaşçı: yan duvarlarda renk geçişli kumaşlar, tavan rayından sarkan şallar
            {
                Pal[] grad = { Pal.Velvet, Pal.FabricRed, Pal.FabricOrange, Pal.FabricYellow, Pal.Cream, Pal.FabricGreen, Pal.FabricBlue, Pal.FabricPurple };
                foreach (float sx in new[] { -1f, 1f })
                {
                    int i = 0;
                    for (float z = -L + 0.3f; z <= -0.3f; z += 0.14f, i++)
                        G(pBox, new Vector3(sx * (hw - 0.05f), 0.15f, z), new Vector3(0.02f, 1.4f, 0.13f), grad[(i / 2) % grad.Length]);
                }
                G(pBox, new Vector3(0, hh - 0.18f, -L + 0.5f), new Vector3(2 * hw - 0.6f, 0.03f, 0.03f), Pal.Brass);
                int si = 0;
                for (float x = -hw + 0.5f; x <= hw - 0.5f; x += 0.22f, si++)
                    if (si % 6 < 3) G(pBox, new Vector3(x, hh - 0.18f - 0.3f, -L + 0.5f), new Vector3(0.2f, 0.6f, 0.01f), grad[si % grad.Length]);
                Lantern(new Vector3(-hw * 0.4f, hh - 0.15f, -L * 0.7f));
                Lantern(new Vector3(hw * 0.4f, hh - 0.15f, -L * 0.7f));
            }
            else Lantern(new Vector3(0, hh - 0.15f, -L * 0.6f));

            foreach (var (b, m, n) in new[] { (goods, mGoods, "Esya"), (glow, mGlow, "Isik") })
            {
                if (b.t.Count == 0) continue;
                var mesh = MakeMesh("Oda_" + n, b.v, b.uv, b.t);
                temps.Add(mesh);
                var g = new GameObject("Oda_" + n);
                g.transform.SetParent(root, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = m;
            }

            // iç ışıklar
            Color warm = k == 0 ? new Color(1f, 0.88f, 0.7f) : new Color(1f, 0.78f, 0.55f);
            var lightPos = new List<Vector3> { new Vector3(0, 0.1f, -0.5f) };
            int nl = Mathf.Max(2, Mathf.RoundToInt(hw / 0.7f));
            for (int i = 0; i < nl; i++) lightPos.Add(new Vector3(-hw + (i + 0.5f) * 2 * hw / nl, hh - 0.65f, -L * 0.5f));
            foreach (var lp in lightPos)
            {
                var lg = new GameObject("OdaIsik");
                lg.transform.SetParent(root, false);
                lg.transform.position = RoomOrigin + lp;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = warm;
                l.intensity = k == 1 ? 0.9f : 1.6f;
                l.range = 4.5f;
                l.shadows = LightShadows.None;
            }
        }
    }
}
