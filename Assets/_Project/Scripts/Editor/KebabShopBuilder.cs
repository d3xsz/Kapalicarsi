using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Tek dükkân: Gel Gör Kebap (Dukkan_Ic_061). Var olan tabelanın önüne ışıklı kebapçı tabelası, tezgâha döner, mangal ve tabaklar.
    /// Hepsi World_Kapalicarsi/KebapDukkani altında; o dükkânın eski tezgâh malları kapatılır. Başka dükkâna dokunmaz.
    /// Tabela dokusu: Tools/kebap_tabela.py.
    /// </summary>
    public static class KebabShopBuilder
    {
        public const string Spot = "Dukkan_Ic_061", Trade = "Kebapçı";
        const string ParentName = "KebapDukkani";
        const string MeshPath = "Assets/_Project/Art/Generated/KebapDukkani_Mesh.asset";
        const string Tex = "Assets/_Project/Art/Textures/Shops/T_GelGorKebap.png", TexGlow = "Assets/_Project/Art/Textures/Shops/T_GelGorKebap_Isik.png";
        const string SignMatPath = "Assets/_Project/Resources/Malzeme/M_GelGorKebap_Tabela.mat";
        const string ShopTex = "Assets/_Project/Art/Textures/Shops/", TexDir = "Assets/_Project/Art/Textures/";
        const string RoomTex = ShopTex + "T_IcMekan_Kebap.png", RoomMatPath = "Assets/_Project/Materials/World/M_IcMekan_Kebap.mat";
        const int RoomVariant = 2;   // 9 m'lik vitrin: en geniş oda (yarı genişlik 4,8 m)

        [MenuItem("GrandBazaar/World/Gel Gör Kebap")]
        public static void Build()
        {
            var world = GameObject.Find("World_Kapalicarsi");
            GameObject shopGo = GameObject.Find(Spot);
            if (world == null || shopGo == null) { Debug.LogError("[Kebap] World_Kapalicarsi ya da " + Spot + " yok."); return; }
            Transform shop = shopGo.transform;
            Transform old = world.transform.Find(ParentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var parent = new GameObject(ParentName).transform;
            parent.SetParent(world.transform, false);
            var meshes = new List<Mesh>();

            // ---- tabela: var olan tabela tahtasının tam önüne
            Transform board = shop.Find("Tabela");
            Vector3 bl = board.localPosition, bs = board.localScale;
            var sign = new GameObject("Tabela_GelGorKebap");
            sign.transform.SetParent(parent, false);
            sign.transform.SetPositionAndRotation(shop.TransformPoint(bl + new Vector3(0, 0, bs.z / 2f + 0.03f)), shop.rotation);
            var quad = new Mesh { name = "GelGorKebap_Tabela" };
            float hw = bs.x / 2f - 0.01f, hh = bs.y / 2f - 0.01f;
            quad.SetVertices(new[] { new Vector3(-hw, -hh, 0), new Vector3(hw, -hh, 0), new Vector3(hw, hh, 0), new Vector3(-hw, hh, 0) });
            quad.SetUVs(0, new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) });   // sokaktan bakınca -x sağda
            quad.SetNormals(new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
            quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            quad.RecalculateBounds();
            meshes.Add(quad);
            sign.AddComponent<MeshFilter>().sharedMesh = quad;
            var sr = sign.AddComponent<MeshRenderer>();
            sr.sharedMaterial = SignMaterial();
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(sign, StaticEditorFlags.OccludeeStatic);

            // ---- tezgâh: eski malları kapat, yerine kebapçı malları
            Transform oldGoods = world.transform.Find("TezgahMallari/Mal_" + Spot);
            if (oldGoods != null) oldGoods.gameObject.SetActive(false);
            Transform counter = shop.Find("Tezgah");
            Vector3 cs = counter.localScale;
            Vector3 top = oldGoods != null ? oldGoods.position : shop.TransformPoint(counter.localPosition + Vector3.up * (cs.y / 2f + 0.058f));
            var goods = new GameObject("Mal_GelGorKebap");
            goods.transform.SetParent(parent, false);
            goods.transform.SetPositionAndRotation(top, shop.rotation);
            var lods = new LOD[2];
            for (int far = 0; far < 2; far++)
            {
                var p = new PropMesh();
                Goods(p, far == 1, cs.x);
                GameObject part = p.Make(far == 1 ? "Uzak" : "Yakin", goods.transform, meshes);
                meshes[meshes.Count - 1].name = "GelGorKebap_Mal_" + part.name;
                GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.OccludeeStatic);
                lods[far] = new LOD(far == 1 ? 0f : 0.45f, new[] { part.GetComponent<Renderer>() });
            }
            var group = goods.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.RecalculateBounds();

            // döner ocağının sıcak ışığı (gölgesiz)
            var lightGo = new GameObject("Isik_Ocak");
            lightGo.transform.SetParent(goods.transform, false);
            lightGo.transform.localPosition = new Vector3(-cs.x / 2f + 0.45f, 0.45f, 0.1f);
            var li = lightGo.AddComponent<Light>();
            li.type = LightType.Point;
            li.color = new Color(1f, 0.55f, 0.22f);
            li.range = 2.6f;
            li.intensity = 1.0f;
            li.shadows = LightShadows.None;

            InteriorQuad(shop, parent, meshes);

            Directory.CreateDirectory(Path.GetDirectoryName(MeshPath));
            AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.CreateAsset(meshes[0], MeshPath);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], MeshPath);
            AssetDatabase.SaveAssets();

            // saklanma yerindeki esnaf adı (ipucu yazısı için)
            var spot = shop.GetComponent<HideSpot>();
            if (spot != null)
            {
                var so = new SerializedObject(spot);
                so.FindProperty("shopName").stringValue = Trade;
                so.ApplyModifiedProperties();
            }
            EditorSceneManager.MarkSceneDirty(shop.gameObject.scene);
            Debug.Log("[Kebap] Gel Gör Kebap kuruldu: " + Spot);
        }

        static Material SignMaterial()
        {
            foreach (string path in new[] { Tex, TexGlow })
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti == null) continue;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 8;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(SignMatPath);
            if (m == null)
            {
                m = new Material(PropMesh.Existing("M_SandikIsaret"));
                AssetDatabase.CreateAsset(m, SignMatPath);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.35f);
            m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexGlow));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white * 1.5f);   // harfler bloom ile parlasın (fazlası sarıya kaçıyor)
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // yoksa URP ışımayı atıyor
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Glow(string name, Color color, float glow)
        {
            Material m = PropMesh.Mat(name, color, 0f, 0.3f, glow);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        /// <summary>Tezgâhın üstü (y = 0 üst yüz, +z sokak, x boyunca w genişlik).</summary>
        static void Goods(PropMesh p, bool far, float w)
        {
            Material steel = PropMesh.Mat("M_Kebap_Celik", new Color(0.62f, 0.63f, 0.64f), 0.85f, 0.55f);
            Material dark = PropMesh.Mat("M_Kebap_Kara", new Color(0.12f, 0.11f, 0.1f), 0.6f, 0.35f);
            Material meat = PropMesh.Mat("M_Kebap_Et", new Color(0.6f, 0.33f, 0.17f), 0f, 0.35f, 0.12f);
            Material crust = PropMesh.Mat("M_Kebap_Kizarik", new Color(0.33f, 0.15f, 0.07f), 0f, 0.3f, 0.1f);
            Material pepper = PropMesh.Mat("M_Kebap_Biber", new Color(0.25f, 0.55f, 0.16f), 0f, 0.6f);
            Material tomato = PropMesh.Mat("M_Kebap_Domates", new Color(0.82f, 0.16f, 0.1f), 0f, 0.65f);
            Material plate = PropMesh.Mat("M_Kebap_Tabak", new Color(0.93f, 0.92f, 0.88f), 0f, 0.7f);
            Material rice = PropMesh.Mat("M_Kebap_Pilav", new Color(0.95f, 0.9f, 0.76f), 0f, 0.2f);
            Material bread = PropMesh.Mat("M_Kebap_Lavas", new Color(0.88f, 0.75f, 0.52f), 0f, 0.15f);
            Material onion = PropMesh.Mat("M_Kebap_Sogan", new Color(0.72f, 0.45f, 0.58f), 0f, 0.4f);
            Material copper = PropMesh.Existing("M_Bakir") ?? PropMesh.Mat("M_Kebap_Bakir", new Color(0.72f, 0.4f, 0.22f), 0.9f, 0.6f);
            Material heat = Glow("M_Kebap_Ocak", new Color(1f, 0.42f, 0.12f), 2.2f);
            Material coal = Glow("M_Kebap_Kor", new Color(0.6f, 0.12f, 0.03f), 0.9f);
            int seg = far ? 6 : 12;
            float x0 = -w / 2f;

            // ---- döner: ayaklı tabla, şiş, et konisi, arkada kızaran ocak
            float dx = x0 + 0.42f;
            p.Lathe(steel, PropMesh.At(dx, 0, 0), seg, (0f, 0f), (0.2f, 0f), (0.2f, 0.03f), (0.02f, 0.035f));
            p.Lathe(steel, PropMesh.At(dx, 0, 0), far ? 4 : 6, (0.012f, 0.03f), (0.012f, 0.86f), (0f, 0.88f));
            if (far) p.Lathe(meat, PropMesh.At(dx, 0, 0), 6, (0f, 0.09f), (0.11f, 0.1f), (0.16f, 0.62f), (0f, 0.66f));
            else
            {
                // katmanlı et: kızarık ve açık halkalar
                var prof = new List<(float, float)> { (0f, 0.08f) };
                for (int i = 0; i <= 10; i++)
                {
                    float y = 0.1f + i * 0.052f, r = Mathf.Lerp(0.11f, 0.165f, i / 10f) + (i % 2 == 0 ? 0.006f : -0.004f);
                    prof.Add((r, y));
                }
                prof.Add((0f, 0.67f));
                p.Lathe(meat, PropMesh.At(dx, 0, 0), 14, prof.ToArray());
                for (int i = 0; i < 5; i++)
                {
                    float y = 0.15f + i * 0.1f, r = Mathf.Lerp(0.115f, 0.162f, (y - 0.1f) / 0.52f) + 0.004f;
                    p.Lathe(crust, PropMesh.At(dx, 0, 0), 14, (r, y), (r + 0.003f, y + 0.02f), (r, y + 0.04f));
                }
            }
            p.Box(dark, new Vector3(dx, 0.4f, -0.2f), new Vector3(0.42f, 0.72f, 0.05f), null, 0.01f);
            for (int i = 0; i < 3; i++) p.Box(heat, new Vector3(dx, 0.2f + i * 0.21f, -0.172f), new Vector3(0.32f, 0.15f, 0.01f), null, 0.004f);

            // ---- mangal: közde şişler
            float mx = x0 + 1.35f;
            p.Box(dark, new Vector3(mx, 0.07f, 0), new Vector3(0.95f, 0.14f, 0.34f), null, 0.01f);
            p.Box(coal, new Vector3(mx, 0.141f, 0), new Vector3(0.88f, 0.004f, 0.27f), null, 0.001f);
            if (!far)
                for (int i = 0; i < 16; i++)
                {
                    float cx = mx - 0.4f + (i % 8) * 0.11f + (i / 8) * 0.05f, cz = -0.08f + (i / 8) * 0.13f;
                    p.Box(dark, new Vector3(cx, 0.15f, cz), new Vector3(0.05f, 0.025f, 0.04f), Quaternion.Euler(0, i * 37, 0), 0.006f);
                }
            for (int k = 0; k < 6; k++)
            {
                float sx = mx - 0.36f + k * 0.145f;
                p.Tube(steel, new[] { new Vector3(sx, 0.2f, -0.22f), new Vector3(sx, 0.2f, 0.24f) }, 0.005f, far ? 3 : 4);
                bool adana = k % 3 == 2;
                if (adana)   // kıyma kebabı: uzun, yassı
                {
                    p.Tube(crust, new[] { new Vector3(sx, 0.2f, -0.15f), new Vector3(sx, 0.2f, 0.15f) }, 0.022f, far ? 4 : 7);
                    continue;
                }
                for (int j = 0; j < 6; j++)
                {
                    float z = -0.15f + j * 0.06f;
                    Material piece = j % 3 == 1 ? (k % 2 == 0 ? pepper : tomato) : (j % 2 == 0 ? meat : crust);
                    p.Box(piece, new Vector3(sx, 0.2f, z), new Vector3(0.04f, 0.038f, 0.045f), Quaternion.Euler(j * 11, 0, k * 9), far ? 0f : 0.006f);
                }
            }

            // ---- tabaklar: pilav, et, domates, biber
            float px = x0 + 2.35f;
            for (int t = 0; t < 2; t++)
            {
                float cx = px + t * 0.42f, cz = t == 0 ? 0.05f : -0.05f;
                p.Lathe(plate, PropMesh.At(cx, 0, cz), seg + 4, (0f, 0f), (0.1f, 0f), (0.17f, 0.025f), (0.165f, 0.03f), (0.09f, 0.012f), (0f, 0.012f));
                p.Sphere(rice, new Vector3(cx - 0.05f, 0.02f, cz + 0.02f), new Vector3(0.07f, 0.04f, 0.06f), far ? 6 : 10);
                for (int k = 0; k < (far ? 2 : 5); k++)
                    p.Box(t == 0 ? crust : meat, new Vector3(cx + 0.06f, 0.03f + (k % 2) * 0.012f, cz - 0.06f + k * 0.03f), new Vector3(0.06f, 0.022f, 0.025f), Quaternion.Euler(0, 25 + k * 13, 0), far ? 0f : 0.005f);
                p.Sphere(tomato, new Vector3(cx + 0.02f, 0.03f, cz + 0.1f), new Vector3(0.03f, 0.022f, 0.03f), far ? 5 : 8);
                p.Tube(pepper, new[] { new Vector3(cx - 0.1f, 0.03f, cz - 0.08f), new Vector3(cx - 0.02f, 0.032f, cz - 0.1f), new Vector3(cx + 0.07f, 0.03f, cz - 0.11f) }, 0.012f, far ? 3 : 6, false, 0.004f);
            }

            // ---- lavaş yığını
            float lx = x0 + 3.45f;
            p.Lathe(copper, PropMesh.At(lx, 0, 0), seg, (0f, 0f), (0.2f, 0f), (0.21f, 0.015f), (0f, 0.015f));
            for (int i = 0; i < (far ? 1 : 6); i++)
            {
                float y = 0.015f + i * 0.008f;
                p.Lathe(bread, PropMesh.At(lx + (i % 2) * 0.008f, y, (i % 3) * 0.006f), seg + 2, (0f, 0f), (0.17f, 0f), (0.175f, far ? 0.045f : 0.006f), (0f, far ? 0.045f : 0.007f));
            }

            // ---- soğan-sumak kâsesi
            float ox = x0 + 3.95f;
            p.Lathe(copper, PropMesh.At(ox, 0, 0.04f), seg, (0f, 0f), (0.05f, 0f), (0.09f, 0.05f), (0.095f, 0.06f), (0f, 0.045f));
            if (!far)
                for (int i = 0; i < 7; i++)
                    p.Tube(onion, new[] { new Vector3(ox - 0.05f + i * 0.015f, 0.055f, 0.0f + (i % 3) * 0.02f), new Vector3(ox - 0.02f + i * 0.012f, 0.06f, 0.07f - (i % 2) * 0.02f) }, 0.006f, 4);

            // ---- ayran bardakları
            for (int i = 0; i < 4; i++)
            {
                float ax = x0 + 4.3f + (i % 2) * 0.13f, az = -0.08f + (i / 2) * 0.15f;
                if (ax > w / 2f - 0.07f) ax = w / 2f - 0.07f;
                p.Lathe(plate, PropMesh.At(ax, 0, az), seg, (0f, 0f), (0.035f, 0f), (0.045f, 0.12f), (0.04f, 0.125f), (0f, 0.118f));
            }
        }
    

        // ------------------------------------------------------------------ İç oda (vitrin camının arkası)

        /// <summary>Kebapçı odasının görüntüsünü çeker (öteki odalarla aynı kamera ve ölçü), sonra dükkânı yeniden kurar.</summary>
        [MenuItem("GrandBazaar/World/Gel Gör Kebap İç Odasını Çek")]
        public static void CaptureRoom()
        {
            float hw = WorldBuilder.RoomHWs[RoomVariant];
            var root = new GameObject("TmpOda_Kebap");
            var temps = new List<Object>();
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            try
            {
                BuildRoom(hw, root.transform, temps);
                WorldBuilder.RenderRoomForShop(RoomTex, hw);
            }
            finally
            {
                RenderSettings.fog = fog;
                Object.DestroyImmediate(root);
                foreach (var o in temps) Object.DestroyImmediate(o);
            }
            var imp = (TextureImporter)AssetImporter.GetAtPath(RoomTex);
            if (imp != null)
            {
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = 4096;
                imp.npotScale = TextureImporterNPOTScale.ToNearest;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            Build();
        }

        /// <summary>Toplu iç oda yüzeyinin (kasanın 0,006 m arkası) hemen önüne bu dükkânın kendi oda yüzeyi.</summary>
        static void InteriorQuad(Transform shop, Transform parent, List<Mesh> meshes)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(RoomTex);
            Transform vit = shop.Find("Vitrin");
            Material baseMat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/World/M_IcMekan_4_{RoomVariant}.mat");
            if (tex == null || vit == null || baseMat == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(RoomMatPath);
            if (mat == null) { mat = new Material(baseMat); AssetDatabase.CreateAsset(mat, RoomMatPath); }
            else mat.CopyPropertiesFromMaterial(baseMat);
            float hw = WorldBuilder.RoomHWs[RoomVariant];
            mat.SetTexture("_RoomTex", tex);
            mat.SetVector("_Room", new Vector4(hw, WorldBuilder.RoomHH, WorldBuilder.RoomDepth(hw), WorldBuilder.RoomD));
            EditorUtility.SetDirty(mat);

            Vector3 vp = vit.localPosition, vs = vit.localScale;
            float z = vp.z + vs.z / 2f + 0.012f - 0.003f, w = vs.x, y0 = vp.y - vs.y / 2f, y1 = vp.y + vs.y / 2f, cx = vp.x;
            var q = new Mesh { name = "GelGorKebap_IcOda" };
            q.SetVertices(new[] { new Vector3(cx - w / 2, y0, z), new Vector3(cx + w / 2, y0, z), new Vector3(cx + w / 2, y1, z), new Vector3(cx - w / 2, y1, z) });
            q.SetUVs(0, new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) });   // toplu yüzeyle aynı (aynasız)
            q.SetNormals(new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
            q.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            q.RecalculateTangents();
            q.RecalculateBounds();
            meshes.Add(q);
            var go = new GameObject("IcOda_GelGorKebap");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(shop.position, shop.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = q;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
        }

        /// <summary>Lokanta: karo duvar, ocakbaşı ve davlumbaz, döner, yemek listesi, taş fırın, içecek dolabı, masalar, sarkan lambalar.</summary>
        static void BuildRoom(float hw, Transform root, List<Object> temps)
        {
            float hh = WorldBuilder.RoomHH, L = WorldBuilder.RoomDepth(hw), F = -hh;
            Vector3 O = WorldBuilder.RoomOriginForShop;
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            Material M(Color c, float sm, float met = 0f, string tex = null, float glow = 0f)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", sm);
                m.SetFloat("_Metallic", met);
                if (tex != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
                if (glow > 0)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", c * glow);
                    if (tex != null) m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                temps.Add(m);
                return m;
            }
            void Shell(Material m, Vector3 pos, Vector3 size, Vector2 tile)
            {
                var mm = m;
                if (tile != Vector2.one) { mm = new Material(m) { mainTextureScale = tile }; temps.Add(mm); }
                var g = new GameObject("Kabuk");
                g.transform.SetParent(root, false);
                g.transform.position = O + pos;
                g.transform.localScale = size;
                g.AddComponent<MeshFilter>().sharedMesh = cube;
                g.AddComponent<MeshRenderer>().sharedMaterial = mm;
            }
            // dokulu düz yüzey; u kameradan bakınca soldan sağa (kamera -z'ye bakar, solu +x)
            void Quad(Material m, Vector3 c, Vector3 right, Vector3 up, Vector3 facing)
            {
                var mesh = new Mesh();
                mesh.SetVertices(new[] { O + c - right - up, O + c + right - up, O + c + right + up, O + c - right + up });
                mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                bool flip = Vector3.Dot(Vector3.Cross(right, up), facing) < 0;   // 0,1,2 sırası cross(right, up) yönüne bakar
                mesh.SetTriangles(flip ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }, 0);
                mesh.RecalculateNormals();
                temps.Add(mesh);
                var g = new GameObject("Yuzey");
                g.transform.SetParent(root, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = m;
            }

            // ---- kabuk: sıva duvar, karo etek, taş zemin, sıva tavan
            var wall = M(new Color(0.9f, 0.83f, 0.7f), 0.12f, 0f, TexDir + "T_Siva.png");
            var floor = M(new Color(0.62f, 0.52f, 0.44f), 0.3f, 0f, TexDir + "T_Zemin.png");
            var ceil = M(new Color(0.55f, 0.47f, 0.38f), 0.05f, 0f, TexDir + "T_TavanSiva.png");
            var tile = M(Color.white, 0.75f, 0f, ShopTex + "T_KebapKaro.png");
            float zc = -L / 2 + 0.1f, lenZ = L + 0.4f;
            Shell(floor, new Vector3(0, F - 0.05f, zc), new Vector3(2 * hw + 0.4f, 0.1f, lenZ), new Vector2(3, 2));
            Shell(ceil, new Vector3(0, hh + 0.05f, zc), new Vector3(2 * hw + 0.4f, 0.1f, lenZ), Vector2.one);
            Shell(wall, new Vector3(0, 0, -L - 0.05f), new Vector3(2 * hw + 0.4f, 2 * hh + 0.4f, 0.1f), Vector2.one);
            Shell(wall, new Vector3(-hw - 0.05f, 0, zc), new Vector3(0.1f, 2 * hh + 0.4f, lenZ), Vector2.one);
            Shell(wall, new Vector3(hw + 0.05f, 0, zc), new Vector3(0.1f, 2 * hh + 0.4f, lenZ), Vector2.one);
            const float tileH = 1.05f;
            Shell(tile, new Vector3(0, F + tileH / 2, -L + 0.01f), new Vector3(2 * hw, tileH, 0.02f), new Vector2(2 * hw / 0.6f, tileH / 0.6f));
            Shell(tile, new Vector3(-hw + 0.01f, F + tileH / 2, zc), new Vector3(0.02f, tileH, lenZ), new Vector2(lenZ / 0.6f, tileH / 0.6f));
            Shell(tile, new Vector3(hw - 0.01f, F + tileH / 2, zc), new Vector3(0.02f, tileH, lenZ), new Vector2(lenZ / 0.6f, tileH / 0.6f));

            var p = new PropMesh();
            var steel = M(new Color(0.66f, 0.67f, 0.68f), 0.6f, 0.85f);
            var dark = M(new Color(0.14f, 0.13f, 0.12f), 0.35f, 0.5f);
            var copper = M(new Color(0.78f, 0.45f, 0.26f), 0.6f, 0.9f);
            var brass = M(new Color(0.8f, 0.62f, 0.3f), 0.6f, 0.9f);
            var wood = M(new Color(0.38f, 0.23f, 0.13f), 0.3f);
            var woodLight = M(new Color(0.6f, 0.42f, 0.26f), 0.3f);
            var meat = M(new Color(0.6f, 0.33f, 0.17f), 0.35f);
            var crust = M(new Color(0.36f, 0.17f, 0.08f), 0.3f);
            var pepper = M(new Color(0.25f, 0.55f, 0.16f), 0.6f);
            var redPep = M(new Color(0.72f, 0.1f, 0.06f), 0.55f);
            var tomato = M(new Color(0.85f, 0.18f, 0.1f), 0.6f);
            var white = M(new Color(0.92f, 0.91f, 0.88f), 0.6f);
            var stone = M(new Color(0.86f, 0.82f, 0.74f), 0.15f);
            var brick = M(new Color(0.55f, 0.24f, 0.15f), 0.15f);
            var coal = M(new Color(1f, 0.32f, 0.07f), 0.2f, 0f, null, 2.2f);
            var heat = M(new Color(1f, 0.45f, 0.14f), 0.2f, 0f, null, 2.6f);
            var fire = M(new Color(1f, 0.55f, 0.18f), 0.2f, 0f, null, 3f);
            var bulb = M(new Color(1f, 0.85f, 0.6f), 0.2f, 0f, null, 3f);
            var fridgeGlow = M(new Color(0.75f, 0.82f, 0.9f), 0.8f, 0f, null, 0.45f);
            var ayranCol = M(new Color(0.95f, 0.95f, 0.93f), 0.5f);
            var salgam = M(new Color(0.45f, 0.05f, 0.18f), 0.8f);
            var soda = M(new Color(0.3f, 0.55f, 0.3f), 0.8f);

            // ---- ocakbaşı: uzun mangal, közde şişler, üstünde bakır davlumbaz (arka duvar, sol)
            {
                float gx = -2.5f, gw = 3.0f, gd = 0.75f, gz = -L + gd / 2 + 0.02f, top = F + 0.85f;
                p.Box(steel, new Vector3(gx, F + 0.425f, gz), new Vector3(gw, 0.85f, gd), null, 0.01f);
                p.Box(dark, new Vector3(gx, F + 0.4f, gz + gd / 2 + 0.005f), new Vector3(gw - 0.2f, 0.55f, 0.01f), null, 0.004f);
                p.Box(coal, new Vector3(gx, top + 0.003f, gz), new Vector3(gw - 0.16f, 0.01f, gd - 0.16f), null, 0.002f);
                for (int k = 0; k < 14; k++)
                {
                    float sx = gx - gw / 2 + 0.2f + k * (gw - 0.4f) / 13f;
                    p.Tube(steel, new[] { new Vector3(sx, top + 0.06f, gz - gd / 2 + 0.05f), new Vector3(sx, top + 0.06f, gz + gd / 2 + 0.1f) }, 0.006f, 4);
                    for (int j = 0; j < 6; j++)
                    {
                        Material piece = k % 4 == 3 ? crust : (j % 3 == 1 ? (k % 2 == 0 ? redPep : pepper) : (j % 2 == 0 ? meat : crust));
                        if (k % 4 == 3) { if (j == 0) p.Tube(crust, new[] { new Vector3(sx, top + 0.06f, gz - 0.25f), new Vector3(sx, top + 0.06f, gz + 0.25f) }, 0.028f, 7); continue; }
                        p.Box(piece, new Vector3(sx, top + 0.06f, gz - 0.25f + j * 0.1f), new Vector3(0.06f, 0.055f, 0.07f), Quaternion.Euler(j * 13, 0, k * 7), 0.008f);
                    }
                }
                // davlumbaz: kesik piramit + baca
                float y0 = 0.3f, y1 = 0.78f, bw = gw + 0.3f, bd = gd + 0.25f, tw = gw - 0.5f, td = 0.45f, zb = -L;
                Vector3 A(float x, float y, float z) => new Vector3(gx + x, y, zb + z);
                p.Poly(copper, Vector3.forward, A(-bw / 2, y0, bd), A(bw / 2, y0, bd), A(tw / 2, y1, td), A(-tw / 2, y1, td));
                p.Poly(copper, Vector3.left, A(-bw / 2, y0, 0), A(-bw / 2, y0, bd), A(-tw / 2, y1, td), A(-tw / 2, y1, 0));
                p.Poly(copper, Vector3.right, A(bw / 2, y0, 0), A(bw / 2, y0, bd), A(tw / 2, y1, td), A(tw / 2, y1, 0));
                p.Box(copper, new Vector3(gx, y0 - 0.04f, zb + bd / 2), new Vector3(bw + 0.04f, 0.08f, bd + 0.02f), null, 0.01f);
                p.Box(brass, new Vector3(gx, y0 + 0.01f, zb + bd + 0.012f), new Vector3(bw, 0.02f, 0.01f), null, 0.004f);
                p.Box(copper, new Vector3(gx, (y1 + hh) / 2, zb + td / 2), new Vector3(tw * 0.5f, hh - y1 + 0.02f, td), null, 0.01f);
            }

            // ---- döner tezgâhı ve yemek listesi (arka duvar, orta)
            {
                float dx = 0.85f, dw = 2.5f, dd = 0.6f, dz = -L + dd / 2 + 0.02f, top = F + 0.9f;
                p.Box(steel, new Vector3(dx, F + 0.45f, dz), new Vector3(dw, 0.9f, dd), null, 0.01f);
                p.Box(wood, new Vector3(dx, F + 0.42f, dz + dd / 2 + 0.005f), new Vector3(dw - 0.1f, 0.7f, 0.01f), null, 0.004f);
                foreach (float x in new[] { dx - 0.55f, dx + 0.55f })
                {
                    p.Lathe(steel, PropMesh.At(x, top, dz + 0.05f), 12, (0f, 0f), (0.18f, 0f), (0.18f, 0.03f), (0f, 0.035f));
                    p.Lathe(steel, PropMesh.At(x, top, dz + 0.05f), 6, (0.012f, 0f), (0.012f, 0.68f), (0f, 0.7f));
                    var prof = new List<(float, float)> { (0f, 0.06f) };
                    for (int i = 0; i <= 8; i++) prof.Add((Mathf.Lerp(0.1f, 0.16f, i / 8f) + (i % 2 == 0 ? 0.006f : -0.003f), 0.07f + i * 0.055f));
                    prof.Add((0f, 0.55f));
                    p.Lathe(meat, PropMesh.At(x, top, dz + 0.05f), 14, prof.ToArray());
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 0.12f + i * 0.1f, r = Mathf.Lerp(0.105f, 0.158f, (y - 0.07f) / 0.44f) + 0.005f;
                        p.Lathe(crust, PropMesh.At(x, top, dz + 0.05f), 14, (r, y), (r + 0.003f, y + 0.02f), (r, y + 0.04f));
                    }
                    p.Box(dark, new Vector3(x, top + 0.33f, -L + 0.05f), new Vector3(0.42f, 0.62f, 0.05f), null, 0.01f);
                    for (int i = 0; i < 3; i++) p.Box(heat, new Vector3(x, top + 0.13f + i * 0.19f, -L + 0.08f), new Vector3(0.32f, 0.13f, 0.01f), null, 0.004f);
                }
                var menu = M(Color.white, 0.3f, 0f, ShopTex + "T_KebapMenu.png", 0.35f);
                Quad(menu, new Vector3(dx, 0.78f, -L + 0.025f), new Vector3(-0.95f, 0, 0), new Vector3(0, 0.37f, 0), Vector3.forward);
                p.Box(wood, new Vector3(dx, 0.78f, -L + 0.012f), new Vector3(1.98f, 0.8f, 0.02f), null, 0.005f);
            }

            // ---- taş fırın (sağ arka köşe): beyaz taş gövde, bakır kubbe, yanan ağız
            {
                float fx = 3.55f, fz = -L + 0.85f, fw = 2.0f, fd = 1.5f, bh = 0.7f;
                p.Box(stone, new Vector3(fx, F + bh / 2, fz), new Vector3(fw, bh, fd), null, 0.03f);
                p.Lathe(copper, PropMesh.At(fx, F + bh, fz), 16, (0.92f, 0f), (0.88f, 0.22f), (0.74f, 0.45f), (0.5f, 0.64f), (0.22f, 0.74f), (0f, 0.76f));
                p.Lathe(brass, PropMesh.At(fx, F + bh, fz), 16, (0.95f, -0.02f), (0.95f, 0.04f), (0.9f, 0.04f));
                float mz = fz + fd / 2 + 0.005f;
                // kemerli ağız: alt dikdörtgen + üstte yarım daire (ateş), çevresinde tuğla kemer
                float my = F + bh - 0.12f, mr = 0.3f, mzf = mz + 0.012f;
                p.Box(fire, new Vector3(fx, my + 0.1f, mzf), new Vector3(2 * mr, 0.2f, 0.01f), null, 0.002f);
                var arc = new List<Vector3>();
                for (int i = 0; i <= 12; i++) { float a = Mathf.PI * i / 12f; arc.Add(new Vector3(fx + Mathf.Cos(a) * mr, my + 0.2f + Mathf.Sin(a) * mr, mzf)); }
                for (int i = 0; i < 12; i++) p.Poly(fire, Vector3.forward, new Vector3(fx, my + 0.2f, mzf), arc[i], arc[i + 1]);
                var ring = new List<Vector3> { new Vector3(fx + mr + 0.04f, my, mzf + 0.01f) };
                for (int i = 0; i <= 12; i++) { float a = Mathf.PI * i / 12f; ring.Add(new Vector3(fx + Mathf.Cos(a) * (mr + 0.04f), my + 0.2f + Mathf.Sin(a) * (mr + 0.04f), mzf + 0.01f)); }
                ring.Add(new Vector3(fx - mr - 0.04f, my, mzf + 0.01f));
                p.Tube(brick, ring, 0.04f, 6);
                p.Box(stone, new Vector3(fx, F + 0.12f, mz + 0.25f), new Vector3(fw - 0.2f, 0.05f, 0.5f), null, 0.01f);   // önündeki taş tabla
                p.Tube(woodLight, new[] { new Vector3(fx + 0.85f, F + 0.02f, mz + 0.35f), new Vector3(fx + 0.75f, F + 1.35f, mz + 0.05f) }, 0.018f, 6);   // kürek sapı
                p.Box(woodLight, new Vector3(fx + 0.86f, F + 0.12f, mz + 0.38f), new Vector3(0.28f, 0.22f, 0.015f), Quaternion.Euler(-12, 0, 0), 0.004f);
            }

            // ---- içecek dolabı (sol duvar): beyaz gövde, ışıklı cam, ayran ve şalgam
            {
                float x = -hw + 0.3f, z = -1.55f, h = 1.85f;
                p.Box(white, new Vector3(x, F + h / 2, z), new Vector3(0.6f, h, 0.85f), null, 0.02f);
                p.Box(fridgeGlow, new Vector3(x + 0.02f, F + h / 2 + 0.05f, z), new Vector3(0.02f, h - 0.35f, 0.7f), null, 0.001f);   // ışıklı arka pano
                foreach (float dz in new[] { -0.36f, 0.36f }) p.Box(white, new Vector3(x + 0.3f, F + h / 2, z + dz), new Vector3(0.04f, h, 0.06f), null, 0.004f);
                p.Box(white, new Vector3(x + 0.3f, F + h - 0.15f, z), new Vector3(0.04f, 0.3f, 0.78f), null, 0.004f);
                for (int r = 0; r < 4; r++) p.Box(steel, new Vector3(x + 0.2f, F + 0.43f + r * 0.36f, z), new Vector3(0.18f, 0.015f, 0.7f), null, 0.002f);
                for (int r = 0; r < 4; r++)
                    for (int i = 0; i < 6; i++)
                    {
                        float y = F + 0.45f + r * 0.36f, zz = z - 0.28f + i * 0.11f;
                        Material b = r % 3 == 2 ? salgam : (r == 3 ? soda : ayranCol);
                        p.Lathe(b, PropMesh.At(x + 0.24f, y, zz), 8, (0f, 0f), (0.035f, 0f), (0.04f, 0.13f), (0f, 0.13f));
                    }
            }

            // ---- duvar dibinde masalar: kareli örtü, sandalye, ayran ve biber
            var cloth = M(Color.white, 0.15f, 0f, ShopTex + "T_KebapOrtu.png");
            void Table(float x, float z, float side)
            {
                float top = F + 0.75f, s = 0.36f;
                foreach (var (lx, lz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    p.Box(wood, new Vector3(x + lx * (s - 0.05f), F + 0.37f, z + lz * (s - 0.05f)), new Vector3(0.05f, 0.74f, 0.05f), null, 0.006f);
                p.Box(wood, new Vector3(x, top - 0.02f, z), new Vector3(2 * s, 0.04f, 2 * s), null, 0.008f);
                Quad(cloth, new Vector3(x, top + 0.002f, z), new Vector3(s + 0.04f, 0, 0), new Vector3(0, 0, -(s + 0.04f)), Vector3.up);
                foreach (int k in new[] { -1, 1 })
                {
                    float cz = z + k * (s + 0.2f);
                    p.Box(woodLight, new Vector3(x, F + 0.45f, cz), new Vector3(0.4f, 0.04f, 0.38f), null, 0.006f);
                    foreach (var (lx, lz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                        p.Box(woodLight, new Vector3(x + lx * 0.17f, F + 0.22f, cz + lz * 0.16f), new Vector3(0.035f, 0.45f, 0.035f), null, 0.004f);
                    p.Box(woodLight, new Vector3(x, F + 0.72f, cz + k * 0.18f), new Vector3(0.4f, 0.5f, 0.03f), null, 0.006f);
                }
                for (int i = 0; i < 2; i++)
                {
                    float pz = z + (i == 0 ? -0.16f : 0.16f);
                    p.Lathe(white, PropMesh.At(x + side * 0.05f, top + 0.004f, pz), 14, (0f, 0f), (0.08f, 0f), (0.13f, 0.02f), (0f, 0.012f));
                    p.Lathe(ayranCol, PropMesh.At(x - side * 0.2f, top + 0.004f, pz), 8, (0f, 0f), (0.035f, 0f), (0.042f, 0.12f), (0f, 0.12f));
                }
                p.Lathe(redPep, PropMesh.At(x - side * 0.22f, top + 0.004f, z), 8, (0f, 0f), (0.03f, 0f), (0.03f, 0.08f), (0f, 0.08f));
            }
            Table(-hw + 0.55f, -0.45f, 1);
            Table(hw - 0.55f, -0.45f, -1);

            // ---- duvarda kuru biber dizileri ve sağda turşu rafı
            foreach (float z in new[] { -0.95f, -2.15f })
            {
                float x = -hw + 0.06f;
                for (int i = 0; i < 9; i++) p.Tube(redPep, new[] { new Vector3(x, 0.75f - i * 0.075f, z), new Vector3(x + 0.015f, 0.72f - i * 0.075f, z + 0.03f), new Vector3(x + 0.03f, 0.68f - i * 0.075f, z + 0.035f) }, 0.022f, 6, false, 0.006f);
            }
            {
                float x = hw - 0.17f, z = -1.0f, y = 0.18f;
                p.Box(wood, new Vector3(x, y, z), new Vector3(0.32f, 0.04f, 1.0f), null, 0.006f);
                Material[] jar = { M(new Color(0.55f, 0.62f, 0.2f), 0.85f), M(new Color(0.8f, 0.35f, 0.15f), 0.85f), M(new Color(0.65f, 0.15f, 0.2f), 0.85f) };
                for (int i = 0; i < 6; i++)
                    p.Lathe(jar[i % 3], PropMesh.At(x, y + 0.02f, z - 0.4f + i * 0.16f), 10, (0f, 0f), (0.06f, 0f), (0.065f, 0.2f), (0.045f, 0.24f), (0.045f, 0.27f), (0f, 0.27f));
            }

            // ---- sarkan lambalar
            foreach (float x in new[] { -2.5f, 0.85f, 3.1f })
            {
                float z = -1.7f, y = hh - 0.36f;
                p.Tube(dark, new[] { new Vector3(x, hh, z), new Vector3(x, y + 0.12f, z) }, 0.006f, 4);
                p.Lathe(brass, PropMesh.At(x, y, z), 14, (0.2f, 0f), (0.16f, 0.05f), (0.06f, 0.11f), (0.03f, 0.13f));
                p.Sphere(bulb, new Vector3(x, y + 0.02f, z), new Vector3(0.05f, 0.05f, 0.05f), 10);
            }

            var all = new List<Mesh>();
            GameObject props = p.Make("Oda_Kebap", root, all);
            props.transform.position = O;   // PropMesh oda koordinatında; O ekle
            foreach (var m in all) temps.Add(m);

            // ---- ışıklar: genel sıcak ışık + ocak ve fırın
            void Light(Vector3 pos, Color c, float intensity, float range)
            {
                var lg = new GameObject("OdaIsik");
                lg.transform.SetParent(root, false);
                lg.transform.position = O + pos;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = c;
                l.intensity = intensity;
                l.range = range;
                l.shadows = LightShadows.None;
            }
            Color warm = new Color(1f, 0.82f, 0.62f);
            Light(new Vector3(0, 0.1f, -0.5f), warm, 1.5f, 4.5f);
            int nl = Mathf.Max(2, Mathf.RoundToInt(hw / 0.7f));
            for (int i = 0; i < nl; i++) Light(new Vector3(-hw + (i + 0.5f) * 2 * hw / nl, hh - 0.65f, -L * 0.5f), warm, 1.5f, 4.5f);
            Light(new Vector3(-2.5f, F + 1.2f, -L + 0.6f), new Color(1f, 0.5f, 0.2f), 1.6f, 2.4f);
            Light(new Vector3(3.55f, F + 0.9f, -L + 2.0f), new Color(1f, 0.55f, 0.22f), 1.2f, 2.0f);
        }
    }
}
