using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static GrandBazaar.EditorTools.PropMesh;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Köşe satıcısının masası: sedef kakmalı ceviz dolap, kadife örtü, askılı fener ve sattığı eşyalar
    /// (verici, yelek, kılık için fes, mermi, tuzaklı kese). Çıktı Resources/Model/SaticiMasasi (SellerSpot yükler).
    /// Köken masanın taban ortası, +Z sokak.
    /// </summary>
    public static class SellerModelBuilder
    {
        const float X = 0.36f, Z = 0.215f, Top = 0.74f;
        static Material walnut, gold, pearl, velvet, navy, iron, sack, glow, copper, cream;

        [MenuItem("GrandBazaar/World/Eşya Modelleri/Satıcı Masasını Kur")]
        public static void Build()
        {
            walnut = Mat("M_ArabaCeviz", new Color(0.4f, 0.22f, 0.12f), 0f, 0.35f);
            gold = Mat("M_ArabaAltin", new Color(1f, 0.74f, 0.28f), 0.25f, 0.6f, 0.14f);
            pearl = Mat("M_Sedef", new Color(0.9f, 0.87f, 0.8f), 0f, 0.6f);
            velvet = Mat("M_Kadife", new Color(0.58f, 0.05f, 0.08f), 0f, 0.12f);
            copper = Mat("M_MermiBakir", new Color(0.9f, 0.52f, 0.32f), 0.2f, 0.6f);
            navy = Existing("M_Guvenlik");
            iron = Existing("M_ArabaDemir");
            sack = Existing("M_ArabaKese");
            cream = Existing("M_ArabaKrem");
            glow = Existing("M_SandikIsaret");
            var meshes = new List<Mesh>();
            var root = new GameObject("SaticiMasasi");
            var p = new PropMesh();
            Cabinet(p);
            Cloth(p);
            Goods(p);
            Lantern(p);
            p.Make("Govde", root.transform, meshes);

            var l = new GameObject("Isik").AddComponent<Light>();
            l.transform.SetParent(root.transform, false);
            l.transform.localPosition = new Vector3(0.2f, 1.25f, 0.4f);
            l.type = LightType.Point;
            l.color = new Color(1f, 0.78f, 0.5f);
            l.range = 4.5f;
            l.intensity = 2f;
            l.shadows = LightShadows.None;
            Save("SaticiMasasi", root, meshes);
            Debug.Log($"[Model] Satıcı masası kuruldu ({p.Triangles} üçgen).");
        }

        static void Cabinet(PropMesh p)
        {
            p.Box(walnut, new Vector3(0, 0.39f, 0), new Vector3(2 * X - 0.03f, 0.58f, 2 * Z - 0.03f), null, 0.01f);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Matrix4x4 m = At(sx * X, 0, sz * Z);
                    p.Lathe(walnut, m, 12, (0f, 0f), (0.03f, 0f), (0.036f, 0.02f), (0.02f, 0.05f), (0.036f, 0.1f), (0.036f, 0.16f), (0.028f, 0.2f), (0.036f, 0.34f), (0.036f, 0.46f), (0.027f, 0.6f), (0.038f, 0.65f), (0.038f, 0.69f));
                    foreach (float y in new[] { 0.13f, 0.4f, 0.64f })
                        p.Lathe(gold, m, 12, (0.034f, y - 0.014f), (0.044f, y - 0.008f), (0.044f, y + 0.008f), (0.034f, y + 0.014f));
                }
            float w = 2 * X - 0.03f, d = 2 * Z - 0.03f;
            var front = new Face(new Vector3(-w / 2, 0, d / 2 + 0.001f), Vector3.right, Vector3.forward);
            for (int i = 0; i < 3; i++) Niche(p, front, w / 2 + (i - 1) * 0.205f, 0.085f, i == 1);
            Row(p, front, w);
            foreach (float s in new[] { -1f, 1f })
            {
                var f = new Face(new Vector3(s * (w / 2 + 0.001f), 0, s * d / 2), new Vector3(0, 0, -s), new Vector3(s, 0, 0));
                Niche(p, f, d / 2, 0.12f, true);
                Row(p, f, d);
            }
            // tabla
            p.Box(walnut, new Vector3(0, Top - 0.025f, 0), new Vector3(0.86f, 0.05f, 0.56f), null, 0.012f);
            foreach (float sz in new[] { -1f, 1f }) p.Box(gold, new Vector3(0, Top - 0.025f, sz * 0.281f), new Vector3(0.84f, 0.014f, 0.008f), null, 0.003f);
            foreach (float sx in new[] { -1f, 1f }) p.Box(gold, new Vector3(sx * 0.431f, Top - 0.025f, 0), new Vector3(0.008f, 0.014f, 0.54f), null, 0.003f);
        }

        static void Niche(PropMesh p, Face f, float x, float half, bool star)
        {
            var arch = OrnamentMesh.Arch(x, half, 0.14f, 0.45f, 0.58f);
            OrnamentMesh.Fill(p, velvet, f, arch, 0.001f);
            OrnamentMesh.Line(p, gold, f, arch, 0.003f, 0.006f);
            if (star) OrnamentMesh.Star(p, pearl, gold, f, x, 0.33f, 0.058f, 0.003f);
            else
            {
                OrnamentMesh.Diamond(p, gold, f, x, 0.33f, 0.036f, 0.064f, 0.003f);
                OrnamentMesh.Diamond(p, pearl, f, x, 0.33f, 0.024f, 0.045f, 0.005f);
            }
            foreach (float y in new[] { 0.205f, 0.455f }) OrnamentMesh.Diamond(p, gold, f, x, y, 0.011f, 0.022f, 0.003f);
        }

        static void Row(PropMesh p, Face f, float w)
        {
            int n = Mathf.RoundToInt((w - 0.12f) / 0.07f);
            for (int i = 0; i <= n; i++)
                OrnamentMesh.Diamond(p, i % 2 == 0 ? pearl : gold, f, Mathf.Lerp(0.06f, w - 0.06f, i / (float)n), 0.635f, i % 2 == 0 ? 0.018f : 0.009f, i % 2 == 0 ? 0.014f : 0.009f, 0.002f);
        }

        // kadife örtü: tablada ince, önde sivri dilimli, altın kenar ve püskül
        static void Cloth(PropMesh p)
        {
            const float hx = 0.36f, zf = 0.292f, drop = 0.09f, tip = 0.05f;
            p.Box(velvet, new Vector3(0, Top + 0.004f, 0.006f), new Vector3(2 * hx, 0.008f, 2 * zf - 0.012f), null, 0.003f);
            const int n = 6;
            float w = 2 * hx / n;
            var edge = new List<Vector3> { new Vector3(-hx, Top - drop, zf + 0.004f) };
            for (int i = 0; i < n; i++)
            {
                float x0 = -hx + i * w, x1 = x0 + w, xm = (x0 + x1) / 2;
                Material m = i % 2 == 0 ? velvet : cream;
                var a = new Vector3(x0, Top + 0.006f, zf); var b = new Vector3(x1, Top + 0.006f, zf);
                var c = new Vector3(x1, Top - drop, zf + 0.004f); var t = new Vector3(xm, Top - drop - tip, zf + 0.005f); var d = new Vector3(x0, Top - drop, zf + 0.004f);
                p.Poly(m, Vector3.forward, a, b, c, t, d);
                p.Poly(m, Vector3.back, a, b, c, t, d);
                edge.Add(t); edge.Add(c);
                p.Lathe(gold, At(xm, Top - drop - tip - 0.04f, zf + 0.005f), 8, (0f, 0f), (0.01f, 0f), (0.007f, 0.022f), (0.004f, 0.026f), (0.009f, 0.034f), (0f, 0.042f));
            }
            p.Tube(gold, edge, 0.004f, 4);
            p.Tube(gold, new[] { new Vector3(-hx, Top + 0.008f, zf), new Vector3(hx, Top + 0.008f, zf) }, 0.005f, 5);
        }

        static void Goods(PropMesh p)
        {
            float y = Top + 0.008f;

            // verici: pirinç kenarlı telsiz, kadran, anten
            Quaternion q = Quaternion.Euler(0, 14, 0);
            var r = new Vector3(-0.27f, y, 0.06f);
            Vector3 R(float a, float b, float c) => r + q * new Vector3(a, b, c);
            p.Box(walnut, R(0, 0.07f, 0), new Vector3(0.2f, 0.13f, 0.11f), q, 0.014f);
            foreach (float s in new[] { -1f, 1f }) p.Box(gold, R(s * 0.096f, 0.07f, 0), new Vector3(0.014f, 0.136f, 0.116f), q, 0.004f);
            p.Lathe(gold, At(R(0.04f, 0.08f, 0.055f), q * Quaternion.Euler(90, 0, 0)), 16, (0.037f, 0f), (0.037f, 0.008f), (0.03f, 0.008f));
            p.Lathe(glow, At(R(0.04f, 0.08f, 0.055f), q * Quaternion.Euler(90, 0, 0)), 16, (0.031f, 0.005f), (0f, 0.006f));
            for (int i = 0; i < 4; i++) p.Box(gold, R(-0.042f, 0.052f + i * 0.018f, 0.056f), new Vector3(0.06f, 0.006f, 0.006f), q, 0.002f);
            p.Tube(iron, new[] { R(-0.07f, 0.13f, -0.03f), R(-0.09f, 0.4f, -0.04f) }, 0.006f, 6, false, 0.003f);
            p.Sphere(gold, R(-0.09f, 0.405f, -0.04f), Vector3.one * 0.013f, 8);

            // yelek: katlı, altın tokalı
            q = Quaternion.Euler(0, -8, 0);
            r = new Vector3(-0.03f, y, -0.1f);
            p.Box(navy, R(0, 0.03f, 0), new Vector3(0.24f, 0.056f, 0.2f), q, 0.02f);
            p.Box(navy, R(0, 0.08f, 0.004f), new Vector3(0.22f, 0.05f, 0.18f), q, 0.02f);
            foreach (float s in new[] { -0.055f, 0.055f })
            {
                p.Box(iron, R(s, 0.056f, 0.004f), new Vector3(0.026f, 0.108f, 0.206f), q, 0.006f);
                p.Box(gold, R(s, 0.07f, 0.11f), new Vector3(0.036f, 0.028f, 0.008f), q, 0.003f);
            }

            // kılık: fes, püskülü yana düşer (yeleğin üstünde)
            Matrix4x4 m = At(R(0.0f, 0.105f, 0f), Quaternion.Euler(0, 0, -5));
            p.Lathe(velvet, m, 18, (0.078f, 0f), (0.08f, 0.01f), (0.06f, 0.105f), (0.054f, 0.112f), (0f, 0.114f));
            p.Lathe(gold, m, 18, (0.078f, 0.004f), (0.082f, 0.008f), (0.08f, 0.018f), (0.076f, 0.022f));
            p.Tube(iron, new[] { m.MultiplyPoint3x4(new Vector3(0, 0.116f, 0)), m.MultiplyPoint3x4(new Vector3(0.03f, 0.12f, 0.03f)), m.MultiplyPoint3x4(new Vector3(0.05f, 0.1f, 0.052f)), m.MultiplyPoint3x4(new Vector3(0.056f, 0.05f, 0.06f)) }, 0.004f, 5, false, 0.011f);

            // mermiler: pirinç tepside
            var tray = new Vector3(0.05f, y, 0.16f);
            p.Lathe(gold, At(tray, Quaternion.identity), 18, (0f, 0.004f), (0.07f, 0.004f), (0.085f, 0.014f), (0.09f, 0.014f), (0.075f, 0f), (0f, 0f));
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.PI * 2 * i / 5 + 0.3f, k = i == 4 ? 0f : 1f;
                m = Matrix4x4.TRS(tray + new Vector3(Mathf.Cos(a) * 0.042f * k, 0.005f, Mathf.Sin(a) * 0.042f * k), Quaternion.identity, Vector3.one * 0.42f);
                p.Lathe(gold, m, 10, (0f, 0f), (0.036f, 0f), (0.038f, 0.012f), (0.031f, 0.018f), (0.035f, 0.028f), (0.034f, 0.135f), (0.031f, 0.14f));
                p.Lathe(copper, m, 10, (0.0305f, 0.138f), (0.0305f, 0.165f), (0.027f, 0.19f), (0.019f, 0.212f), (0f, 0.229f));
            }

            // tuzaklı kese ve dökülen altınlar
            m = Matrix4x4.TRS(new Vector3(0.27f, y, 0.06f), Quaternion.Euler(0, 20, 4), Vector3.one * 0.62f);
            p.Lathe(sack, m, 14, (0f, 0f), (0.11f, 0.005f), (0.155f, 0.05f), (0.165f, 0.11f), (0.14f, 0.18f), (0.085f, 0.235f), (0.045f, 0.262f), (0.04f, 0.275f), (0.062f, 0.295f), (0.066f, 0.315f), (0.045f, 0.33f), (0f, 0.325f));
            p.Lathe(gold, m, 12, (0.046f, 0.255f), (0.054f, 0.262f), (0.054f, 0.276f), (0.044f, 0.283f));
            p.Lathe(gold, m * At(new Vector3(0, 0.12f, 0.155f), Quaternion.Euler(80, 0, 0)), 12, (0.05f, 0f), (0.05f, 0.012f), (0.038f, 0.012f), (0.034f, 0.006f), (0f, 0.006f));
            foreach (var c in new[] { new Vector3(0.18f, 0, 0.19f), new Vector3(0.215f, 0.0f, 0.215f), new Vector3(0.2f, 0.007f, 0.2f), new Vector3(0.29f, 0, 0.205f) })
                p.Lathe(gold, At(new Vector3(c.x, y + c.y, c.z), Quaternion.Euler(c.y * 900, 0, 0)), 12, (0f, 0f), (0.02f, 0f), (0.02f, 0.006f), (0f, 0.006f));
        }

        // arka köşede kıvrımlı direk ve asılı fener
        static void Lantern(PropMesh p)
        {
            const float x = 0.385f, z = -0.235f;
            p.Lathe(gold, At(x, Top, z), 12, (0f, 0f), (0.034f, 0f), (0.034f, 0.01f), (0.018f, 0.03f), (0.014f, 0.05f));
            p.Tube(gold, new[]
            {
                new Vector3(x, Top, z), new Vector3(x, 1.3f, z), new Vector3(x - 0.004f, 1.42f, z + 0.01f), new Vector3(x - 0.03f, 1.49f, z + 0.04f),
                new Vector3(x - 0.07f, 1.5f, z + 0.085f), new Vector3(x - 0.1f, 1.46f, z + 0.12f), new Vector3(x - 0.105f, 1.42f, z + 0.125f)
            }, 0.012f, 7, false, 0.006f);
            p.Lathe(gold, At(x, 1.1f, z), 10, (0.01f, -0.02f), (0.022f, 0f), (0.01f, 0.02f));
            p.Sphere(gold, new Vector3(x - 0.004f, 1.43f, z + 0.005f), Vector3.one * 0.018f, 8);
            const float k = 1.25f;
            Matrix4x4 m = Matrix4x4.TRS(new Vector3(x - 0.105f, 1.16f, z + 0.125f), Quaternion.identity, Vector3.one * k);
            p.Lathe(gold, m, 6, (0f, -0.025f), (0.03f, -0.01f), (0.055f, 0f), (0.055f, 0.014f), (0.045f, 0.014f));
            p.Lathe(glow, m, 6, (0.04f, 0.014f), (0.046f, 0.07f), (0.04f, 0.13f));
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.PI * i / 3;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                p.Tube(gold, new[] { m.MultiplyPoint3x4(d * 0.043f + Vector3.up * 0.012f), m.MultiplyPoint3x4(d * 0.049f + Vector3.up * 0.07f), m.MultiplyPoint3x4(d * 0.043f + Vector3.up * 0.13f) }, 0.006f, 4);
            }
            p.Lathe(gold, m, 6, (0.04f, 0.128f), (0.056f, 0.128f), (0.056f, 0.14f), (0.03f, 0.17f), (0.008f, 0.2f), (0f, 0.215f));
        }
    }
}
