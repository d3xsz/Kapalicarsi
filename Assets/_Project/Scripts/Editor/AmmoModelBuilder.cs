using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static GrandBazaar.EditorTools.PropMesh;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Mermi noktası modeli: sedef kakmalı altıgen sehpa, kadife minderde pirinç fişekler, üstünde dönen altın mermi.
    /// Çıktı Resources/Model/MermiSehpasi (AmmoCrates yükler). Parçalar: Govde, Isaret/Mermi, Hale (kameraya dönen yumuşak ışıltı), Isik.
    /// </summary>
    public static class AmmoModelBuilder
    {
        const float H = 0.36f, RTop = 0.25f, RBot = 0.29f;

        [MenuItem("GrandBazaar/World/Eşya Modelleri/Mermi Sehpasını Kur")]
        public static void Build()
        {
            var walnut = Mat("M_ArabaCeviz", new Color(0.4f, 0.22f, 0.12f), 0f, 0.35f);
            var gold = Mat("M_ArabaAltin", new Color(1f, 0.74f, 0.28f), 0.25f, 0.6f, 0.14f);
            var pearl = Mat("M_Sedef", new Color(0.9f, 0.87f, 0.8f), 0f, 0.6f);
            var velvet = Mat("M_Kadife", new Color(0.58f, 0.05f, 0.08f), 0f, 0.12f);
            var copper = Mat("M_MermiBakir", new Color(0.9f, 0.52f, 0.32f), 0.2f, 0.6f);
            var glow = Mat("M_MermiIsaret", new Color(1f, 0.66f, 0.2f), 0f, 0.5f, 0.9f);
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // yoksa URP yüklerken ışımayı kapatıyor
            glow.EnableKeyword("_EMISSION");
            var meshes = new List<Mesh>();
            var root = new GameObject("MermiSehpasi");
            var p = new PropMesh();

            for (int i = 0; i < 6; i++) Face(p, walnut, gold, pearl, i);

            // tabla
            p.Lathe(walnut, At(0, H, 0), 6, (0.2f, 0f), (0.3f, 0f), (0.315f, 0.012f), (0.315f, 0.03f), (0.3f, 0.042f), (0.2f, 0.042f));
            p.Lathe(gold, At(0, H, 0), 6, (0.314f, 0.014f), (0.321f, 0.017f), (0.321f, 0.025f), (0.314f, 0.028f));
            p.Lathe(pearl, At(0, H + 0.001f, 0), 6, (0.295f, 0.042f), (0.275f, 0.0425f));

            // kadife minder, altın kordon
            p.Lathe(velvet, At(0, H + 0.04f, 0), 24, (0.2f, 0f), (0.235f, 0.012f), (0.24f, 0.03f), (0.215f, 0.052f), (0.12f, 0.062f), (0f, 0.06f));
            var cord = new List<Vector3>();
            for (int k = 0; k < 24; k++) { float a = Mathf.PI * 2 * k / 24; cord.Add(new Vector3(Mathf.Cos(a) * 0.243f, H + 0.062f, Mathf.Sin(a) * 0.243f)); }
            p.Tube(gold, cord, 0.008f, 5, true);

            // fişekler: altıpatlar topu gibi altı tane çevrede, biri ortada
            for (int k = 0; k < 7; k++)
            {
                float a = Mathf.PI * k / 3, r = k == 6 ? 0f : 0.13f, tilt = k == 6 ? 0f : 5f;
                Bullet(p, gold, copper, At(new Vector3(Mathf.Cos(a) * r, H + 0.095f, Mathf.Sin(a) * r), Quaternion.Euler(Mathf.Sin(a) * tilt, 0, -Mathf.Cos(a) * tilt)));
            }
            p.Make("Govde", root.transform, meshes);

            // uzaktan seçilen işaret
            var mark = new PropMesh();
            Bullet(mark, glow, glow, Matrix4x4.TRS(new Vector3(0, -0.2f, 0), Quaternion.identity, Vector3.one * 1.7f));
            var pivot = new GameObject("Isaret").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0, 1.15f, 0);
            mark.Make("Mermi", pivot, meshes).transform.localRotation = Quaternion.Euler(0, 0, 24f);

            // ışıltı: kameraya dönen yumuşak hale ve sehpayı aydınlatan sıcak ışık (parlaklığını AmmoCrates ayarlar)
            var halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(halo.GetComponent<Collider>());
            halo.name = "Hale";
            halo.transform.SetParent(root.transform, false);
            halo.transform.localPosition = new Vector3(0, 1.15f, 0);
            halo.transform.localScale = Vector3.one * 1.05f;
            var hr = halo.GetComponent<MeshRenderer>();
            hr.sharedMaterial = HaloMat();
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hr.receiveShadows = false;
            var lamp = new GameObject("Isik").AddComponent<Light>();
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = new Vector3(0, 0.95f, 0);
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.76f, 0.4f);
            lamp.range = 2.8f;
            lamp.intensity = 1.8f;
            lamp.shadows = LightShadows.None;

            // oyuncu ve NPC içinden geçmesin (ikisi de aynı şekilde çevresinden dolanır)
            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.3f, 0); col.radius = 0.28f; col.height = 0.62f;
            var ob = root.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            ob.shape = UnityEngine.AI.NavMeshObstacleShape.Capsule;
            ob.center = new Vector3(0, 0.5f, 0); ob.radius = 0.5f; ob.height = 1f;
            ob.carving = true;

            Save("MermiSehpasi", root, meshes);
            Debug.Log($"[Model] Mermi sehpası kuruldu ({p.Triangles} üçgen).");
        }

        static Material HaloMat()
        {
            const string tex = "Assets/_Project/Art/Textures/MermiHale.png", path = "Assets/_Project/Resources/Malzeme/M_MermiHale.mat";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(tex) == null)
            {
                const int N = 128;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float d = new Vector2(x + 0.5f - N / 2f, y + 0.5f - N / 2f).magnitude / (N / 2f);
                        t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f)));
                    }
                System.IO.Directory.CreateDirectory("Assets/_Project/Art/Textures");
                System.IO.File.WriteAllBytes(tex, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                var imp = (TextureImporter)AssetImporter.GetAtPath(tex);
                imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
            m.SetColor("_BaseColor", new Color(1f, 0.72f, 0.3f, 0.5f));
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 1); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", 1);   // SrcAlpha, One
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        // sehpanın bir yüzü: sivri kemerli boşluk, altın kenar, sedef baklavalar
        static void Face(PropMesh p, Material walnut, Material gold, Material pearl, int i)
        {
            float a0 = Mathf.PI * i / 3, a1 = Mathf.PI * (i + 1) / 3, am = (a0 + a1) / 2;
            Vector3 D(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 o = D(am), across = (D(a1) - D(a0)).normalized;
            // yüzde nokta: u -1..1 (genişlik), h 0..1 (yükseklik)
            Vector3 S(float u, float h, float off)
            {
                float r = Mathf.Lerp(RBot, RTop, h);
                return Vector3.Lerp(D(a0) * r, D(a1) * r, (u + 1) / 2) + Vector3.up * (h * H) + o * off;
            }
            Vector3 up = (S(0, 1, 0) - S(0, 0, 0)).normalized;
            const int K = 10;
            const float open = 0.6f, spring = 0.24f;
            var arch = new Vector2[K + 1];
            for (int k = 0; k <= K; k++)
            {
                float u = Mathf.Lerp(-open, open, k / (float)K), f = Mathf.Abs(u) / open;
                arch[k] = new Vector2(u, spring + 0.4f * (1f - f) * (1f + 0.9f * f));   // sivri kemer
            }
            var line = new List<Vector3> { S(-open, 0.01f, 0.002f) };
            for (int k = 0; k < K; k++)
            {
                float u0 = Mathf.Lerp(-1, 1, k / (float)K), u1 = Mathf.Lerp(-1, 1, (k + 1f) / K);
                p.Poly(walnut, o, S(arch[k].x, arch[k].y, 0), S(arch[k + 1].x, arch[k + 1].y, 0), S(u1, 1, 0), S(u0, 1, 0));
                p.Poly(walnut, Vector3.down, S(arch[k].x, arch[k].y, 0), S(arch[k + 1].x, arch[k + 1].y, 0), S(arch[k + 1].x, arch[k + 1].y, -0.03f), S(arch[k].x, arch[k].y, -0.03f));
            }
            foreach (Vector2 q in arch) line.Add(S(q.x, q.y, 0.002f));
            line.Add(S(open, 0.01f, 0.002f));
            p.Tube(gold, line, 0.005f, 4);
            foreach (float s in new[] { 1f, -1f })
            {
                p.Poly(walnut, o, S(s, 0, 0), S(open * s, 0, 0), S(open * s, spring, 0), S(s, 1, 0));
                p.Poly(walnut, -s * across, S(open * s, 0, 0), S(open * s, spring, 0), S(open * s, spring, -0.03f), S(open * s, 0, -0.03f));
                for (int k = 0; k < 3; k++) Inlay(p, pearl, o, S(0.8f * s, 0.13f + 0.2f * k, 0.003f), across * 0.015f, up * 0.026f);
            }
            for (int k = -2; k <= 2; k++) Inlay(p, pearl, o, S(k * 0.34f, 0.83f, 0.003f), across * 0.024f, up * 0.024f);
            p.Tube(gold, new[] { D(a0) * RBot + Vector3.up * 0.004f, D(a0) * RTop + Vector3.up * H }, 0.009f, 5);
            p.Poly(walnut, o, S(-1, 0, -0.1f), S(1, 0, -0.1f), S(1, 1, -0.06f), S(-1, 1, -0.06f));   // boşluğun arkası
        }

        static void Inlay(PropMesh p, Material m, Vector3 o, Vector3 c, Vector3 right, Vector3 up) => p.Poly(m, o, c + right, c + up, c - right, c - up);

        static void Bullet(PropMesh p, Material brass, Material tip, Matrix4x4 x)
        {
            p.Lathe(brass, x, 14, (0f, 0f), (0.036f, 0f), (0.038f, 0.004f), (0.038f, 0.012f), (0.031f, 0.016f), (0.031f, 0.022f), (0.035f, 0.028f), (0.034f, 0.135f), (0.031f, 0.14f));
            p.Lathe(tip, x, 14, (0.0305f, 0.138f), (0.0305f, 0.165f), (0.027f, 0.19f), (0.019f, 0.212f), (0.008f, 0.226f), (0f, 0.229f));
        }
    }
}
