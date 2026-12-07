using System;
using System.Collections.Generic;
using UnityEngine;
using static GrandBazaar.EditorTools.PropMesh;
using Object = UnityEngine.Object;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Vitrin arkasındaki odaların malları ve dolabı (WorldBuilder.Interiors çeker, oyunda sadece görüntüsü vardır):
    /// raflarda tezgâhlardakiyle aynı parçalar, arka duvarda ahşap bölmeler ve altın kenarlı kemerler, arkada süslü tezgâh.
    /// Odanın ortasına serbest duran eşya konmaz: görüntü oda duvarlarına yansıtıldığı için yandan bakınca uzar.
    /// </summary>
    public static partial class CounterGoodsBuilder
    {
        public static void Room(int k, float hw, float hh, float L, float[] shelfY, Transform root, Vector3 origin, List<Object> temps)
        {
            LoadMaterials();
            var rng = new System.Random(500 + k * 10 + Mathf.RoundToInt(hw * 10));
            var p = new PropMesh();
            Item[][] stock = RoomStock(k);
            int bays = Mathf.Max(2, Mathf.RoundToInt((2 * hw - 0.72f) / 1.2f));
            float x0 = -hw + 0.36f, bay = (2 * hw - 0.72f) / bays;

            for (int r = 0; r < shelfY.Length; r++)
            {
                Item[] items = stock[r];
                int next = rng.Next(items.Length);
                for (int b = 0; b < bays; b++)
                    Shelf(p, items, bay - 0.12f, new Vector3(x0 + (b + 0.5f) * bay, shelfY[r] + 0.026f, -L + 0.19f), Quaternion.identity, ref next, rng);
                if (k == 3) continue;   // kumaşçının yan duvarında boy boy kumaşlar var
                foreach (float s in new[] { -1f, 1f })
                    Shelf(p, items, L - 1.1f, new Vector3(s * (hw - 0.17f), shelfY[r] + 0.026f, -L / 2 - 0.25f), Quaternion.LookRotation(Vector3.left * s), ref next, rng);
            }

            // arka duvar dolabı: dikmeler, üstte kemerler
            float top = hh - 0.02f, foot = -hh + 0.7f, zf = -L + 0.37f;
            for (int b = 0; b <= bays; b++)
            {
                float x = x0 + b * bay;
                p.Box(walnut, new Vector3(x, (top + foot) / 2, -L + 0.19f), new Vector3(0.06f, top - foot, 0.37f), null, 0.006f);
                p.Box(gold, new Vector3(x, (top + foot) / 2, zf + 0.008f), new Vector3(0.014f, top - foot, 0.008f), null, 0.002f);
            }
            if (k != 3)
            {
                var f = new Face(new Vector3(0, 0, zf), Vector3.right, Vector3.forward);
                for (int b = 0; b < bays; b++)
                {
                    float cx = x0 + (b + 0.5f) * bay, half = bay / 2 - 0.03f;
                    List<Vector2> arch = OrnamentMesh.Arch(cx, half, 0.82f, 0.82f, 1.03f);
                    for (int i = 0; i + 1 < arch.Count; i++)
                        p.Poly(walnut, Vector3.forward, f.P(arch[i].x, arch[i].y), f.P(arch[i + 1].x, arch[i + 1].y), f.P(arch[i + 1].x, top), f.P(arch[i].x, top));
                    OrnamentMesh.Line(p, gold, f, arch, 0.006f, 0.009f, false);
                    foreach (float s in new[] { -1f, 1f }) OrnamentMesh.Diamond(p, cream, f, cx + s * (half - 0.09f), 1.0f, 0.03f, 0.04f, 0.004f);
                }
            }

            // arkadaki tezgâh: sokaktakilerle aynı süsler, kadife örtü, birkaç mal
            const float D = 0.4f;
            float w = Mathf.Min(1.07f * hw, 4f), h = 0.84f, zc = -L + 0.63f;   // arka duvara yakın: yandan bakınca dibi kırık görünmesin
            w = Mathf.Max(1.5f, Mathf.Round(w * 2) / 2);
            p.Box(walnut, new Vector3(0, -hh + h / 2, zc), new Vector3(w, h, D), null, 0.008f);
            p.Box(walnut, new Vector3(0, -hh + h + 0.02f, zc), new Vector3(w + 0.1f, 0.04f, D + 0.08f), null, 0.01f);
            p.Box(gold, new Vector3(0, -hh + h + 0.02f, zc + D / 2 + 0.042f), new Vector3(w + 0.08f, 0.014f, 0.008f), null, 0.002f);
            p.Box(k == 0 ? navy : velvet, new Vector3(0, -hh + h + 0.043f, zc), new Vector3(w - 0.06f, 0.008f, D - 0.04f), null, 0.002f);
            int first = rng.Next(stock[1].Length);
            Shelf(p, stock[3], w - 0.2f, new Vector3(0, -hh + h + 0.048f, zc), Quaternion.identity, ref first, rng);

            Add(p, "OdaMallari", origin, root, temps);
            var trim = new PropMesh();
            CounterTrimBuilder.Dress(trim, new Vector3(w, h, D));
            Add(trim, "OdaTezgahSusu", origin + new Vector3(0, -hh, zc), root, temps);
        }

        static void Add(PropMesh p, string name, Vector3 at, Transform root, List<Object> temps)
        {
            var meshes = new List<Mesh>();
            p.Make(name, root, meshes).transform.position = at;
            temps.AddRange(meshes);
        }

        static void Shelf(PropMesh p, Item[] items, float width, Vector3 at, Quaternion face, ref int next, System.Random rng)
        {
            const float gap = 0.05f;
            float sum = 0f;
            var row = new List<Item>();
            while (true)
            {
                Item it = items[next % items.Length];
                if (sum + it.width + gap * row.Count > width) break;
                row.Add(it);
                sum += it.width;
                next++;
            }
            if (row.Count == 0) { next++; return; }
            float space = (width - sum) / row.Count, x = -width / 2 + space / 2;
            foreach (Item it in row)
            {
                it.draw(new Pen { m = p, o = at + face * new Vector3(x + it.width / 2, 0, 0), q = face * Quaternion.Euler(0, Rnd(rng, -5f, 5f), 0) }, rng);
                x += it.width + space;
            }
        }

        // raf sırasına göre (alt, orta, üst) ve arkadaki tezgâh
        static Item[][] RoomStock(int k)
        {
            Item I(float w, Action<Pen, System.Random> d) => new Item(w, d);
            switch (k)
            {
                case 0:
                    return new[]
                    {
                        new[] { I(0.3f, (p, r) => RingTray(p, gold, red)), I(0.22f, (p, r) => Bracelets(p, gold)), I(0.3f, (p, r) => JewelChest(p)), I(0.24f, Coins) },
                        new[] { I(0.24f, (p, r) => Bust(p, cream, gold, red)), I(0.32f, (p, r) => Bangles(p, gold)), I(0.24f, (p, r) => Bust(p, navy, gold, green)), I(0.3f, (p, r) => JewelChest(p)) },
                        new[] { I(0.24f, (p, r) => Bust(p, navy, gold, red)), I(0.32f, (p, r) => Bangles(p, gold)), I(0.24f, (p, r) => Bust(p, cream, gold, blue)) },
                        new[] { I(0.24f, (p, r) => Bust(p, cream, gold, green)), I(0.3f, (p, r) => RingTray(p, gold, blue)), I(0.4f, (p, r) => Scales(p)), I(0.3f, (p, r) => RingTray(p, gold, red)) }
                    };
                case 1:
                    return new[]
                    {
                        new[] { I(0.32f, (p, r) => LokumTray(p, pink, red)), I(0.32f, (p, r) => LokumTray(p, mint, green)), I(0.34f, (p, r) => LokumBox(p)), I(0.32f, (p, r) => LokumTray(p, yellow, orange)) },
                        new[] { I(0.17f, (p, r) => Jar(p, pink)), I(0.17f, (p, r) => Jar(p, mint)), I(0.36f, (p, r) => TierStand(p)), I(0.17f, (p, r) => Jar(p, yellow)), I(0.17f, (p, r) => Jar(p, white)), I(0.34f, (p, r) => LokumBox(p)) },
                        new[] { I(0.17f, (p, r) => Jar(p, mint)), I(0.17f, (p, r) => Jar(p, cream)), I(0.17f, (p, r) => Jar(p, pink)), I(0.24f, (p, r) => GiftBox(p, pink, gold, 0.13f)), I(0.17f, (p, r) => Jar(p, yellow)), I(0.24f, (p, r) => GiftBox(p, mint, white, 0.13f)) },
                        new[] { I(0.36f, (p, r) => TierStand(p)), I(0.32f, (p, r) => LokumTray(p, pink, red)), I(0.32f, (p, r) => LokumTray(p, mint, green)) }
                    };
                case 2:
                    return new[]
                    {
                        new[] { I(0.26f, (p, r) => Bowls(p, white, blue)), I(0.28f, (p, r) => Tile(p, blue, red)), I(0.26f, (p, r) => Bowls(p, teal, white)), I(0.28f, (p, r) => Tile(p, teal, blue)) },
                        new[] { I(0.32f, (p, r) => Plate(p, white, blue, teal, red)), I(0.22f, (p, r) => Vase(p, white, blue, red)), I(0.32f, (p, r) => Plate(p, white, red, blue, teal)), I(0.26f, (p, r) => Jug(p, teal, white, blue)), I(0.22f, (p, r) => Vase(p, blue, white, teal)) },
                        new[] { I(0.32f, (p, r) => Plate(p, white, teal, red, blue)), I(0.32f, (p, r) => Plate(p, white, blue, teal, red)), I(0.32f, (p, r) => Plate(p, white, red, blue, teal)) },
                        new[] { I(0.22f, (p, r) => Vase(p, blue, white, teal)), I(0.32f, (p, r) => Plate(p, white, blue, teal, red)), I(0.22f, (p, r) => Vase(p, white, blue, red)), I(0.26f, (p, r) => Bowls(p, white, blue)) }
                    };
                case 3:
                    return new[]
                    {
                        new[] { I(0.36f, (p, r) => FabricStack(p, r, 5)), I(0.36f, (p, r) => FabricStack(p, r, 4)) },
                        new[] { I(0.36f, (p, r) => FabricStack(p, r, 6)), I(0.4f, FabricRolls) },
                        new[] { I(0.36f, (p, r) => FabricStack(p, r, 5)), I(0.4f, FabricRolls) },
                        new[] { I(0.36f, Ribbons), I(0.3f, (p, r) => FoldedShawl(p, r)), I(0.36f, (p, r) => FabricStack(p, r, 3)), I(0.36f, Spools) }
                    };
                default:
                    return new[]
                    {
                        new[] { I(0.36f, (p, r) => CoffeePots(p)), I(0.24f, (p, r) => Mortar(p)), I(0.3f, (p, r) => TeaTray(p, copper)), I(0.32f, (p, r) => MagicLamp(p)) },
                        new[] { I(0.3f, (p, r) => Samovar(p, copper)), I(0.26f, (p, r) => Jug(p, copper, gold, gold)), I(0.2f, (p, r) => Candlestick(p, gold)), I(0.32f, (p, r) => Plate(p, copper, gold, copper, gold)), I(0.26f, (p, r) => Clock(p)) },
                        new[] { I(0.32f, (p, r) => Plate(p, copper, gold, copper, gold)), I(0.26f, (p, r) => Jug(p, copper, gold, gold)), I(0.32f, (p, r) => Plate(p, gold, copper, gold, copper)), I(0.26f, (p, r) => Jug(p, gold, copper, copper)) },
                        new[] { I(0.3f, (p, r) => Samovar(p, gold)), I(0.36f, (p, r) => CoffeePots(p)), I(0.4f, (p, r) => Gramophone(p)), I(0.3f, (p, r) => TeaTray(p, copper)) }
                    };
            }
        }
    }
}
