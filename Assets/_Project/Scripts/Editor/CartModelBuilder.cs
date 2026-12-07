using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static GrandBazaar.EditorTools.PropMesh;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Para arabası modeli: bordo gövdeli, altın işlemeli, tenteli hazine arabası. Çıktı Resources/Model/ParaArabasi (MoneyCart yükler).
    /// Parçalar: Govde, Kapak (demir kasanın kapağı, menteşesi arkada), Yuk (soyulunca kaybolur), Teker0-3, Isik. Ön yüz +Z.
    /// </summary>
    public static class CartModelBuilder
    {
        const float L = 0.8f, Floor = 0.6f;

        static float Top(float z) => 0.88f + 0.09f * Mathf.Pow(z / L, 2);
        static float Bot(float z) => 0.45f + 0.15f * Mathf.Pow(z / L, 2);
        static float W(float z) => 0.44f - 0.07f * Mathf.Pow(z / L, 4);

        static Material lacquer, cream, walnut, gold, iron, sack, glow;

        [MenuItem("GrandBazaar/World/Eşya Modelleri/Para Arabasını Kur")]
        public static void Build()
        {
            lacquer = Mat("M_ArabaBordo", new Color(0.6f, 0.075f, 0.09f), 0f, 0.5f);
            cream = Mat("M_ArabaKrem", new Color(0.95f, 0.86f, 0.68f), 0f, 0.2f);
            walnut = Mat("M_ArabaCeviz", new Color(0.4f, 0.22f, 0.12f), 0f, 0.35f);
            gold = Mat("M_ArabaAltin", new Color(1f, 0.74f, 0.28f), 0.25f, 0.6f, 0.14f);
            iron = Mat("M_ArabaDemir", new Color(0.34f, 0.37f, 0.44f), 0.1f, 0.5f);
            sack = Mat("M_ArabaKese", new Color(0.78f, 0.6f, 0.36f), 0f, 0.12f);
            glow = Existing("M_SandikIsaret");
            var meshes = new List<Mesh>();
            var root = new GameObject("ParaArabasi");

            var b = new PropMesh();
            Hull(b);
            SideOrnament(b);
            Chassis(b);
            PushHandle(b);
            Chest(b);
            Canopy(b);
            Lanterns(b);
            b.Make("Govde", root.transform, meshes);
            Lid(root.transform, meshes);
            Load(root.transform, meshes);
            Wheels(root.transform, meshes);

            var l = new GameObject("Isik").AddComponent<Light>();
            l.transform.SetParent(root.transform, false);
            l.transform.localPosition = new Vector3(0, 1.25f, 1.5f);
            l.type = LightType.Point;
            l.color = new Color(1f, 0.78f, 0.5f);
            l.range = 6f;
            l.intensity = 3.5f;
            l.shadows = LightShadows.None;
            Save("ParaArabasi", root, meshes);
            Debug.Log($"[Model] Para arabası kuruldu (gövde {b.Triangles} üçgen).");
        }

        // tekne biçimli gövde: uçlara doğru yükselir ve daralır
        static void Hull(PropMesh b)
        {
            Vector3[] Section(float z)
            {
                float w = W(z), t = Top(z), o = Bot(z);
                float m1 = Mathf.Lerp(o, t, 0.55f), m0 = Mathf.Lerp(o, t, 0.22f);
                return new[]
                {
                    new Vector3(w, t, z), new Vector3(w * 1.02f, m1, z), new Vector3(w * 0.93f, m0, z), new Vector3(w * 0.7f, o, z),
                    new Vector3(-w * 0.7f, o, z), new Vector3(-w * 0.93f, m0, z), new Vector3(-w * 1.02f, m1, z), new Vector3(-w, t, z)
                };
            }
            const int N = 12;
            var right = new List<Vector3>(); var left = new List<Vector3>();
            for (int i = 0; i <= N; i++)
            {
                float z0 = Mathf.Lerp(-L, L, i / (float)N);
                right.Add(new Vector3(W(z0) + 0.005f, Top(z0), z0));
                left.Add(new Vector3(-W(z0) - 0.005f, Top(z0), z0));
                if (i == N) break;
                float z1 = Mathf.Lerp(-L, L, (i + 1f) / N);
                Vector3[] a = Section(z0), c = Section(z1);
                for (int k = 0; k < 7; k++)
                {
                    Vector3 mid = (a[k] + a[k + 1]) / 2;
                    b.Poly(k == 3 ? walnut : lacquer, new Vector3(mid.x, mid.y - 0.72f, 0), a[k], a[k + 1], c[k + 1], c[k]);
                }
                foreach (float s in new[] { 1f, -1f })   // iç yüz ve üst kenar
                {
                    float w0 = (W(z0) - 0.05f) * s, w1 = (W(z1) - 0.05f) * s;
                    b.Poly(walnut, Vector3.left * s, new Vector3(w0, Floor, z0), new Vector3(w0, Top(z0), z0), new Vector3(w1, Top(z1), z1), new Vector3(w1, Floor, z1));
                    b.Poly(walnut, Vector3.up, new Vector3(w0, Top(z0), z0), new Vector3(W(z0) * s, Top(z0), z0), new Vector3(W(z1) * s, Top(z1), z1), new Vector3(w1, Top(z1), z1));
                }
                b.Poly(walnut, Vector3.up, new Vector3(-W(z0) + 0.05f, Floor, z0), new Vector3(W(z0) - 0.05f, Floor, z0), new Vector3(W(z1) - 0.05f, Floor, z1), new Vector3(-W(z1) + 0.05f, Floor, z1));
            }
            foreach (float s in new[] { 1f, -1f })
            {
                b.Poly(lacquer, Vector3.forward * s, Section(L * s));
                float w = W(L), z = (L - 0.04f) * s, t = Top(L);
                b.Poly(walnut, Vector3.back * s, new Vector3(-w, Floor, z), new Vector3(w, Floor, z), new Vector3(w, t, z), new Vector3(-w, t, z));
                b.Poly(walnut, Vector3.up, new Vector3(-w, t, z), new Vector3(w, t, z), new Vector3(w, t, L * s), new Vector3(-w, t, L * s));
            }
            left.Reverse();
            right.AddRange(left);
            b.Tube(gold, right, 0.022f, 8, true);
        }

        // yan yüzler: altın çerçeveler, ortada gül madalyon; ön yüzde güneş
        static void SideOrnament(PropMesh b)
        {
            foreach (float s in new[] { 1f, -1f })
            {
                Vector3 Side(float z, float f)   // gövde yüzünde nokta (f: alt 0, üst 1)
                {
                    float x = f > 0.55f ? Mathf.Lerp(W(z) * 1.02f, W(z), (f - 0.55f) / 0.45f) : Mathf.Lerp(W(z) * 0.93f, W(z) * 1.02f, (f - 0.22f) / 0.33f);
                    return new Vector3((x + 0.004f) * s, Mathf.Lerp(Bot(z), Top(z), f), z);
                }
                foreach (float dir in new[] { 1f, -1f })
                {
                    var frame = new List<Vector3>();
                    for (int i = 0; i <= 6; i++) frame.Add(Side(Mathf.Lerp(0.2f, 0.7f, i / 6f) * dir, 0.84f));
                    for (int i = 6; i >= 0; i--) frame.Add(Side(Mathf.Lerp(0.2f, 0.7f, i / 6f) * dir, 0.32f));
                    b.Tube(gold, frame, 0.008f, 5, true);
                    Vector3 m = Side(0.45f * dir, 0.58f);
                    b.Box(gold, m, new Vector3(0.016f, 0.1f, 0.1f), Quaternion.Euler(45, 0, 0), 0.006f);
                    b.Box(cream, m + Vector3.right * s * 0.004f, new Vector3(0.018f, 0.055f, 0.055f), Quaternion.Euler(45, 0, 0), 0.005f);
                }
                Quaternion toSide = Quaternion.Euler(0, 0, -90 * s);
                Vector3 c = Side(0, 0.58f);
                b.Lathe(gold, At(c - Vector3.right * s * 0.01f, toSide), 20, (0.145f, 0f), (0.145f, 0.016f), (0.12f, 0.026f), (0.11f, 0.016f));
                b.Lathe(cream, At(c - Vector3.right * s * 0.01f, toSide), 20, (0.112f, 0.018f), (0f, 0.018f));
                for (int k = 0; k < 8; k++)
                {
                    Quaternion q = Quaternion.Euler(k * 45f, 0, 0);
                    b.Box(k % 2 == 0 ? lacquer : gold, c + Vector3.right * s * 0.012f + q * Vector3.up * 0.06f, new Vector3(0.014f, 0.07f, 0.03f), q, 0.006f);
                }
                b.Sphere(gold, c + Vector3.right * s * 0.014f, new Vector3(0.016f, 0.026f, 0.026f), 10);
            }
            b.Lathe(gold, At(new Vector3(0, 0.79f, L - 0.005f), Quaternion.Euler(90, 0, 0)), 16, (0.085f, 0f), (0.085f, 0.014f), (0.05f, 0.026f), (0f, 0.03f));
            foreach (float x in new[] { -0.2f, 0.2f })
                b.Box(gold, new Vector3(x, 0.79f, L + 0.002f), new Vector3(0.07f, 0.07f, 0.014f), Quaternion.Euler(0, 0, 45), 0.005f);
        }

        // dingiller, kıvrık altın yaylar
        static void Chassis(PropMesh b)
        {
            foreach (float z in new[] { 0.48f, -0.48f })
            {
                b.Lathe(iron, At(new Vector3(-0.5f, 0.3f, z), Quaternion.Euler(0, 0, -90)), 10, (0.026f, 0f), (0.026f, 1f));
                b.Box(walnut, new Vector3(0, 0.355f, z), new Vector3(0.62f, 0.07f, 0.1f));
                foreach (float x in new[] { -0.27f, 0.27f })
                {
                    var scroll = new List<Vector3>();
                    float d = Mathf.Sign(z);
                    for (int i = 0; i <= 14; i++)
                    {
                        float a = Mathf.Lerp(-100f, 250f, i / 14f) * Mathf.Deg2Rad, r = Mathf.Lerp(0.11f, 0.03f, i / 14f);
                        scroll.Add(new Vector3(x, 0.47f + Mathf.Sin(a) * r, z + d * (0.07f + Mathf.Cos(a) * r)));
                    }
                    b.Tube(gold, scroll, 0.014f, 6);
                }
            }
            b.Box(walnut, new Vector3(0, 0.4f, 0), new Vector3(0.1f, 0.06f, 1.1f));
        }

        // arkadaki güvenliğin ittiği kol
        static void PushHandle(PropMesh b)
        {
            foreach (float x in new[] { -0.3f, 0.3f })
            {
                var arm = new List<Vector3>();
                for (int i = 0; i <= 8; i++)
                {
                    float t = i / 8f;
                    arm.Add(new Vector3(x, Mathf.Lerp(0.62f, 0.96f, t * t * (3 - 2 * t)), Mathf.Lerp(-0.74f, -1.27f, t)));
                }
                b.Tube(walnut, arm, 0.026f, 8, false, 0.02f);
                b.Sphere(gold, arm[8], Vector3.one * 0.034f, 10);
            }
            b.Lathe(walnut, At(new Vector3(-0.38f, 0.96f, -1.27f), Quaternion.Euler(0, 0, -90)), 10, (0.02f, 0f), (0.024f, 0.38f), (0.02f, 0.76f));
            foreach (float x in new[] { -0.39f, 0.39f }) b.Sphere(gold, new Vector3(x, 0.96f, -1.27f), Vector3.one * 0.03f, 10);
        }

        const float CX = 0.31f, CZ0 = -0.08f, CZ1 = 0.62f, CY1 = 1.08f;

        // demir kasa (içi boş; kapağı ayrı)
        static void Chest(PropMesh b)
        {
            float zm = (CZ0 + CZ1) / 2, zl = CZ1 - CZ0, ym = (Floor + CY1) / 2, yl = CY1 - Floor;
            foreach (float s in new[] { 1f, -1f })
            {
                b.Box(iron, new Vector3(CX * s, ym, zm), new Vector3(0.04f, yl, zl), null, 0.008f);
                b.Box(iron, new Vector3(0, ym, s > 0 ? CZ1 - 0.02f : CZ0 + 0.02f), new Vector3(CX * 2, yl, 0.04f), null, 0.008f);
                foreach (float z in new[] { CZ0 + 0.12f, CZ1 - 0.12f })
                {
                    b.Box(gold, new Vector3((CX + 0.018f) * s, ym, z), new Vector3(0.016f, yl, 0.05f), null, 0.004f);
                    foreach (float y in new[] { 0.98f, 1.03f }) b.Sphere(iron, new Vector3((CX + 0.027f) * s, y, z), Vector3.one * 0.009f, 6);
                }
                foreach (float x in new[] { -0.19f, 0.19f })
                    b.Box(gold, new Vector3(x, ym, s > 0 ? CZ1 + 0.004f : CZ0 - 0.004f), new Vector3(0.05f, yl, 0.016f), null, 0.004f);
            }
            b.Poly(walnut, Vector3.up, new Vector3(-CX, 0.64f, CZ0), new Vector3(CX, 0.64f, CZ0), new Vector3(CX, 0.64f, CZ1), new Vector3(-CX, 0.64f, CZ1));
            float r = CX + 0.02f, ry = CY1 - 0.015f;
            b.Tube(gold, new[] { new Vector3(-r, ry, CZ0), new Vector3(-r, ry, CZ1 + 0.01f), new Vector3(r, ry, CZ1 + 0.01f), new Vector3(r, ry, CZ0) }, 0.013f, 6, true);
        }

        // kapak: fıçı biçimli
        static void Lid(Transform root, List<Mesh> meshes)
        {
            var lid = new PropMesh();
            const int A = 10;
            const float lx = CX + 0.03f, lz = CZ1 - CZ0 + 0.03f;
            Vector3 Arc(float x, int i, float g) { float a = Mathf.PI * i / A; return new Vector3(x, Mathf.Sin(a) * (0.2f + g), lz / 2 - 0.01f - Mathf.Cos(a) * (lz / 2 + g)); }
            void Barrel(Material m, float x0, float x1, float g)
            {
                var e0 = new Vector3[A + 1]; var e1 = new Vector3[A + 1];
                for (int i = 0; i <= A; i++) { e0[i] = Arc(x0, i, g); e1[i] = Arc(x1, i, g); }
                for (int i = 0; i < A; i++)
                    lid.Poly(m, (e0[i] + e0[i + 1]) / 2 - new Vector3(x0, 0, lz / 2), e0[i], e0[i + 1], e1[i + 1], e1[i]);
                lid.Poly(m, Vector3.left, e0);
                lid.Poly(m, Vector3.right, e1);
                lid.Poly(m, Vector3.down, e0[0], e0[A], e1[A], e1[0]);
            }
            Barrel(iron, -lx, lx, 0f);
            foreach (float x in new[] { -0.19f, 0.19f }) Barrel(gold, x - 0.03f, x + 0.03f, 0.01f);
            foreach (float x in new[] { -lx, lx }) Barrel(gold, x - 0.012f, x + 0.012f, 0.012f);
            lid.Box(gold, new Vector3(0, -0.01f, lz + 0.005f), new Vector3(0.13f, 0.17f, 0.03f), null, 0.012f);
            lid.Lathe(iron, At(new Vector3(0, 0.01f, lz + 0.018f), Quaternion.Euler(90, 0, 0)), 10, (0.022f, 0f), (0.022f, 0.006f), (0f, 0.006f));
            lid.Box(iron, new Vector3(0, -0.025f, lz + 0.021f), new Vector3(0.014f, 0.045f, 0.008f), null, 0.002f);
            lid.Make("Kapak", root, meshes).transform.localPosition = new Vector3(0, CY1, CZ0);
        }

        // tente: dört ince altın direk, soğan kubbeli iki renkli kumaş, dilimli saçak
        static void Canopy(PropMesh b)
        {
            const float ey = 1.9f;
            foreach (float x in new[] { -0.4f, 0.4f })
                foreach (float z in new[] { -0.7f, 0.7f })
                    b.Lathe(gold, At(x * 0.96f, Top(z) - 0.03f, z), 10, (0.026f, 0f), (0.026f, 0.05f), (0.014f, 0.08f), (0.013f, 0.5f), (0.022f, 0.52f), (0.022f, 0.55f), (0.013f, 0.57f), (0.013f, ey - Top(z) + 0.05f));
            const int M = 32;
            Vector2[] outline = Rounded(0.5f, 0.82f, 0.16f, M);
            (float s, float y)[] prof = { (1f, 0f), (0.86f, 0.045f), (0.66f, 0.085f), (0.45f, 0.14f), (0.27f, 0.215f), (0.13f, 0.3f), (0.04f, 0.37f) };
            Vector3 Roof(int i, int k) => new Vector3(outline[i % M].x * prof[k].s, ey + prof[k].y, outline[i % M].y * prof[k].s);
            var edge = new List<Vector3>();
            for (int i = 0; i < M; i++)
            {
                var cloth = i / 2 % 2 == 0 ? lacquer : cream;
                for (int k = 0; k + 1 < prof.Length; k++)
                {
                    Vector3 p0 = Roof(i, k), p1 = Roof(i + 1, k), p2 = Roof(i + 1, k + 1), p3 = Roof(i, k + 1), d = Vector3.down * 0.012f;
                    b.Poly(cloth, Vector3.up, p0, p1, p2, p3);
                    b.Poly(lacquer, Vector3.down, p0 + d, p1 + d, p2 + d, p3 + d);
                }
                Vector3 a = Roof(i, 0), c = Roof(i + 1, 0), h = Vector3.down * 0.07f, tip = (a + c) / 2 + Vector3.down * 0.125f;
                Vector3 o = new Vector3(a.x + c.x, 0, a.z + c.z).normalized;
                foreach (float s in new[] { 1f, -1f })
                {
                    Vector3 off = o * 0.003f * s;
                    b.Poly(cloth, o * s, a + off, c + off, c + h + off, tip + off, a + h + off);
                }
                b.Sphere(gold, tip, Vector3.one * 0.011f, 6);
                edge.Add(a);
            }
            b.Tube(gold, edge, 0.014f, 6, true);
            b.Lathe(gold, At(0, ey + 0.36f, 0), 12, (0.045f, 0f), (0.03f, 0.02f), (0.012f, 0.035f), (0.034f, 0.065f), (0.034f, 0.085f), (0.01f, 0.11f), (0.016f, 0.13f), (0f, 0.19f));
        }

        static void Lanterns(PropMesh b)
        {
            foreach (float x in new[] { -0.385f, 0.385f })
            {
                Vector3 f = new Vector3(x, 1.4f, 0.84f);
                b.Tube(gold, new[] { new Vector3(x, 1.62f, 0.7f), new Vector3(x, 1.67f, 0.76f), new Vector3(x, 1.67f, 0.82f), new Vector3(x, 1.6f, 0.84f) }, 0.008f, 5);
                b.Lathe(gold, At(f.x, f.y, f.z), 6, (0f, -0.025f), (0.03f, -0.01f), (0.055f, 0f), (0.055f, 0.014f), (0.045f, 0.014f));
                b.Lathe(glow, At(f.x, f.y, f.z), 6, (0.04f, 0.014f), (0.046f, 0.07f), (0.04f, 0.13f));
                for (int k = 0; k < 6; k++)
                {
                    float a = Mathf.PI * k / 3;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    b.Tube(gold, new[] { f + d * 0.043f + Vector3.up * 0.012f, f + d * 0.049f + Vector3.up * 0.07f, f + d * 0.043f + Vector3.up * 0.13f }, 0.005f, 4);
                }
                b.Lathe(gold, At(f.x, f.y, f.z), 6, (0.04f, 0.128f), (0.056f, 0.128f), (0.056f, 0.14f), (0.03f, 0.17f), (0.008f, 0.2f), (0f, 0.21f));
            }
        }

        // keseler, külçeler, dökülen altınlar
        static void Load(Transform root, List<Mesh> meshes)
        {
            var load = new PropMesh();
            void Sack(Vector3 p, float k, float tilt, float yaw)
            {
                var x = Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, tilt), new Vector3(k, k, k * 0.92f));
                load.Lathe(sack, x, 14, (0f, 0f), (0.11f, 0.005f), (0.155f, 0.05f), (0.165f, 0.11f), (0.14f, 0.18f), (0.085f, 0.235f), (0.045f, 0.262f), (0.04f, 0.275f), (0.062f, 0.295f), (0.066f, 0.315f), (0.045f, 0.33f), (0f, 0.325f));
                load.Lathe(gold, x, 12, (0.046f, 0.255f), (0.054f, 0.262f), (0.054f, 0.276f), (0.044f, 0.283f));
                load.Lathe(gold, x * At(new Vector3(0, 0.12f, 0.155f), Quaternion.Euler(80, 0, 0)), 12, (0.05f, 0f), (0.05f, 0.012f), (0.038f, 0.012f), (0.034f, 0.006f), (0f, 0.006f));
            }
            Sack(new Vector3(-0.22f, Floor + 0.06f, -0.27f), 1.1f, 8f, 200f);
            Sack(new Vector3(0.21f, Floor + 0.05f, -0.26f), 1f, -9f, 160f);
            Sack(new Vector3(-0.17f, Floor + 0.04f, -0.58f), 1.1f, 7f, 180f);
            for (int i = 0; i < 5; i++)
            {
                bool low = i < 3;
                float x = 0.2f + (low ? i - 1 : i - 3.5f) * 0.088f;
                load.Box(gold, new Vector3(x, Floor + (low ? 0.19f : 0.241f), -0.56f), new Vector3(0.08f, 0.05f, 0.19f), Quaternion.Euler(0, i * 37 % 7 - 3, 0), 0.012f);
            }
            var rnd = new System.Random(5);
            float F(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            // altın yığını: tümseğin üstüne serpilmiş paralar (kenardan görünür)
            Vector3 heap = new Vector3(0, Floor - 0.02f, -0.43f), hr = new Vector3(0.34f, 0.27f, 0.29f);
            load.Sphere(gold, heap, hr * 0.95f, 14);
            for (int i = 0; i < 90; i++)
            {
                float a = F(0, Mathf.PI * 2), q = Mathf.Sqrt(F(0, 1)) * 0.97f, h = Mathf.Sqrt(1 - q * q);
                Vector3 d = new Vector3(Mathf.Cos(a) * q, h, Mathf.Sin(a) * q);
                Vector3 nor = new Vector3(d.x / hr.x, d.y / hr.y, d.z / hr.z).normalized;
                load.Lathe(gold, At(heap + Vector3.Scale(d, hr), Quaternion.FromToRotation(Vector3.up, nor) * Quaternion.Euler(F(-22, 22), 0, F(-22, 22))),
                    10, (0.034f, -0.004f), (0.034f, 0.005f), (0.026f, 0.005f), (0.024f, 0.003f), (0f, 0.003f));
            }
            load.Make("Yuk", root, meshes);
        }

        static void Wheels(Transform root, List<Mesh> meshes)
        {
            for (int i = 0; i < 4; i++)
            {
                var w = new PropMesh();
                var x = Matrix4x4.Rotate(Quaternion.Euler(0, 0, -90));
                w.Lathe(walnut, x, 28, (0.236f, -0.02f), (0.29f, -0.026f), (0.29f, 0.026f), (0.236f, 0.02f), (0.236f, -0.02f));
                w.Lathe(iron, x, 28, (0.288f, -0.028f), (0.3f, -0.022f), (0.3f, 0.022f), (0.288f, 0.028f));
                foreach (float s in new[] { 1f, -1f })
                {
                    var ring = new List<Vector3>();
                    for (int k = 0; k < 28; k++) { float a = Mathf.PI * 2 * k / 28; ring.Add(new Vector3(0.023f * s, Mathf.Cos(a) * 0.262f, Mathf.Sin(a) * 0.262f)); }
                    w.Tube(gold, ring, 0.007f, 4, true);
                }
                w.Lathe(gold, x, 14, (0f, -0.062f), (0.026f, -0.056f), (0.034f, -0.04f), (0.056f, -0.034f), (0.06f, 0f), (0.056f, 0.034f), (0.034f, 0.04f), (0.026f, 0.056f), (0f, 0.062f));
                for (int k = 0; k < 10; k++)
                {
                    var q = Matrix4x4.Rotate(Quaternion.Euler(k * 36f, 0, 0));
                    w.Lathe(lacquer, q, 8, (0.013f, 0.05f), (0.017f, 0.1f), (0.011f, 0.16f), (0.014f, 0.24f));
                    w.Lathe(gold, q, 8, (0.016f, 0.15f), (0.02f, 0.158f), (0.02f, 0.168f), (0.016f, 0.176f));
                }
                w.Make("Teker" + i, root, meshes).transform.localPosition = new Vector3(i % 2 == 0 ? -0.5f : 0.5f, 0.3f, i < 2 ? 0.48f : -0.48f);
            }
        }

        /// <summary>Yuvarlatılmış dikdörtgen çevresinde eşit aralıklı noktalar.</summary>
        static Vector2[] Rounded(float hx, float hz, float r, int count)
        {
            var dense = new List<Vector2>();
            for (int c = 0; c < 4; c++)
            {
                Vector2 m = new Vector2((c == 0 || c == 3 ? 1 : -1) * (hx - r), (c < 2 ? 1 : -1) * (hz - r));
                for (int i = 0; i <= 12; i++) { float a = (c + i / 12f) * Mathf.PI / 2; dense.Add(m + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            }
            dense.Add(dense[0]);
            float total = 0;
            for (int i = 1; i < dense.Count; i++) total += Vector2.Distance(dense[i - 1], dense[i]);
            var res = new Vector2[count];
            int seg = 1; float run = 0;
            for (int k = 0; k < count; k++)
            {
                float want = total * k / count;
                while (seg < dense.Count - 1 && run + Vector2.Distance(dense[seg - 1], dense[seg]) < want) { run += Vector2.Distance(dense[seg - 1], dense[seg]); seg++; }
                float d = Vector2.Distance(dense[seg - 1], dense[seg]);
                res[k] = Vector2.Lerp(dense[seg - 1], dense[seg], d > 0 ? (want - run) / d : 0);
            }
            return res;
        }
    }
}
