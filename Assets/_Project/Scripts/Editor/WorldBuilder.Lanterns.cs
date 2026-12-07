using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Kemerlerden zincirle sarkan pirinç Osmanlı fenerleri (sekizgen gövde, ışıklı cam, kubbe başlık, alt topuz).
    /// Her lamba noktasında bir fener + içinde sıcak nokta ışık. Meshler bir kez üretilir, tüm fenerler paylaşır.
    /// Menü: GrandBazaar/World/Fenerleri ve Işığı Yenile (dünyayı baştan kurmadan, mevcut lamba noktalarında).
    /// </summary>
    public static partial class WorldBuilder
    {
        const string LanternMeshPath = "Assets/_Project/Art/Generated/Fener_Meshes.asset";
        const float LanternScale = 1.45f;
        const float LanternDrop = 1.5f;   // kemer altından fenerin tepesine zincir boyu

        static readonly Color LampWarm = new Color(1f, 0.66f, 0.34f);
        static readonly Color LampAmberRed = new Color(1f, 0.5f, 0.28f);

        static Mesh lanternBrass, lanternGlass, lanternChain;
        static int streetArchCount;

        /// <summary>
        /// Sokak kemerlerinin yarısında (vault_build.py her ikinci kemere lamba koyar) fener yoktu; sokaklar karanlık kalıyordu.
        /// Lambasız sokak kemerlerinin ortasına da fener asar (her ~6 m'de bir fener).
        /// </summary>
        static int AddStreetLanterns(Arch[] arches, int count, Transform parent, int k)
        {
            int n = 0;
            for (int i = 0; i < count; i += 2)
            {
                var p = arches[i].p;
                int m = (p.Length / 3) / 2;
                var go = new GameObject($"LambaEk_{n++:000}");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(p[3 * m], p[3 * m + 1] - ArchDepth, p[3 * m + 2]);
                AddLantern(go.transform, k++);
            }
            return k;
        }
        static Material brassMat, glassAmber, glassRed;

        [MenuItem("GrandBazaar/World/Fenerleri ve Işığı Yenile")]
        public static void RefreshLanterns()
        {
            Materials();   // malzeme değerlerini (zemin vb.) güncel tut
            var lamps = GameObject.Find("Lambalar");
            if (lamps == null) { Debug.LogError("[World] 'Lambalar' yok; önce Kapalıçarşı Görünümünü Kur."); return; }
            PrepareLanterns(true);
            for (int i = lamps.transform.childCount - 1; i >= 0; i--)
                if (lamps.transform.GetChild(i).name.StartsWith("LambaEk_")) Object.DestroyImmediate(lamps.transform.GetChild(i).gameObject);
            int k = 0;
            foreach (Transform lamp in lamps.transform)
            {
                for (int i = lamp.childCount - 1; i >= 0; i--) Object.DestroyImmediate(lamp.GetChild(i).gameObject);
                AddLantern(lamp, k++);
            }
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
            var data = JsonUtility.FromJson<VaultData>(json.text);   // dosyadaki kemerler sadece sokak kemerleri
            k = AddStreetLanterns(data.arches, data.arches.Length, lamps.transform, k);
            ApplyLighting();
            EditorSceneManager.MarkSceneDirty(lamps.scene);
            Debug.Log($"[World] {k} fener kuruldu.");
        }

        /// <summary>Fener meshlerini ve malzemelerini hazırlar (rebuild: meshleri yeniden üretip kaydeder).</summary>
        static void PrepareLanterns(bool rebuild)
        {
            if (!rebuild && lanternBrass == null)
            {
                // kayıtlı meshleri kullan (yeniden üretmek sahnedeki fenerlerin mesh bağlantısını koparır)
                foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(LanternMeshPath))
                    if (o is Mesh m)
                    {
                        if (m.name == "FenerPirinc") lanternBrass = m;
                        else if (m.name == "FenerCam") lanternGlass = m;
                        else if (m.name == "FenerZincir") lanternChain = m;
                    }
            }
            if (rebuild || lanternBrass == null || lanternGlass == null || lanternChain == null)
            {
                BuildLanternMeshes(out lanternBrass, out lanternGlass, out lanternChain);
                SaveMeshes(new List<Mesh> { lanternBrass, lanternGlass, lanternChain }, LanternMeshPath);
            }
            brassMat = Lit("M_Pirinc", null, new Color(0.6f, 0.43f, 0.2f), 0.55f);
            brassMat.SetFloat("_Metallic", 0.6f);
            Emissive(brassMat, null, new Color(0.05f, 0.03f, 0.012f));   // karanlıkta tamamen kararmasın
            // cam: beyaza patlamasın, amber kalsın (ton eşleme sonrası turuncu-altın)
            glassAmber = Lit("M_FenerCam", null, new Color(1f, 0.62f, 0.25f), 0.8f);
            Emissive(glassAmber, null, new Color(1.5f, 0.72f, 0.22f));
            glassRed = Lit("M_FenerCamKirmizi", null, new Color(0.9f, 0.3f, 0.15f), 0.8f);
            Emissive(glassRed, null, new Color(1.45f, 0.38f, 0.14f));
        }

        static void AddLantern(Transform lamp, int k)
        {
            bool red = k % 4 == 3;
            var chain = Spawn("Zincir", lamp, lanternChain, brassMat, ShadowCastingMode.Off);
            chain.transform.localScale = new Vector3(1f, LanternDrop, 1f);

            var body = new GameObject("Fener").transform;
            body.SetParent(lamp, false);
            body.localPosition = new Vector3(0, -LanternDrop - 0.62f * LanternScale, 0);
            body.localRotation = Quaternion.Euler(0, (k * 23) % 45, 0);
            body.localScale = Vector3.one * LanternScale;
            Spawn("Pirinc", body, lanternBrass, brassMat, ShadowCastingMode.Off);
            Spawn("Cam", body, lanternGlass, red ? glassRed : glassAmber, ShadowCastingMode.Off);

            var lgo = new GameObject("Isik");
            lgo.transform.SetParent(body, false);
            lgo.transform.localPosition = new Vector3(0, 0.07f, 0);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = red ? LampAmberRed : LampWarm;
            l.intensity = 5f;
            l.range = 10f;
            l.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ Fener meshleri

        const int LanternSides = 8;

        static void BuildLanternMeshes(out Mesh brass, out Mesh glass, out Mesh chain)
        {
            // pirinç: tepe topuzu, kubbe başlık, üst/alt bilezik, köşe çubukları, alt huni + topuz (yerel y: tepe 0,62 .. dip -0,46)
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector2[] cap =
            {
                new Vector2(0f, 0.62f), new Vector2(0.035f, 0.6f), new Vector2(0.03f, 0.55f), new Vector2(0.055f, 0.52f),
                new Vector2(0.13f, 0.49f), new Vector2(0.2f, 0.42f), new Vector2(0.245f, 0.35f), new Vector2(0.27f, 0.32f),
                new Vector2(0.27f, 0.285f), new Vector2(0.21f, 0.285f),
            };
            Vector2[] bottom =
            {
                new Vector2(0.21f, -0.15f), new Vector2(0.27f, -0.15f), new Vector2(0.27f, -0.185f), new Vector2(0.2f, -0.21f),
                new Vector2(0.11f, -0.31f), new Vector2(0.04f, -0.38f), new Vector2(0.055f, -0.41f), new Vector2(0f, -0.46f),
            };
            Lathe(v, uv, t, cap);
            Lathe(v, uv, t, bottom);
            for (int i = 0; i < LanternSides; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / LanternSides;
                var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.215f;
                Box(v, uv, t, c + new Vector3(0, 0.068f, 0), new Vector3(0.032f, 0.44f, 0.032f), a);
            }
            brass = MakeMesh("FenerPirinc", v, uv, t);

            // cam: sekizgen gövde (köşeler çubuklarla örtülür)
            v = new List<Vector3>(); uv = new List<Vector2>(); t = new List<int>();
            Lathe(v, uv, t, new[] { new Vector2(0.205f, 0.29f), new Vector2(0.205f, -0.155f) });
            // üst ve alt kapaklar (cam içi görünmesin)
            Lathe(v, uv, t, new[] { new Vector2(0f, 0.29f), new Vector2(0.205f, 0.29f) });
            Lathe(v, uv, t, new[] { new Vector2(0.205f, -0.155f), new Vector2(0f, -0.155f) });
            glass = MakeMesh("FenerCam", v, uv, t);

            // zincir: ince sekizgen çubuk, y 0 .. -1 (ölçekle uzar)
            v = new List<Vector3>(); uv = new List<Vector2>(); t = new List<int>();
            Lathe(v, uv, t, new[] { new Vector2(0.012f, 0f), new Vector2(0.012f, -1f) }, 6);
            chain = MakeMesh("FenerZincir", v, uv, t);
        }

        /// <summary>Profili y ekseni etrafında döndürür; her yüz ayrı köşeli (düz gölgeleme, sekizgen görünüm).</summary>
        static void Lathe(List<Vector3> v, List<Vector2> uv, List<int> t, Vector2[] profile, int sides = LanternSides)
        {
            for (int p = 0; p < profile.Length - 1; p++)
            {
                Vector2 a = profile[p], b = profile[p + 1];
                for (int s = 0; s < sides; s++)
                {
                    float a0 = s * Mathf.PI * 2f / sides, a1 = (s + 1) * Mathf.PI * 2f / sides;
                    var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                    var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                    var p00 = d0 * a.x + Vector3.up * a.y;
                    var p01 = d1 * a.x + Vector3.up * a.y;
                    var p11 = d1 * b.x + Vector3.up * b.y;
                    var p10 = d0 * b.x + Vector3.up * b.y;
                    // dışa bakan yön: profiller dış yüzeyi tepeden dibe doğru tarar, dış normal (-dy, dr)
                    var mid = (p00 + p01 + p11 + p10) * 0.25f;
                    var radial = new Vector3(mid.x, 0, mid.z).normalized;
                    Vector2 e = b - a;   // profil yönü (r, y)
                    Vector2 n2 = new Vector2(-e.y, e.x);
                    var desired = radial * n2.x + Vector3.up * n2.y;
                    AddQuad(v, uv, t, p00, p01, p11, p10, desired);
                }
            }
        }

        static void Box(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 c, Vector3 size, float angle)
        {
            var rot = Quaternion.Euler(0, -angle * Mathf.Rad2Deg, 0);
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => c + rot * new Vector3(x * h.x, y * h.y, z * h.z);
            var dirs = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                var side = Vector3.Cross(Vector3.up, d);
                Vector3 Q(float s, float y) => P(d.x + side.x * s, y, d.z + side.z * s);
                AddQuad(v, uv, t, Q(-1, -1), Q(1, -1), Q(1, 1), Q(-1, 1), rot * d);
            }
        }

        static void AddQuad(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
            // Eksen üzerindeki uçlarda (r = 0) yüzün bir üçgeni sıfır alanlı olur; o üçgen eklenmez.
            // (Sıfır alanlı üçgenin köşesi sıfır normal alır -> ışıkta NaN -> bloom'da beyaz leke; ip hatasındaki gibi.)
            Tri(t, v, i, i + 1, i + 2, outward);
            Tri(t, v, i, i + 2, i + 3, outward);
        }

        static void Tri(List<int> t, List<Vector3> v, int a, int b, int c, Vector3 outward)
        {
            var n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (n.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(n, outward) >= 0) t.AddRange(new[] { a, b, c });
            else t.AddRange(new[] { a, c, b });
        }
    }
}
