using System;
using System.Collections.Generic;
using UnityEngine;
using static GrandBazaar.EditorTools.PropMesh;

namespace GrandBazaar.EditorTools
{
    /// <summary>Tezgâh mallarının tek tek çizimi (ölçüler metre, en yüksek parça ~0,4 m).</summary>
    public static partial class CounterGoodsBuilder
    {
        internal static Material walnut, gold, silver, copper, velvet, navy, black, cream, white, red, green, blue, teal, orange, yellow, brown, pink, mint, purple, leather, amber;

        // "None" bayraklı malzemede URP, dosyayı içe alırken _EMISSION anahtarını kapatır; mallar loş sokakta seçilsin diye bayrak açık kalır
        static Material Lit(string name, Color color, float metallic, float smooth, float glow)
        {
            Material m = Mat(name, color, metallic, smooth, glow);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        internal static void LoadMaterials()
        {
            Material C(string n, float r, float g, float b, float smooth = 0.25f, float glow = 0.055f) => Lit("M_Mal" + n, new Color(r, g, b), 0f, smooth, glow);
            walnut = Lit("M_MalCeviz", new Color(0.46f, 0.26f, 0.14f), 0f, 0.35f, 0.05f);
            gold = Lit("M_MalAltin", new Color(1f, 0.72f, 0.28f), 0.2f, 0.6f, 0.09f);
            silver = Lit("M_MalGumus", new Color(0.86f, 0.88f, 0.92f), 0.2f, 0.65f, 0.065f);
            copper = Lit("M_MalBakir", new Color(0.9f, 0.46f, 0.25f), 0.25f, 0.6f, 0.065f);
            velvet = Lit("M_MalKadife", new Color(0.66f, 0.07f, 0.11f), 0f, 0.12f, 0.065f);
            navy = C("Lacivert", 0.12f, 0.2f, 0.5f);
            black = C("Siyah", 0.1f, 0.085f, 0.08f, 0.5f);
            cream = C("Krem", 0.93f, 0.85f, 0.68f);
            white = C("Beyaz", 0.95f, 0.94f, 0.9f, 0.5f);
            red = C("Kirmizi", 0.75f, 0.1f, 0.08f);
            green = C("Yesil", 0.12f, 0.45f, 0.26f);
            blue = C("Mavi", 0.1f, 0.26f, 0.68f, 0.45f);
            teal = C("Turkuaz", 0.08f, 0.6f, 0.62f, 0.45f);
            orange = C("Turuncu", 0.92f, 0.45f, 0.08f);
            yellow = C("Sari", 0.95f, 0.74f, 0.15f);
            brown = C("Kahve", 0.42f, 0.22f, 0.1f);
            pink = C("Pembe", 0.94f, 0.5f, 0.6f);
            mint = C("Fistik", 0.6f, 0.78f, 0.4f);
            purple = C("Mor", 0.42f, 0.14f, 0.42f);
            leather = C("Deri", 0.72f, 0.4f, 0.18f, 0.4f);
            amber = C("Kehribar", 0.95f, 0.5f, 0.08f, 0.6f, 0.1f);
        }

        static void Stock(string trade, out Item[] tall, out Item[] low)
        {
            Item I(float w, Action<Pen, System.Random> d) => new Item(w, d);
            switch (trade)
            {
                case "Kuyumcu":
                    tall = new[] { I(0.24f, (p, r) => Bust(p, velvet, gold, red)), I(0.32f, (p, r) => Bangles(p, gold)), I(0.24f, (p, r) => Bust(p, navy, gold, green)), I(0.3f, (p, r) => JewelChest(p)) };
                    low = new[] { I(0.3f, (p, r) => RingTray(p, gold, red)), I(0.22f, (p, r) => Bracelets(p, gold)), I(0.3f, (p, r) => RingTray(p, gold, blue)) };
                    break;
                case "Gümüşçü":
                    tall = new[] { I(0.24f, (p, r) => Bust(p, navy, silver, blue)), I(0.26f, (p, r) => Jug(p, silver, silver, black)), I(0.32f, (p, r) => Bangles(p, silver)), I(0.2f, (p, r) => Candlestick(p, silver)) };
                    low = new[] { I(0.3f, (p, r) => RingTray(p, silver, teal)), I(0.3f, (p, r) => TeaTray(p, silver)), I(0.22f, (p, r) => Bracelets(p, silver)) };
                    break;
                case "Sarraf":
                    tall = new[] { I(0.4f, (p, r) => Scales(p)), I(0.3f, (p, r) => JewelChest(p)), I(0.24f, (p, r) => Bust(p, velvet, gold, green)) };
                    low = new[] { I(0.24f, Coins), I(0.3f, (p, r) => RingTray(p, gold, green)), I(0.26f, (p, r) => Ingots(p)) };
                    break;
                case "Tesbihçi":
                    tall = new[] { I(0.36f, (p, r) => RosaryStand(p, r)), I(0.3f, (p, r) => JewelChest(p)) };
                    low = new[] { I(0.22f, (p, r) => RosaryDish(p, amber)), I(0.22f, (p, r) => RosaryDish(p, teal)), I(0.22f, (p, r) => RosaryDish(p, black)), I(0.22f, (p, r) => RosaryDish(p, red)) };
                    break;
                case "Manifaturacı":
                    tall = new[] { I(0.4f, FabricRolls), I(0.36f, (p, r) => FabricStack(p, r, 6)) };
                    low = new[] { I(0.36f, (p, r) => FabricStack(p, r, 3)), I(0.3f, (p, r) => FoldedShawl(p, r)), I(0.36f, (p, r) => FabricStack(p, r, 4)) };
                    break;
                case "Tuhafiyeci":
                    tall = new[] { I(0.36f, Ribbons), I(0.24f, (p, r) => GiftBox(p, pink, cream, 0.2f)), I(0.17f, (p, r) => Jar(p, teal)), I(0.17f, (p, r) => Jar(p, yellow)) };
                    low = new[] { I(0.36f, Spools), I(0.28f, (p, r) => ButtonTray(p, r)), I(0.22f, (p, r) => GiftBox(p, mint, white, 0.09f)) };
                    break;
                case "Saraciye":
                    tall = new[] { I(0.3f, (p, r) => Satchel(p, leather)), I(0.3f, (p, r) => Satchel(p, black)), I(0.3f, (p, r) => Satchel(p, red)) };
                    low = new[] { I(0.14f, (p, r) => Belt(p, brown)), I(0.24f, (p, r) => Wallets(p)), I(0.14f, (p, r) => Belt(p, black)), I(0.24f, (p, r) => Slippers(p)) };
                    break;
                case "Aktar":
                    tall = new[] { I(0.3f, (p, r) => SpiceSack(p, yellow)), I(0.17f, (p, r) => Jar(p, red)), I(0.17f, (p, r) => Jar(p, green)), I(0.3f, (p, r) => SpiceSack(p, red)), I(0.24f, (p, r) => Mortar(p)), I(0.3f, (p, r) => SpiceSack(p, brown)) };
                    low = new[] { I(0.32f, (p, r) => SpiceBowl(p, red)), I(0.32f, (p, r) => SpiceBowl(p, yellow)), I(0.24f, (p, r) => Cinnamon(p)), I(0.32f, (p, r) => SpiceBowl(p, green)), I(0.32f, (p, r) => SpiceBowl(p, orange)) };
                    break;
                case "Lokumcu":
                    tall = new[] { I(0.36f, (p, r) => TierStand(p)), I(0.24f, (p, r) => GiftBox(p, pink, gold, 0.16f)), I(0.17f, (p, r) => Jar(p, pink)), I(0.17f, (p, r) => Jar(p, mint)) };
                    low = new[] { I(0.32f, (p, r) => LokumTray(p, pink, red)), I(0.34f, (p, r) => LokumBox(p)), I(0.32f, (p, r) => LokumTray(p, mint, green)), I(0.32f, (p, r) => LokumTray(p, yellow, orange)) };
                    break;
                case "Antikacı":
                    tall = new[] { I(0.4f, (p, r) => Gramophone(p)), I(0.2f, (p, r) => Candlestick(p, gold)), I(0.26f, (p, r) => Clock(p)), I(0.3f, (p, r) => Samovar(p, gold)) };
                    low = new[] { I(0.32f, (p, r) => MagicLamp(p)), I(0.26f, (p, r) => Books(p)), I(0.24f, Coins), I(0.3f, (p, r) => TeaTray(p, copper)) };
                    break;
                case "Bakırcı":
                    tall = new[] { I(0.3f, (p, r) => Samovar(p, copper)), I(0.32f, (p, r) => Plate(p, copper, gold, copper, gold)), I(0.26f, (p, r) => Jug(p, copper, gold, gold)) };
                    low = new[] { I(0.3f, (p, r) => TeaTray(p, copper)), I(0.36f, (p, r) => CoffeePots(p)), I(0.24f, (p, r) => Mortar(p)) };
                    break;
                default:   // Seramikçi
                    tall = new[] { I(0.32f, (p, r) => Plate(p, white, blue, teal, red)), I(0.22f, (p, r) => Vase(p, white, blue, red)), I(0.26f, (p, r) => Jug(p, teal, white, blue)), I(0.32f, (p, r) => Plate(p, white, teal, red, blue)), I(0.22f, (p, r) => Vase(p, blue, white, teal)) };
                    low = new[] { I(0.26f, (p, r) => Bowls(p, white, blue)), I(0.28f, (p, r) => Tile(p, blue, red)), I(0.26f, (p, r) => Bowls(p, teal, white)), I(0.28f, (p, r) => Tile(p, teal, blue)) };
                    break;
            }
        }

        static float Rnd(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static Vector3[] Circle(float cx, float cy, float cz, float rx, float ry, int n, bool flat)
        {
            var p = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 2 * i / n;
                p[i] = flat ? new Vector3(cx + Mathf.Cos(a) * rx, cy, cz + Mathf.Sin(a) * ry) : new Vector3(cx + Mathf.Sin(a) * rx, cy + Mathf.Cos(a) * ry, cz);
            }
            return p;
        }

        // ------------------------------------------------------------------ Mücevher

        static readonly (float r, float y)[] BustShape = { (0f, 0.014f), (0.076f, 0.014f), (0.084f, 0.05f), (0.102f, 0.12f), (0.118f, 0.172f), (0.112f, 0.198f), (0.076f, 0.22f), (0.04f, 0.236f), (0.033f, 0.262f), (0.033f, 0.297f), (0f, 0.3f) };

        static void Bust(Pen p, Material cloth, Material metal, Material gem)
        {
            p.Box(walnut, 0, 0.009f, 0, 0.2f, 0.018f, 0.12f, 0.004f);
            var flat = new Vector3(1, 1, 0.5f);
            p.Turn(cloth, p.M(0, 0, 0, null, flat), 16, BustShape);
            float R(float y)
            {
                for (int i = 0; i + 1 < BustShape.Length; i++)
                    if (y >= BustShape[i].y && y <= BustShape[i + 1].y) return Mathf.Lerp(BustShape[i].r, BustShape[i + 1].r, Mathf.InverseLerp(BustShape[i].y, BustShape[i + 1].y, y));
                return 0.03f;
            }
            Vector3 On(float a, float drop) { float y = 0.228f - drop * (Mathf.Cos(a) + 1) / 2, r = R(y) + 0.005f; return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r * 0.5f + 0.003f); }
            for (int i = 0; i < 22; i++) p.Bead(metal, On(Mathf.PI * 2 * i / 22, 0.045f), 0.0065f);
            for (int i = -6; i <= 6; i++) p.Bead(metal, On(i * 0.2f, 0.085f), i % 2 == 0 ? 0.008f : 0.0055f);
            p.Gem(gem, On(0, 0.085f) + new Vector3(0, -0.02f, 0.004f), 0.015f);
        }

        static void RingTray(Pen p, Material metal, Material gem)
        {
            p.Box(walnut, 0, 0.025f, 0, 0.29f, 0.05f, 0.21f, 0.008f);
            p.Box(velvet, 0, 0.048f, 0, 0.26f, 0.012f, 0.18f, 0.004f);
            for (int s = -1; s <= 1; s += 2) p.Box(metal, 0, 0.026f, s * 0.106f, 0.27f, 0.01f, 0.004f, 0.001f);
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < 3; k++)
                {
                    float x = -0.09f + i * 0.06f, z = -0.056f + k * 0.056f;
                    p.Tube(metal, 0.0036f, 4, true, Circle(x, 0.066f, z, 0.016f, 0.016f, 9, false));
                    p.Gem((i + k) % 2 == 0 ? gem : white, new Vector3(x, 0.086f, z), 0.0085f);
                }
        }

        static void Bangles(Pen p, Material metal)
        {
            p.Box(walnut, 0, 0.012f, 0, 0.3f, 0.024f, 0.12f, 0.006f);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Lathe(walnut, s * 0.135f, 0.02f, 0, 10, (0.016f, 0f), (0.01f, 0.03f), (0.012f, 0.1f), (0.018f, 0.13f));
                p.Bead(metal, new Vector3(s * 0.135f, 0.196f, 0), 0.012f);
            }
            p.Turn(velvet, p.M(-0.135f, 0.155f, 0, Quaternion.Euler(0, 0, -90)), 14, (0f, 0f), (0.034f, 0f), (0.034f, 0.27f), (0f, 0.27f));
            for (int i = 0; i < 7; i++)
            {
                float x = -0.102f + i * 0.034f;
                var c = new Vector3[14];
                for (int k = 0; k < 14; k++) { float a = Mathf.PI * 2 * k / 14; c[k] = new Vector3(x, 0.152f + Mathf.Cos(a) * 0.042f, Mathf.Sin(a) * 0.042f); }
                p.Tube(metal, i % 3 == 1 ? 0.0085f : 0.0055f, 5, true, c);
            }
        }

        static void Bracelets(Pen p, Material metal)
        {
            p.Lathe(velvet, 0, 0, 0, 18, (0f, 0f), (0.1f, 0f), (0.108f, 0.012f), (0.1f, 0.026f), (0.06f, 0.032f), (0f, 0.03f));
            p.Tube(metal, 0.005f, 4, true, Circle(0, 0.014f, 0, 0.108f, 0.108f, 18, true));
            foreach (Vector3 c in Circle(0, 0.037f, 0, 0.062f, 0.062f, 14, true)) p.Bead(metal, c, 0.011f);
            p.Gem(red, new Vector3(0, 0.046f, 0.062f), 0.013f);
            p.Tube(metal, 0.006f, 5, true, Circle(0, 0.036f, 0, 0.034f, 0.034f, 12, true));
        }

        static void JewelChest(Pen p)
        {
            p.Box(walnut, 0, 0.055f, 0, 0.26f, 0.11f, 0.17f, 0.008f);
            p.Box(velvet, 0, 0.108f, 0, 0.235f, 0.008f, 0.145f, 0.002f);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Box(gold, s * 0.1f, 0.055f, 0, 0.018f, 0.114f, 0.176f, 0.003f);
                p.Box(gold, s * 0.1f, 0.2f, -0.112f, 0.018f, 0.16f, 0.03f, 0.003f, Quaternion.Euler(-14, 0, 0));
            }
            p.Box(walnut, 0, 0.2f, -0.112f, 0.26f, 0.155f, 0.024f, 0.006f, Quaternion.Euler(-14, 0, 0));
            p.Box(velvet, 0, 0.2f, -0.099f, 0.225f, 0.125f, 0.006f, 0.002f, Quaternion.Euler(-14, 0, 0));
            OrnamentMesh.Star(p.m, gold, red, p.Front(0, 0.055f, 0.086f), 0, 0, 0.026f, 0.002f);
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.4f, r = 0.018f * Mathf.Sqrt(i);
                var c = new Vector3(Mathf.Cos(a) * r * 1.4f, 0.122f + 0.014f * (1 - i / 14f), Mathf.Sin(a) * r * 0.85f);
                if (i % 4 == 3) p.Gem(i % 8 == 3 ? red : green, c, 0.014f); else p.Bead(i % 2 == 0 ? gold : white, c, 0.012f);
            }
            p.Tube(white, 0.005f, 4, false, new Vector3(0.04f, 0.125f, 0.04f), new Vector3(0.06f, 0.12f, 0.08f), new Vector3(0.055f, 0.1f, 0.095f), new Vector3(0.045f, 0.05f, 0.098f), new Vector3(0.02f, 0.035f, 0.098f), new Vector3(-0.01f, 0.06f, 0.097f), new Vector3(-0.02f, 0.112f, 0.085f));
        }

        static void Coins(Pen p, System.Random r)
        {
            void Stack(float x, float z, int n)
            {
                var prof = new List<(float, float)> { (0f, 0f) };
                for (int i = 0; i < n; i++) { prof.Add((0.026f, i * 0.008f)); prof.Add((0.026f, i * 0.008f + 0.006f)); prof.Add((0.0225f, i * 0.008f + 0.008f)); }
                prof.Add((0f, n * 0.008f));
                p.Lathe(gold, x, 0, z, 12, prof.ToArray());
            }
            Stack(-0.07f, -0.03f, 8); Stack(-0.01f, -0.045f, 5); Stack(0.05f, -0.03f, 10); Stack(-0.04f, 0.02f, 3); Stack(0.02f, 0.02f, 6);
            for (int i = 0; i < 6; i++)
                p.Turn(gold, p.M(-0.08f + i * 0.033f, 0.001f + i % 2 * 0.003f, Rnd(r, 0.065f, 0.095f), Quaternion.Euler(i % 2 * 9, 0, 0)), 12, (0f, 0f), (0.024f, 0f), (0.024f, 0.006f), (0f, 0.006f));
        }

        static void Ingots(Pen p)
        {
            p.Box(velvet, 0, 0.006f, 0, 0.25f, 0.012f, 0.18f, 0.003f);
            for (int i = 0; i < 6; i++)
            {
                int lv = i < 3 ? 0 : i < 5 ? 1 : 2;
                float x = lv == 0 ? (i - 1) * 0.072f : lv == 1 ? (i - 3.5f) * 0.072f : 0, y = 0.012f + lv * 0.034f;
                Vector3 V(float a, float b, float c) => new Vector3(x + a, y + b, c);
                const float w = 0.034f, t = 0.024f, d = 0.07f, e = 0.06f, h = 0.033f;
                p.Quad(gold, Vector3.up, V(-t, h, -e), V(t, h, -e), V(t, h, e), V(-t, h, e));
                p.Quad(gold, Vector3.forward, V(-w, 0, d), V(w, 0, d), V(t, h, e), V(-t, h, e));
                p.Quad(gold, Vector3.back, V(-w, 0, -d), V(w, 0, -d), V(t, h, -e), V(-t, h, -e));
                p.Quad(gold, Vector3.right, V(w, 0, -d), V(w, 0, d), V(t, h, e), V(t, h, -e));
                p.Quad(gold, Vector3.left, V(-w, 0, -d), V(-w, 0, d), V(-t, h, e), V(-t, h, -e));
            }
        }

        static void Scales(Pen p)
        {
            p.Box(walnut, 0, 0.016f, 0, 0.24f, 0.032f, 0.12f, 0.008f);
            p.Lathe(gold, 0, 0.03f, 0, 12, (0.034f, 0f), (0.03f, 0.012f), (0.012f, 0.03f), (0.01f, 0.16f), (0.018f, 0.175f), (0.01f, 0.19f), (0.009f, 0.28f), (0.016f, 0.295f), (0.005f, 0.32f), (0f, 0.335f));
            p.Tube(gold, 0.006f, 5, false, new Vector3(-0.17f, 0.29f, 0), new Vector3(-0.09f, 0.305f, 0), new Vector3(0, 0.31f, 0), new Vector3(0.09f, 0.325f, 0), new Vector3(0.17f, 0.33f, 0));
            foreach (float s in new[] { -1f, 1f })
            {
                float top = s < 0 ? 0.29f : 0.33f, y = top - 0.2f, x = s * 0.165f;
                p.Lathe(gold, x, y, 0, 16, (0f, 0f), (0.034f, 0.004f), (0.056f, 0.018f), (0.06f, 0.018f), (0.036f, -0.002f), (0f, -0.006f));
                for (int k = 0; k < 3; k++)
                {
                    float a = Mathf.PI * 2 * k / 3 + 0.5f;
                    p.Tube(gold, 0.0022f, 3, false, new Vector3(x, top, 0), new Vector3(x + Mathf.Cos(a) * 0.056f, y + 0.018f, Mathf.Sin(a) * 0.056f));
                }
                for (int k = 0; k < (s < 0 ? 4 : 2); k++) p.Lathe(gold, x - 0.01f + k % 2 * 0.02f, y + 0.005f + k * 0.005f, 0.004f, 10, (0f, 0f), (0.02f, 0f), (0.02f, 0.005f), (0f, 0.005f));
            }
        }

        // ------------------------------------------------------------------ Tesbih

        static void Rosary(Pen p, Material m, Vector3[] loop, Vector3 tail, Vector3 dir)
        {
            foreach (Vector3 c in loop) p.Bead(m, c, 0.0105f);
            p.Bead(gold, tail, 0.009f);
            p.Line(m, 0.005f, 5, false, 0.005f, tail + dir * 0.006f, tail + dir * 0.035f);
            p.Line(gold, 0.004f, 5, false, 0.012f, tail + dir * 0.035f, tail + dir * 0.075f);
        }

        static void RosaryStand(Pen p, System.Random r)
        {
            p.Box(walnut, 0, 0.012f, 0, 0.35f, 0.024f, 0.12f, 0.006f);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Lathe(walnut, s * 0.16f, 0.02f, 0, 10, (0.016f, 0f), (0.01f, 0.03f), (0.013f, 0.15f), (0.01f, 0.28f), (0.015f, 0.325f));
                p.Bead(gold, new Vector3(s * 0.16f, 0.355f, 0), 0.014f);
            }
            p.Tube(gold, 0.007f, 6, false, new Vector3(-0.16f, 0.33f, 0), new Vector3(0.16f, 0.33f, 0));
            Material[] c = { amber, black, teal, red, green };
            int k0 = r.Next(c.Length);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.112f + i * 0.056f;
                Rosary(p, c[(k0 + i) % c.Length], Circle(x, 0.228f, i % 2 * 0.008f + 0.012f, 0.023f, 0.105f, 19, false), new Vector3(x, 0.112f, i % 2 * 0.008f + 0.012f), Vector3.down);
            }
        }

        static void RosaryDish(Pen p, Material m)
        {
            p.Lathe(gold, 0, 0, 0, 18, (0f, 0.006f), (0.075f, 0.006f), (0.098f, 0.02f), (0.103f, 0.02f), (0.08f, 0f), (0f, 0f));
            p.Lathe(velvet, 0, 0.006f, 0, 18, (0.076f, 0f), (0.07f, 0.006f), (0f, 0.007f));
            Rosary(p, m, Circle(0, 0.022f, 0, 0.056f, 0.05f, 17, true), new Vector3(0.012f, 0.026f, 0.064f), new Vector3(0.25f, -0.05f, 0.75f).normalized);
            foreach (Vector3 c in Circle(0, 0.024f, 0, 0.026f, 0.022f, 8, true)) p.Bead(m, c, 0.0095f);
        }

        // ------------------------------------------------------------------ Kumaş, tuhafiye, deri

        static Material[] Cloths => new[] { red, blue, green, orange, purple, yellow, cream, teal, velvet, navy };

        static void FabricStack(Pen p, System.Random r, int n)
        {
            var c = Cloths;
            int k = r.Next(c.Length);
            for (int i = 0; i < n; i++)
            {
                float y = 0.024f + i * 0.046f, w = 0.34f - Rnd(r, 0f, 0.025f), dx = Rnd(r, -0.008f, 0.008f);
                Material a = c[(k + i * 3) % c.Length], b = c[(k + i * 3 + 5) % c.Length];
                p.Box(a, dx, y, 0, w, 0.044f, 0.26f, 0.018f);
                if (i % 2 == 0) p.Box(b == cream ? gold : b, dx, y, 0.001f, 0.05f, 0.046f, 0.262f, 0.018f);   // enine şerit
                else foreach (float s in new[] { -0.3f, 0.3f }) p.Box(gold, dx + w * s, y, 0.001f, 0.012f, 0.046f, 0.262f, 0.018f);
            }
        }

        static void FabricRolls(Pen p, System.Random r)
        {
            var c = Cloths;
            int k = r.Next(c.Length);
            const float R = 0.052f, len = 0.3f;
            for (int i = 0; i < 6; i++)
            {
                int lv = i < 3 ? 0 : i < 5 ? 1 : 2;
                float x = lv == 0 ? (i - 1) * 2 * R : lv == 1 ? (i - 3.5f) * 2 * R : 0, y = R + lv * R * 1.74f, z = Rnd(r, -0.012f, 0.012f);
                Material a = c[(k + i * 3) % c.Length];
                Matrix4x4 m = p.M(x, y, z - len / 2, Quaternion.Euler(90, 0, 0));
                p.Turn(a, m, 16, (0f, 0f), (R, 0.002f), (R, len - 0.002f), (R * 0.86f, len), (R * 0.82f, len - 0.004f), (R * 0.6f, len - 0.004f), (R * 0.56f, len), (R * 0.3f, len));
                p.Turn(walnut, m, 10, (R * 0.3f, len - 0.004f), (R * 0.3f, len + 0.01f), (0f, len + 0.01f));
            }
        }

        static void FoldedShawl(Pen p, System.Random r)
        {
            Material a = Cloths[r.Next(6)];
            p.Box(a, 0, 0.018f, 0, 0.28f, 0.036f, 0.24f, 0.016f);
            p.Box(cream, 0, 0.05f, 0.004f, 0.26f, 0.032f, 0.22f, 0.014f);
            p.Box(a, 0, 0.08f, 0, 0.27f, 0.032f, 0.23f, 0.014f);
            for (int i = 0; i < 5; i++)
                p.Quad(gold, Vector3.up, new Vector3(-0.1f + i * 0.05f + 0.018f, 0.0968f, 0.06f), new Vector3(-0.1f + i * 0.05f, 0.0968f, 0.085f), new Vector3(-0.1f + i * 0.05f - 0.018f, 0.0968f, 0.06f), new Vector3(-0.1f + i * 0.05f, 0.0968f, 0.035f));
            for (int i = 0; i < 12; i++) p.Line(cream, 0.0045f, 4, false, 0.006f, new Vector3(-0.12f + i * 0.0218f, 0.07f, 0.115f), new Vector3(-0.12f + i * 0.0218f, 0.03f, 0.13f));
        }

        static void Spools(Pen p, System.Random r)
        {
            var c = Cloths;
            int k = r.Next(c.Length);
            void S(float x, float y, float z)
            {
                p.Lathe(walnut, x, y, z, 9, (0f, 0f), (0.026f, 0f), (0.026f, 0.008f), (0.012f, 0.009f));
                p.Lathe(c[k++ % c.Length], x, y, z, 9, (0.018f, 0.008f), (0.0225f, 0.02f), (0.0225f, 0.046f), (0.018f, 0.058f));
                p.Lathe(walnut, x, y, z, 9, (0.012f, 0.057f), (0.026f, 0.058f), (0.026f, 0.066f), (0f, 0.066f));
            }
            p.Box(walnut, 0, 0.008f, 0, 0.35f, 0.016f, 0.15f, 0.004f);
            for (int i = 0; i < 6; i++) { S(-0.14f + i * 0.056f, 0.016f, -0.032f); S(-0.14f + i * 0.056f, 0.016f, 0.03f); }
            for (int i = 0; i < 5; i++) S(-0.112f + i * 0.056f, 0.082f, 0f);
        }

        static void Ribbons(Pen p, System.Random r)
        {
            var c = Cloths;
            int k = r.Next(c.Length);
            p.Box(walnut, 0, 0.012f, 0, 0.35f, 0.024f, 0.13f, 0.006f);
            foreach (float s in new[] { -1f, 1f }) p.Box(walnut, s * 0.163f, 0.13f, 0, 0.018f, 0.23f, 0.06f, 0.005f);
            foreach (float y in new[] { 0.085f, 0.195f })
            {
                p.Tube(gold, 0.006f, 6, false, new Vector3(-0.163f, y, 0), new Vector3(0.163f, y, 0));
                for (int i = 0; i < 6; i++)
                {
                    float x = -0.125f + i * 0.05f;
                    Material a = c[k++ % c.Length];
                    p.Turn(a, p.M(x - 0.016f, y, 0, Quaternion.Euler(0, 0, -90)), 14, (0.012f, 0f), (0.048f, 0f), (0.048f, 0.032f), (0.012f, 0.032f));
                    p.Quad(a, Vector3.forward, new Vector3(x - 0.016f, y, 0.0485f), new Vector3(x + 0.016f, y, 0.0485f), new Vector3(x + 0.016f, y - 0.07f, 0.053f), new Vector3(x, y - 0.058f, 0.053f), new Vector3(x - 0.016f, y - 0.07f, 0.053f));
                }
            }
        }

        static void ButtonTray(Pen p, System.Random r)
        {
            p.Box(walnut, 0, 0.014f, 0, 0.27f, 0.028f, 0.19f, 0.005f);
            for (int i = 0; i < 3; i++)
                for (int k = 0; k < 2; k++)
                {
                    float x = (i - 1) * 0.085f, z = (k - 0.5f) * 0.085f;
                    Material a = Cloths[(i * 2 + k * 3) % 8];
                    p.Box(cream, x, 0.028f, z, 0.076f, 0.006f, 0.076f, 0.001f);
                    for (int b = 0; b < 7; b++)
                        p.Lathe(a, x + (b == 6 ? 0 : Mathf.Cos(b * 1.047f) * 0.021f), b == 6 ? 0.037f : 0.031f, z + (b == 6 ? 0 : Mathf.Sin(b * 1.047f) * 0.021f), 9, (0.012f, 0f), (0.012f, 0.005f), (0.007f, 0.004f), (0f, 0.004f));
                }
        }

        static void GiftBox(Pen p, Material a, Material ribbon, float h)
        {
            p.Box(a, 0, h / 2, 0, 0.2f, h, 0.16f, 0.005f);
            p.Box(a, 0, h + 0.008f, 0, 0.21f, 0.03f, 0.17f, 0.005f);
            p.Box(ribbon, 0, h / 2 + 0.012f, 0, 0.026f, h + 0.026f, 0.174f, 0.003f);
            p.Box(ribbon, 0, h / 2 + 0.012f, 0, 0.214f, h + 0.026f, 0.026f, 0.003f);
            float y = h + 0.025f;
            foreach (float s in new[] { -1f, 1f })
                p.Tube(ribbon, 0.007f, 5, true, new Vector3(0, y, 0), new Vector3(s * 0.022f, y + 0.026f, 0.006f), new Vector3(s * 0.052f, y + 0.032f, 0.008f), new Vector3(s * 0.056f, y + 0.014f, 0.008f), new Vector3(s * 0.026f, y + 0.003f, 0.004f));
            p.Bead(ribbon, new Vector3(0, y + 0.006f, 0), 0.012f);
        }

        static void Jar(Pen p, Material a)
        {
            p.Lathe(a, 0, 0, 0, 16, (0f, 0f), (0.058f, 0f), (0.07f, 0.014f), (0.074f, 0.06f), (0.074f, 0.13f), (0.066f, 0.165f), (0.05f, 0.178f));
            p.Lathe(gold, 0, 0.176f, 0, 16, (0.05f, 0f), (0.056f, 0.004f), (0.056f, 0.02f), (0.036f, 0.034f), (0.01f, 0.04f), (0.008f, 0.048f), (0.015f, 0.058f), (0f, 0.07f));
            p.Lathe(gold, 0, 0, 0, 16, (0.0745f, 0.052f), (0.0765f, 0.056f), (0.0765f, 0.062f), (0.0745f, 0.066f));
            Face f = p.Front(0, 0.1f, 0.072f);
            OrnamentMesh.Diamond(p.m, cream, f, 0, 0, 0.034f, 0.03f, 0.004f);
            OrnamentMesh.Diamond(p.m, a, f, 0, 0, 0.018f, 0.016f, 0.006f);
        }

        static void Satchel(Pen p, Material a)
        {
            p.Box(a, 0, 0.105f, 0, 0.27f, 0.21f, 0.09f, 0.022f);
            p.Box(a, 0, 0.15f, 0.047f, 0.26f, 0.125f, 0.014f, 0.005f);
            p.Box(a, 0, 0.212f, 0.004f, 0.26f, 0.014f, 0.095f, 0.005f);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Box(brown, s * 0.07f, 0.125f, 0.056f, 0.024f, 0.14f, 0.006f, 0.002f);
                p.Box(gold, s * 0.07f, 0.088f, 0.06f, 0.034f, 0.026f, 0.006f, 0.002f);
                p.Lathe(gold, s * 0.055f, 0.216f, 0, 8, (0.012f, 0f), (0.012f, 0.008f), (0f, 0.01f));
            }
            p.Tube(brown, 0.0085f, 6, false, new Vector3(-0.055f, 0.22f, 0), new Vector3(-0.052f, 0.262f, 0), new Vector3(-0.028f, 0.287f, 0), new Vector3(0.028f, 0.287f, 0), new Vector3(0.052f, 0.262f, 0), new Vector3(0.055f, 0.22f, 0));
            OrnamentMesh.Star(p.m, gold, a, p.Front(0, 0.15f, 0.0545f), 0, 0, 0.02f, 0.001f);
        }

        static void Belt(Pen p, Material a)
        {
            foreach (float r in new[] { 0.06f, 0.047f, 0.034f, 0.021f }) p.Lathe(a, 0, 0, 0, 16, (r - 0.0075f, 0.002f), (r, 0f), (r, 0.038f), (r - 0.0075f, 0.04f), (r - 0.0075f, 0.004f));
            p.Box(gold, 0.012f, 0.02f, 0.063f, 0.04f, 0.044f, 0.006f, 0.002f);
            p.Box(a, 0.012f, 0.02f, 0.0665f, 0.022f, 0.026f, 0.004f, 0.001f);
        }

        static void Wallets(Pen p)
        {
            Material[] c = { leather, black, red, brown };
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, i * 9 - 12, 0);
                p.Box(c[i], (i % 2) * 0.012f, 0.014f + i * 0.026f, 0, 0.19f, 0.025f, 0.12f, 0.009f, q);
                p.Box(gold, (i % 2) * 0.012f, 0.014f + i * 0.026f, 0, 0.03f, 0.012f, 0.124f, 0.002f, q);
            }
        }

        // ucu kalkık yemeni
        static void Slippers(Pen p)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * 0.05f;
                p.Turn(brown, p.M(x, 0, 0.005f, null, new Vector3(0.36f, 1, 1)), 16, (0f, 0f), (0.1f, 0f), (0.102f, 0.01f), (0f, 0.011f));
                p.Turn(red, p.M(x, 0.008f, 0.034f, null, new Vector3(0.5f, 1, 1)), 14, (0.07f, 0f), (0.066f, 0.02f), (0.045f, 0.04f), (0f, 0.048f));
                p.Line(red, 0.016f, 6, false, 0.003f, new Vector3(x, 0.016f, 0.09f), new Vector3(x, 0.024f, 0.112f), new Vector3(x, 0.044f, 0.12f), new Vector3(x, 0.058f, 0.108f));
                p.Bead(gold, new Vector3(x, 0.062f, 0.104f), 0.008f);
                p.Tube(red, 0.007f, 5, false, new Vector3(x - 0.032f, 0.02f, 0.01f), new Vector3(x - 0.031f, 0.026f, -0.05f), new Vector3(x - 0.016f, 0.03f, -0.086f), new Vector3(x + 0.016f, 0.03f, -0.086f), new Vector3(x + 0.031f, 0.026f, -0.05f), new Vector3(x + 0.032f, 0.02f, 0.01f));
                p.Gem(gold, new Vector3(x, 0.057f, 0.034f), 0.013f);
            }
        }

        // ------------------------------------------------------------------ Aktar, lokumcu

        static void SpiceBowl(Pen p, Material a)
        {
            p.Lathe(copper, 0, 0, 0, 18, (0f, 0f), (0.07f, 0f), (0.074f, 0.01f), (0.12f, 0.03f), (0.15f, 0.062f), (0.157f, 0.066f), (0.157f, 0.074f), (0.143f, 0.07f));
            p.Lathe(a, 0, 0.066f, 0, 18, (0.145f, 0f), (0.118f, 0.03f), (0.075f, 0.076f), (0.032f, 0.116f), (0.01f, 0.13f), (0f, 0.132f));
            var tilt = Quaternion.Euler(-38, 25, 0);
            p.Turn(gold, p.M(0.055f, 0.125f, 0.055f, tilt), 10, (0f, -0.012f), (0.02f, -0.006f), (0.026f, 0.012f), (0.022f, 0.012f), (0f, -0.004f));
            p.Line(walnut, 0.005f, 5, false, 0.008f, new Vector3(0.062f, 0.128f, 0.072f), new Vector3(0.098f, 0.168f, 0.118f));
        }

        static void SpiceSack(Pen p, Material a)
        {
            p.Lathe(cream, 0, 0, 0, 16, (0f, 0f), (0.1f, 0f), (0.128f, 0.03f), (0.132f, 0.08f), (0.12f, 0.14f), (0.116f, 0.165f));
            p.Lathe(cream, 0, 0.16f, 0, 16, (0.112f, 0f), (0.13f, -0.008f), (0.14f, 0.004f), (0.136f, 0.018f), (0.12f, 0.022f), (0.108f, 0.012f));
            p.Lathe(a, 0, 0.17f, 0, 16, (0.114f, 0f), (0.09f, 0.032f), (0.05f, 0.066f), (0.016f, 0.084f), (0f, 0.086f));
            Face f = p.Front(0, 0.085f, 0.131f);
            OrnamentMesh.Diamond(p.m, a, f, 0, 0, 0.034f, 0.034f, 0.003f);
            OrnamentMesh.Diamond(p.m, cream, f, 0, 0, 0.02f, 0.02f, 0.005f);
        }

        static void Cinnamon(Pen p)
        {
            for (int i = 0; i < 9; i++)
            {
                int lv = i < 4 ? 0 : i < 7 ? 1 : 2;
                float x = lv == 0 ? (i - 1.5f) * 0.03f : lv == 1 ? (i - 5) * 0.03f : (i - 7.5f) * 0.03f;
                p.Turn(brown, p.M(x, 0.015f + lv * 0.026f, -0.1f + (i % 3) * 0.008f, Quaternion.Euler(90, 0, 0)), 9, (0.007f, 0f), (0.0148f, 0f), (0.0148f, 0.19f), (0.007f, 0.19f), (0.006f, 0.17f), (0f, 0.17f));
            }
            p.Tube(red, 0.005f, 5, true, new Vector3(-0.064f, 0.008f, 0), new Vector3(-0.05f, 0.045f, 0), new Vector3(-0.024f, 0.084f, 0), new Vector3(0.024f, 0.084f, 0), new Vector3(0.05f, 0.045f, 0), new Vector3(0.064f, 0.008f, 0), new Vector3(0, 0.002f, 0));
            p.Bead(red, new Vector3(0, 0.088f, 0.004f), 0.011f);
        }

        static void Mortar(Pen p)
        {
            p.Lathe(gold, 0, 0, 0, 16, (0f, 0f), (0.066f, 0f), (0.066f, 0.014f), (0.042f, 0.03f), (0.05f, 0.05f), (0.074f, 0.11f), (0.084f, 0.14f), (0.09f, 0.142f), (0.09f, 0.154f), (0.076f, 0.15f), (0.05f, 0.07f), (0f, 0.06f));
            p.Lathe(copper, 0, 0, 0, 16, (0.064f, 0.088f), (0.071f, 0.09f), (0.074f, 0.1f), (0.071f, 0.104f));
            p.Turn(gold, p.M(-0.012f, 0.07f, 0, Quaternion.Euler(0, 0, -20)), 10, (0f, 0f), (0.02f, 0.008f), (0.017f, 0.03f), (0.009f, 0.05f), (0.01f, 0.15f), (0.018f, 0.168f), (0.014f, 0.184f), (0f, 0.19f));
        }

        static void Cube(Pen p, Material a, float x, float y, float z, float s, float yaw = 0f)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            Vector3 V(float i, float j, float k) => new Vector3(x, y, z) + q * new Vector3(i * s, j * s, k * s);
            p.Quad(white, Vector3.up, V(-0.5f, 1, -0.5f), V(0.5f, 1, -0.5f), V(0.5f, 1, 0.5f), V(-0.5f, 1, 0.5f));   // pudra şekerli üst
            p.Quad(a, q * Vector3.forward, V(-0.5f, 0, 0.5f), V(0.5f, 0, 0.5f), V(0.5f, 1, 0.5f), V(-0.5f, 1, 0.5f));
            p.Quad(a, q * Vector3.back, V(-0.5f, 0, -0.5f), V(0.5f, 0, -0.5f), V(0.5f, 1, -0.5f), V(-0.5f, 1, -0.5f));
            p.Quad(a, q * Vector3.right, V(0.5f, 0, -0.5f), V(0.5f, 0, 0.5f), V(0.5f, 1, 0.5f), V(0.5f, 1, -0.5f));
            p.Quad(a, q * Vector3.left, V(-0.5f, 0, -0.5f), V(-0.5f, 0, 0.5f), V(-0.5f, 1, 0.5f), V(-0.5f, 1, -0.5f));
        }

        static void LokumTray(Pen p, Material a, Material b)
        {
            p.Lathe(gold, 0, 0, 0, 20, (0f, 0f), (0.11f, 0f), (0.15f, 0.014f), (0.157f, 0.024f), (0.148f, 0.022f), (0.12f, 0.01f), (0f, 0.01f));
            for (int l = 0; l < 4; l++)
                for (int i = 0; i < 4 - l; i++)
                    for (int k = 0; k < 4 - l; k++)
                        Cube(p, (i + k + l) % 3 == 0 ? b : a, (i - (3 - l) / 2f) * 0.046f, 0.01f + l * 0.038f, (k - (3 - l) / 2f) * 0.046f, 0.038f, ((i * 7 + k * 5 + l * 3) % 5 - 2) * 4f);
        }

        static void TierStand(Pen p)
        {
            p.Lathe(gold, 0, 0, 0, 20, (0f, 0f), (0.07f, 0f), (0.066f, 0.012f), (0.018f, 0.03f), (0.016f, 0.05f), (0.12f, 0.056f), (0.165f, 0.062f), (0.17f, 0.074f), (0.16f, 0.068f), (0.014f, 0.066f), (0.012f, 0.18f), (0.02f, 0.2f), (0.09f, 0.206f), (0.112f, 0.212f), (0.116f, 0.222f), (0.108f, 0.217f), (0.012f, 0.215f), (0.009f, 0.32f), (0.02f, 0.335f), (0.014f, 0.35f), (0f, 0.365f));
            Material[] c = { pink, mint, yellow, white };
            for (int i = 0; i < 12; i++) { float a = Mathf.PI * 2 * i / 12; Cube(p, c[i % 4], Mathf.Cos(a) * 0.125f, 0.068f, Mathf.Sin(a) * 0.125f, 0.042f, -a * Mathf.Rad2Deg); }
            for (int i = 0; i < 9; i++) { float a = Mathf.PI * 2 * i / 9 + 0.2f; Cube(p, c[(i + 1) % 4], Mathf.Cos(a) * 0.08f, i % 2 == 0 ? 0.068f : 0.07f, Mathf.Sin(a) * 0.08f, 0.04f, -a * Mathf.Rad2Deg); }
            for (int i = 0; i < 8; i++) { float a = Mathf.PI * 2 * i / 8; Cube(p, c[(i + 2) % 4], Mathf.Cos(a) * 0.072f, 0.216f, Mathf.Sin(a) * 0.072f, 0.038f, -a * Mathf.Rad2Deg); }
            for (int i = 0; i < 4; i++) { float a = Mathf.PI * 2 * i / 4 + 0.4f; Cube(p, c[i], Mathf.Cos(a) * 0.045f, 0.254f, Mathf.Sin(a) * 0.045f, 0.036f, -a * Mathf.Rad2Deg); }
        }

        static void LokumBox(Pen p)
        {
            p.Box(red, 0, 0.018f, 0.02f, 0.29f, 0.036f, 0.19f, 0.004f);
            p.Box(gold, 0, 0.034f, 0.02f, 0.3f, 0.008f, 0.2f, 0.002f);
            Material[] c = { pink, mint, yellow };
            for (int i = 0; i < 5; i++)
                for (int k = 0; k < 3; k++) Cube(p, c[k], -0.104f + i * 0.052f, 0.036f, -0.036f + k * 0.055f, 0.038f);
            var q = Quaternion.Euler(-18, 0, 0);
            p.Box(red, 0, 0.12f, -0.112f, 0.29f, 0.19f, 0.014f, 0.004f, q);
            p.Box(cream, 0, 0.12f, -0.103f, 0.26f, 0.16f, 0.006f, 0.002f, q);
            var f = new Face(p.P(0, 0.12f, -0.099f), p.q * Vector3.right, p.q * q * Vector3.forward) { u = p.q * q * Vector3.up };
            OrnamentMesh.Star(p.m, gold, red, f, 0, 0, 0.045f, 0.002f);
        }

        // ------------------------------------------------------------------ Seramik, bakır, antika

        // ayaklı sehpada duran, sokağa bakan tabak
        static void Plate(Pen p, Material body, Material a, Material b, Material c)
        {
            foreach (float s in new[] { -1f, 1f }) p.Tube(walnut, 0.008f, 5, false, new Vector3(s * 0.07f, 0.035f, 0.07f), new Vector3(s * 0.07f, 0.008f, 0.055f), new Vector3(s * 0.06f, 0.008f, -0.07f), new Vector3(s * 0.02f, 0.2f, -0.05f));
            var q = Quaternion.Euler(-16, 0, 0);
            Vector3 c0 = new Vector3(0, 0.17f, 0.005f);
            Matrix4x4 m = p.M(c0.x, c0.y, c0.z, q * Quaternion.Euler(90, 0, 0));
            p.Turn(body, m, 24, (0f, -0.012f), (0.09f, -0.01f), (0.15f, 0.014f), (0.15f, 0.02f), (0.1f, 0.004f), (0f, 0.002f));
            p.Turn(a, m, 24, (0.15f, 0.012f), (0.155f, 0.018f), (0.15f, 0.0235f), (0.134f, 0.0165f));
            p.Turn(b, m, 24, (0.106f, 0.0085f), (0.098f, 0.0055f));
            var f = new Face(p.P(c0.x, c0.y, c0.z), p.q * Vector3.right, p.q * q * Vector3.forward);
            Vector3 up = p.q * q * Vector3.up;
            for (int i = 0; i < 8; i++)
            {
                float ang = Mathf.PI * 2 * i / 8;
                Vector3 d = f.r * Mathf.Sin(ang) + up * Mathf.Cos(ang), t = f.r * Mathf.Cos(ang) - up * Mathf.Sin(ang);
                Vector3 o = f.o + f.n * 0.0055f;
                p.m.Poly(i % 2 == 0 ? a : c, f.n, o + d * 0.034f, o + d * 0.06f + t * 0.015f, o + d * 0.092f, o + d * 0.06f - t * 0.015f);
                o = f.o + f.n * 0.0155f;
                p.m.Poly(c, f.n, o + d * 0.113f, o + d * 0.1225f + t * 0.011f + f.n * 0.003f, o + d * 0.132f + f.n * 0.005f, o + d * 0.1225f - t * 0.011f + f.n * 0.003f);
            }
            f.u = up;
            OrnamentMesh.Star(p.m, b, c, f, 0, 0, 0.03f, 0.005f);
        }

        static void Vase(Pen p, Material body, Material a, Material b)
        {
            p.Lathe(a, 0, 0, 0, 18, (0f, 0f), (0.05f, 0f), (0.052f, 0.012f), (0.042f, 0.022f), (0.058f, 0.05f));
            p.Lathe(body, 0, 0, 0, 18, (0.058f, 0.05f), (0.09f, 0.1f), (0.1f, 0.145f), (0.094f, 0.185f), (0.066f, 0.222f));
            p.Lathe(a, 0, 0, 0, 18, (0.066f, 0.222f), (0.042f, 0.244f), (0.034f, 0.27f), (0.036f, 0.3f), (0.054f, 0.33f), (0.06f, 0.334f), (0.056f, 0.338f), (0.03f, 0.3f), (0f, 0.28f));
            p.Lathe(gold, 0, 0.226f, 0, 18, (0.062f, -0.004f), (0.067f, 0f), (0.06f, 0.006f));
            for (int i = 0; i < 8; i++)
            {
                float ang = 45f * i;
                var d = Quaternion.Euler(0, ang, 0);
                var f = new Face(p.P(0, 0.145f, 0) + p.q * d * Vector3.forward * 0.0995f, p.q * d * Vector3.right, p.q * d * Vector3.forward);
                if (i % 2 == 0)   // lale
                {
                    OrnamentMesh.Diamond(p.m, b, f, 0, 0.006f, 0.016f, 0.026f, 0.004f);
                    OrnamentMesh.Diamond(p.m, a, f, 0, -0.026f, 0.008f, 0.014f, 0.004f);
                }
                else OrnamentMesh.Diamond(p.m, a, f, 0, 0, 0.012f, 0.012f, 0.004f);
            }
        }

        static void Jug(Pen p, Material body, Material band, Material trim)
        {
            p.Lathe(body, 0, 0, 0, 18, (0f, 0f), (0.052f, 0f), (0.054f, 0.01f), (0.036f, 0.024f), (0.07f, 0.06f), (0.088f, 0.105f), (0.078f, 0.15f), (0.042f, 0.19f), (0.028f, 0.225f), (0.028f, 0.262f), (0.044f, 0.284f), (0.038f, 0.29f));
            p.Lathe(band, 0, 0, 0, 18, (0.0865f, 0.095f), (0.0905f, 0.1f), (0.0905f, 0.112f), (0.086f, 0.118f));
            p.Lathe(band, 0, 0, 0, 18, (0.036f, 0.2f), (0.04f, 0.204f), (0.034f, 0.214f));
            p.Lathe(body, 0, 0.286f, 0, 14, (0.042f, 0f), (0.034f, 0.018f), (0.01f, 0.028f));
            p.Lathe(trim, 0, 0.312f, 0, 10, (0.008f, 0f), (0.014f, 0.012f), (0.006f, 0.022f), (0f, 0.03f));
            p.Line(body, 0.017f, 7, false, 0.008f, new Vector3(0.07f, 0.1f, 0), new Vector3(0.102f, 0.13f, 0), new Vector3(0.112f, 0.18f, 0), new Vector3(0.126f, 0.222f, 0), new Vector3(0.144f, 0.236f, 0));
            p.Tube(trim, 0.0075f, 6, false, new Vector3(-0.034f, 0.255f, 0), new Vector3(-0.08f, 0.27f, 0), new Vector3(-0.115f, 0.23f, 0), new Vector3(-0.118f, 0.17f, 0), new Vector3(-0.08f, 0.12f, 0));
        }

        static void Bowls(Pen p, Material body, Material rim)
        {
            for (int i = 0; i < 4; i++)
            {
                float y = i * 0.026f;
                p.Lathe(i % 2 == 0 ? body : rim, 0, y, 0, 18, (0f, 0f), (0.05f, 0f), (0.05f, 0.008f), (0.092f, 0.026f), (0.116f, 0.056f), (0.11f, 0.056f), (0.08f, 0.028f), (0f, 0.016f));
                p.Lathe(i % 2 == 0 ? rim : body, 0, y, 0, 18, (0.1145f, 0.05f), (0.12f, 0.055f), (0.116f, 0.06f), (0.108f, 0.056f));
            }
        }

        // eğik duran çini karo
        static void Tile(Pen p, Material a, Material b)
        {
            var q = Quaternion.Euler(-34, 0, 0);
            p.Box(walnut, 0, 0.01f, -0.02f, 0.24f, 0.02f, 0.16f, 0.005f);
            p.Box(walnut, 0, 0.026f, 0.055f, 0.24f, 0.02f, 0.014f, 0.003f);
            p.Box(white, 0, 0.112f, -0.004f, 0.21f, 0.21f, 0.014f, 0.003f, q);
            p.Box(walnut, 0, 0.07f, -0.07f, 0.02f, 0.11f, 0.02f, 0.004f, Quaternion.Euler(12, 0, 0));
            var f = new Face(p.P(0, 0.112f, -0.004f), p.q * Vector3.right, p.q * q * Vector3.forward) { u = p.q * q * Vector3.up };
            OrnamentMesh.Star(p.m, a, b, f, 0, 0, 0.066f, 0.008f);
            foreach (float x in new[] { -1f, 1f })
                foreach (float y in new[] { -1f, 1f })
                {
                    OrnamentMesh.Diamond(p.m, b, f, x * 0.072f, y * 0.072f, 0.02f, 0.02f, 0.0085f);
                    OrnamentMesh.Diamond(p.m, a, f, x * 0.072f, y * 0.072f, 0.009f, 0.009f, 0.0095f);
                }
            foreach (float s in new[] { -1f, 1f }) { OrnamentMesh.Diamond(p.m, b, f, s * 0.086f, 0, 0.01f, 0.026f, 0.0085f); OrnamentMesh.Diamond(p.m, b, f, 0, s * 0.086f, 0.026f, 0.01f, 0.0085f); }
        }

        static void TeaTray(Pen p, Material metal)
        {
            p.Lathe(metal, 0, 0, 0, 20, (0f, 0f), (0.125f, 0f), (0.146f, 0.014f), (0.15f, 0.012f), (0.15f, 0.018f), (0.142f, 0.02f), (0.122f, 0.007f), (0f, 0.007f));
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * 2 * i / 4 + 0.6f, x = Mathf.Cos(a) * 0.078f, z = Mathf.Sin(a) * 0.078f;
                p.Lathe(white, x, 0.007f, z, 14, (0f, 0f), (0.02f, 0f), (0.036f, 0.007f), (0.034f, 0.009f), (0f, 0.005f));
                p.Lathe(red, x, 0.013f, z, 12, (0f, 0f), (0.014f, 0.002f), (0.018f, 0.014f), (0.0135f, 0.03f), (0.017f, 0.046f), (0f, 0.046f));   // ince belli çay
                p.Lathe(gold, x, 0.013f, z, 12, (0.0165f, 0.045f), (0.0195f, 0.053f), (0.0165f, 0.053f), (0.0155f, 0.046f));
            }
            p.Lathe(metal, 0, 0.007f, 0, 12, (0f, 0f), (0.022f, 0f), (0.03f, 0.016f), (0.03f, 0.028f), (0.026f, 0.028f), (0.02f, 0.014f));
            for (int i = 0; i < 4; i++) Cube(p, white, (i % 2 - 0.5f) * 0.02f, 0.024f, (i / 2 - 0.5f) * 0.02f, 0.015f, i * 20);
        }

        static void CoffeePots(Pen p)
        {
            p.Box(walnut, 0, 0.01f, 0, 0.35f, 0.02f, 0.14f, 0.005f);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.115f + i * 0.11f, k = 1.15f - i * 0.18f;
                Matrix4x4 m = p.M(x, 0.02f, 0, null, Vector3.one * k);
                p.Turn(copper, m, 14, (0f, 0f), (0.042f, 0f), (0.046f, 0.01f), (0.04f, 0.05f), (0.028f, 0.076f), (0.028f, 0.084f), (0.038f, 0.1f), (0.034f, 0.1f), (0.024f, 0.084f), (0f, 0.07f));
                p.Turn(gold, m, 14, (0.0275f, 0.074f), (0.0315f, 0.078f), (0.0315f, 0.083f), (0.0275f, 0.087f));
                p.Line(gold, 0.0055f, 5, false, 0.008f, new Vector3(x + 0.016f * k, 0.02f + 0.088f * k, 0.026f * k), new Vector3(x + 0.04f * k, 0.02f + 0.115f * k, 0.07f * k), new Vector3(x + 0.06f * k, 0.02f + 0.13f * k, 0.12f * k));
            }
        }

        static void Samovar(Pen p, Material metal)
        {
            foreach (float a in new[] { 45f, 135f, 225f, 315f }) { float x = Mathf.Cos(a * Mathf.Deg2Rad) * 0.062f, z = Mathf.Sin(a * Mathf.Deg2Rad) * 0.062f; p.Bead(gold, new Vector3(x, 0.013f, z), 0.014f); }
            p.Lathe(metal, 0, 0.02f, 0, 18, (0f, 0f), (0.085f, 0f), (0.085f, 0.014f), (0.046f, 0.03f), (0.046f, 0.05f), (0.078f, 0.085f), (0.1f, 0.14f), (0.104f, 0.18f), (0.092f, 0.215f), (0.06f, 0.232f), (0.034f, 0.24f), (0.034f, 0.262f), (0.052f, 0.272f), (0.052f, 0.28f), (0f, 0.28f));
            p.Lathe(gold, 0, 0.02f, 0, 18, (0.102f, 0.172f), (0.108f, 0.178f), (0.108f, 0.186f), (0.101f, 0.192f));
            p.Lathe(white, 0, 0.3f, 0, 14, (0f, 0f), (0.026f, 0f), (0.042f, 0.024f), (0.038f, 0.05f), (0.02f, 0.06f), (0.006f, 0.064f), (0.01f, 0.072f), (0f, 0.08f));   // üstünde çaydanlık
            p.Line(white, 0.008f, 5, false, 0.004f, new Vector3(0.036f, 0.322f, 0), new Vector3(0.058f, 0.335f, 0), new Vector3(0.068f, 0.352f, 0));
            foreach (float s in new[] { -1f, 1f })
                p.Tube(gold, 0.007f, 5, false, new Vector3(s * 0.098f, 0.21f, 0), new Vector3(s * 0.135f, 0.215f, 0), new Vector3(s * 0.14f, 0.175f, 0), new Vector3(s * 0.102f, 0.165f, 0));
            p.Line(gold, 0.011f, 6, false, 0.008f, new Vector3(0, 0.1f, 0.07f), new Vector3(0, 0.1f, 0.12f), new Vector3(0, 0.082f, 0.13f));
            p.Box(gold, 0, 0.125f, 0.112f, 0.04f, 0.008f, 0.01f, 0.002f);
            p.Tube(gold, 0.004f, 4, false, new Vector3(0, 0.102f, 0.112f), new Vector3(0, 0.125f, 0.112f));
        }

        static void Candlestick(Pen p, Material metal)
        {
            p.Lathe(metal, 0, 0, 0, 14, (0f, 0f), (0.06f, 0f), (0.058f, 0.01f), (0.024f, 0.024f), (0.014f, 0.04f), (0.024f, 0.056f), (0.012f, 0.072f), (0.01f, 0.16f));
            p.Tube(metal, 0.0065f, 6, false, new Vector3(-0.08f, 0.2f, 0), new Vector3(-0.078f, 0.172f, 0), new Vector3(-0.045f, 0.145f, 0), new Vector3(0, 0.15f, 0), new Vector3(0.045f, 0.145f, 0), new Vector3(0.078f, 0.172f, 0), new Vector3(0.08f, 0.2f, 0));
            for (int i = -1; i <= 1; i++)
            {
                float x = i * 0.08f, y = i == 0 ? 0.22f : 0.2f;
                if (i == 0) p.Lathe(metal, 0, 0.155f, 0, 10, (0.01f, 0f), (0.015f, 0.02f), (0.009f, 0.066f));
                p.Lathe(metal, x, y, 0, 12, (0.006f, 0f), (0.024f, 0.008f), (0.026f, 0.014f), (0.013f, 0.012f), (0.013f, 0.022f));
                p.Lathe(cream, x, y + 0.014f, 0, 10, (0.0105f, 0f), (0.0105f, 0.09f), (0f, 0.093f));
                p.Lathe(amber, x, y + 0.107f, 0, 8, (0f, 0f), (0.0065f, 0.009f), (0f, 0.028f));
            }
        }

        static void Gramophone(Pen p)
        {
            p.Box(walnut, 0, 0.05f, 0, 0.22f, 0.1f, 0.2f, 0.01f);
            p.Box(gold, 0, 0.016f, 0, 0.228f, 0.01f, 0.208f, 0.003f);
            p.Box(gold, 0, 0.09f, 0, 0.226f, 0.008f, 0.206f, 0.002f);
            p.Lathe(black, 0, 0.1f, 0.005f, 20, (0.088f, 0f), (0.088f, 0.008f), (0.034f, 0.009f), (0f, 0.009f));
            p.Lathe(red, 0, 0.1085f, 0.005f, 14, (0.03f, 0f), (0.03f, 0.002f), (0f, 0.002f));
            p.Lathe(gold, 0, 0.11f, 0.005f, 8, (0.005f, 0f), (0f, 0.012f));
            OrnamentMesh.Star(p.m, gold, red, p.Front(0, 0.052f, 0.101f), 0, 0, 0.022f, 0.001f);
            // kol ve boru
            p.Line(gold, 0.007f, 6, false, 0.015f, new Vector3(0.05f, 0.115f, 0.03f), new Vector3(0.08f, 0.135f, -0.03f), new Vector3(0.075f, 0.16f, -0.085f), new Vector3(0.05f, 0.2f, -0.1f), new Vector3(0.02f, 0.235f, -0.08f));
            p.Turn(gold, p.M(0.022f, 0.232f, -0.084f, Quaternion.LookRotation(Vector3.right, new Vector3(-0.35f, 0.42f, 0.84f).normalized)), 18,
                (0.013f, 0f), (0.018f, 0.04f), (0.03f, 0.085f), (0.055f, 0.125f), (0.095f, 0.152f), (0.125f, 0.158f), (0.122f, 0.162f), (0.092f, 0.157f), (0.052f, 0.13f), (0.027f, 0.09f), (0f, 0.05f));
            p.Tube(gold, 0.005f, 5, false, new Vector3(0.11f, 0.05f, 0), new Vector3(0.14f, 0.05f, 0), new Vector3(0.14f, 0.02f, 0.01f), new Vector3(0.162f, 0.02f, 0.01f));
        }

        static void Clock(Pen p)
        {
            p.Box(walnut, 0, 0.012f, 0, 0.24f, 0.024f, 0.12f, 0.006f);
            p.Box(walnut, 0, 0.11f, 0, 0.19f, 0.18f, 0.09f, 0.008f);
            p.Turn(walnut, p.M(0, 0.2f, -0.045f, Quaternion.Euler(90, 0, 0)), 24, (0f, 0f), (0.095f, 0f), (0.095f, 0.09f), (0f, 0.09f));
            foreach (float s in new[] { -1f, 1f }) { p.Lathe(gold, s * 0.1f, 0.024f, 0.035f, 10, (0.012f, 0f), (0.008f, 0.014f), (0.008f, 0.15f), (0.012f, 0.165f), (0f, 0.185f)); }
            Matrix4x4 m = p.M(0, 0.195f, 0.045f, Quaternion.Euler(90, 0, 0));
            p.Turn(gold, m, 20, (0.072f, 0f), (0.076f, 0.004f), (0.072f, 0.01f), (0.062f, 0.006f));
            p.Turn(cream, m, 20, (0.064f, 0.005f), (0f, 0.005f));
            Face f = p.Front(0, 0.195f, 0.051f);
            for (int i = 0; i < 12; i++) { float a = Mathf.PI * i / 6; OrnamentMesh.Diamond(p.m, black, f, Mathf.Sin(a) * 0.05f, Mathf.Cos(a) * 0.05f, 0.004f, 0.004f + (i % 3 == 0 ? 0.004f : 0), 0.001f); }
            p.Tube(black, 0.0028f, 4, false, new Vector3(0, 0.195f, 0.054f), new Vector3(-0.026f, 0.212f, 0.054f));
            p.Tube(black, 0.0022f, 4, false, new Vector3(0, 0.195f, 0.054f), new Vector3(0.022f, 0.232f, 0.054f));
            p.Lathe(gold, 0, 0.293f, 0, 10, (0.02f, 0f), (0.008f, 0.012f), (0.016f, 0.026f), (0f, 0.05f));
            OrnamentMesh.Diamond(p.m, gold, p.Front(0, 0.072f, 0.0455f), 0, 0, 0.05f, 0.022f, 0.001f);
            OrnamentMesh.Diamond(p.m, velvet, p.Front(0, 0.072f, 0.0455f), 0, 0, 0.036f, 0.015f, 0.002f);
        }

        static void MagicLamp(Pen p)
        {
            p.Box(velvet, 0, 0.014f, 0, 0.26f, 0.028f, 0.17f, 0.012f);
            var flat = new Vector3(1, 1, 0.72f);
            p.Turn(gold, p.M(0, 0.027f, 0, null, flat), 16, (0f, 0f), (0.046f, 0f), (0.04f, 0.012f), (0.022f, 0.022f), (0.06f, 0.042f), (0.076f, 0.064f), (0.062f, 0.086f), (0.034f, 0.096f), (0.036f, 0.102f), (0.018f, 0.122f), (0.007f, 0.128f), (0.013f, 0.14f), (0f, 0.154f));
            p.Line(gold, 0.027f, 7, false, 0.01f, new Vector3(0.05f, 0.086f, 0), new Vector3(0.095f, 0.09f, 0), new Vector3(0.13f, 0.11f, 0), new Vector3(0.148f, 0.128f, 0));
            p.Tube(gold, 0.0065f, 6, false, new Vector3(-0.06f, 0.1f, 0), new Vector3(-0.1f, 0.128f, 0), new Vector3(-0.134f, 0.108f, 0), new Vector3(-0.12f, 0.076f, 0), new Vector3(-0.07f, 0.074f, 0));
            p.Gem(red, new Vector3(0, 0.09f, 0.058f), 0.012f);
            foreach (float s in new[] { -0.032f, 0.032f }) p.Gem(teal, new Vector3(s, 0.09f, 0.05f), 0.009f);
        }

        static void Books(Pen p)
        {
            Material[] c = { velvet, navy, green };
            for (int i = 0; i < 3; i++)
            {
                var q = Quaternion.Euler(0, i * 11 - 8, 0);
                float y = 0.022f + i * 0.044f, w = 0.23f - i * 0.02f, d = 0.17f - i * 0.012f;
                p.Box(cream, 0, y, 0, w - 0.012f, 0.032f, d - 0.012f, 0.002f, q);
                p.Box(c[i], 0, y + 0.019f, 0, w, 0.006f, d, 0.002f, q);
                p.Box(c[i], 0, y - 0.019f, 0, w, 0.006f, d, 0.002f, q);
                Vector3 back = q * new Vector3(0, 0, d / 2 - 0.002f);
                p.Box(c[i], back.x, y, back.z, w, 0.042f, 0.008f, 0.003f, q);
                foreach (float s in new[] { -0.3f, 0.3f }) { Vector3 b = q * new Vector3(s * w, 0, d / 2 + 0.002f); p.Box(gold, b.x, y, b.z, 0.01f, 0.043f, 0.004f, 0.001f, q); }
            }
            // üstte gözlük
            foreach (float s in new[] { -1f, 1f }) p.Tube(gold, 0.0025f, 4, true, Circle(s * 0.026f, 0.137f, 0.02f, 0.02f, 0.018f, 12, true));
            p.Tube(gold, 0.0025f, 4, false, new Vector3(-0.006f, 0.137f, 0.02f), new Vector3(0.006f, 0.137f, 0.02f));
            foreach (float s in new[] { -1f, 1f }) p.Tube(gold, 0.002f, 4, false, new Vector3(s * 0.046f, 0.137f, 0.02f), new Vector3(s * 0.04f, 0.137f, -0.045f));
        }
    }
}
