using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Dükkânsız duvarlar (sokağa bakan, önünde vitrin olmayan blok/duvar yüzleri) düz kalmasın:
    /// 1) Mimari: taş süpürgelik, ~4 m'de bir ayak (pilaster, başlık + kaide), ayak aralarında kırmızı-beyaz taşlı
    ///    sağır kemer ve kemerin içinde koyu (gömülü görünen) niş zemini.
    /// 2) Niş içi (rastgele): asılı kilim, ahşap kafesli pencere, eski ahşap kapı, nadiren duvar çeşmesi;
    ///    ayakların bir kısmında duvar feneri (aplik + sıcak nokta ışık).
    /// 3) Duvar dibinde eşya (sokak yeterince genişse): çuvallar, sandıklar, dayalı rulo halılar, bakır kaplar,
    ///    çay ocağı köşesi. Eşyalar ve çeşme ÇARPIŞTIRICILI (oyuncu çarpar) + NavMeshObstacle (NPC'ler etrafından dolanır).
    /// Menü: GrandBazaar/World/Dükkânsız Duvarları Süsle (dünyayı baştan kurmadan; tekrar çalıştırılabilir).
    /// </summary>
    public static partial class WorldBuilder
    {
        const string WallDecorName = "DuvarSusleri";
        const string WallDecorMeshPath = "Assets/_Project/Art/Generated/DuvarSusleri_Meshes.asset";
        const float WallH = 3.6f;          // süsleme yüksekliği (dükkân cephesiyle aynı)
        const float NicheLap = 0.05f;          // niş zemini yarım dairenin arkasına bu kadar girer (arada ışık çizgisi kalmasın)
        const float PlinthH = 0.55f;
        const float PilasterW = 0.45f;
        const float BayTarget = 3f;
        const int MaxNichePosters = 60;        // ayaklar arası hedef aralık (kemer ölçülü kalsın)

        struct BareWall { public Vector3 a, b, n; public float free; }

        [MenuItem("GrandBazaar/World/Dükkânsız Duvarları Süsle")]
        public static void DecorateBareWallsMenu()
        {
            var root = GameObject.Find(RootName);
            if (root == null) { Debug.LogError("[Duvar] " + RootName + " yok."); return; }
            var meshes = new List<Mesh>();
            DecorateBareWalls(root.transform, Materials(), meshes);
            SaveMeshes(meshes, WallDecorMeshPath);
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        // ------------------------------------------------------------------ Dükkânsız duvarları bul

        static bool Enclosed(Vector3 p)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                if (!Physics.Raycast(p, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), 300f)) return false;
            }
            return true;
        }

        /// <summary>Bazaar_Blocks altındaki tüm dikey yüzleri tarar; sokağa bakan, vitrin önünde olmayan parçaları döndürür.</summary>
        static List<BareWall> FindBareWalls()
        {
            var result = new List<BareWall>();
            var blocks = GameObject.Find("Bazaar_Blocks");
            if (blocks == null) return result;
            Physics.SyncTransforms();
            const float step = 0.5f;
            foreach (var mf in blocks.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh;
                if (m == null) continue;
                var tr = mf.transform;
                var v = m.vertices; var t = m.triangles;
                var seen = new HashSet<long>();
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 p0 = tr.TransformPoint(v[t[i]]), p1 = tr.TransformPoint(v[t[i + 1]]), p2 = tr.TransformPoint(v[t[i + 2]]);
                    Vector3 nrm = Vector3.Cross(p1 - p0, p2 - p0);
                    if (nrm.sqrMagnitude < 1e-8f) continue;
                    nrm.Normalize();
                    if (Mathf.Abs(nrm.y) > 0.1f) continue;   // sadece dikey yüzler
                    // yüzün alt kenarı: en alçak iki köşe
                    var ps = new[] { p0, p1, p2 };
                    System.Array.Sort(ps, (x, y) => x.y.CompareTo(y.y));
                    Vector3 a = ps[0], b = ps[1];
                    if (Mathf.Abs(a.y - b.y) > 0.05f || a.y > 0.5f) continue;   // tabanda yatay kenar değil
                    a.y = b.y = 0f;
                    float len = Vector3.Distance(a, b);
                    if (len < 1f) continue;
                    long key = ((long)Mathf.RoundToInt((a.x + b.x) * 10f) << 32) ^ Mathf.RoundToInt((a.z + b.z) * 10f);
                    if (!seen.Add(key)) continue;   // aynı yüzün iki üçgeni
                    Vector3 n = new Vector3(nrm.x, 0, nrm.z).normalized;
                    Vector3 dir = (b - a) / len;

                    // kenar boyunca örnekle: önü açık, yürünebilir, çarşı içinde ve vitrin yok
                    int nS = Mathf.FloorToInt(len / step);
                    int runStart = -1;
                    float runFree = 99f;
                    for (int s = 0; s <= nS; s++)
                    {
                        float u = Mathf.Min(len, (s + 0.5f) * step);
                        Vector3 p = a + dir * u;
                        float free = 0f;
                        bool bare = s < nS && IsBareSample(p, n, out free);
                        if (bare)
                        {
                            if (runStart < 0) { runStart = s; runFree = free; }
                            else runFree = Mathf.Min(runFree, free);
                        }
                        else if (runStart >= 0)
                        {
                            float u0 = runStart == 0 ? 0f : runStart * step, u1 = s >= nS ? len : s * step;   // yüzün ucuna kadar (köşe boşluğu kalmasın)
                            if (u1 - u0 >= 1.5f)
                                result.Add(new BareWall { a = a + dir * u0, b = a + dir * u1, n = n, free = runFree });
                            runStart = -1;
                        }
                    }
                }
            }
            return result;
        }

        static bool IsBareSample(Vector3 p, Vector3 n, out float free)
        {
            free = 0f;
            Vector3 front = p + n * 0.6f;
            // önü blok mu? (yukarıdan değil 3 m'den: sokakların üstündeki tonoz çarpıştırıcısı yüzünden duvarlar atlanıyordu)
            if (Physics.Raycast(new Vector3(front.x, 3f, front.z), Vector3.down, 2.9f)) return false;
            if (!NavMesh.SamplePosition(front, out _, 0.9f, NavMesh.AllAreas)) return false;               // yürünebilir değil
            // vitrin, tezgâh ya da tabela: duvarın hemen önünde dükkân çarpıştırıcısı var mı?
            foreach (var c in Physics.OverlapBox(p + n * 0.35f + Vector3.up * 1.5f, new Vector3(0.25f, 1.2f, 0.3f), Quaternion.LookRotation(n)))
                if (c.GetComponentInParent<HideSpot>() != null) return false;
            if (!Enclosed(front + Vector3.up * 0.5f)) return false;   // çarşı dışı değil
            free = Physics.Raycast(p + n * 0.05f + Vector3.up * 1f, n, out var hit, 20f) ? hit.distance : 20f;
            return free >= 1.6f;
        }

        // ------------------------------------------------------------------ Süsleme

        class WallMats { public Material stone, niche, arch, kilim, wood, goods, glow, marble, water; }

        static void DecorateBareWalls(Transform root, Mats mats, List<Mesh> meshes)
        {
            var old = root.Find(WallDecorName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var parent = new GameObject(WallDecorName).transform;
            parent.SetParent(root, false);
            var propsParent = new GameObject("Esyalar").transform;
            propsParent.SetParent(parent, false);
            var lightsParent = new GameObject("Fenerler").transform;
            lightsParent.SetParent(parent, false);

            BuildPrims();
            PrepareLanterns(false);
            var pal = PaletteTexture();
            var wm = new WallMats
            {
                stone = Lit("M_DuvarTas", TexDir + "T_Siva.png", new Color(0.66f, 0.58f, 0.48f), 0.12f),
                niche = Lit("M_DuvarNis", TexDir + "T_Siva.png", new Color(0.6f, 0.52f, 0.42f), 0.05f),
                arch = mats.kemer,
                kilim = Lit("M_HaliAsili", ShopTex + "T_Mal_5.png", Color.white, 0.1f),
                wood = Lit("M_TezgahPano", ShopTex + "T_TezgahAhsap.png", Color.white, 0.25f),
                goods = LitTex("M_Esya", pal, 0.35f),
                marble = Lit("M_Mermer", TexDir + "T_Siva.png", new Color(0.8f, 0.76f, 0.68f), 0.5f),
                water = Lit("M_CesmeSu", null, new Color(0.18f, 0.32f, 0.36f), 0.92f),
            };
            wm.stone.mainTextureScale = new Vector2(0.5f, 0.5f);

            var bStone = new Batch(); var bNiche = new Batch(); var bArch = new Batch(); var bPoster = new Batch();
            var mKilims = new Material[5];
            var bKilims = new Batch[5];
            for (int q = 0; q < 5; q++)
            {
                var ti = AssetImporter.GetAtPath(ShopTex + $"T_Kilim_{q}.png") as TextureImporter;
                if (ti != null && ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
                mKilims[q] = Lit($"M_Kilim_{q}", ShopTex + $"T_Kilim_{q}.png", Color.white, 0.1f);
                bKilims[q] = new Batch();
            }
            var mPoster = Lit("M_Poster", DecorTex + "T_Poster_PMGC.png", Color.white, 0.25f);
            Emissive(mPoster, DecorTex + "T_Poster_PMGC.png", new Color(0.25f, 0.25f, 0.25f));
            var bWood = new Batch(); var bGoods = new Batch(); var bMarble = new Batch(); var bWater = new Batch();
            int ps = 0, pn = 0, pa = 0, pk = 0, pw = 0, pg = 0, pm = 0, pwa = 0;

            var walls = FindBareWalls();
            int bays = 0, lights = 0, props = 0, fountains = 0, posters = 0;
            float total = 0;
            foreach (var w in walls)
            {
                Vector3 dir = (w.b - w.a); float L = dir.magnitude; dir /= L; total += L;
                Vector3 n = w.n;
                var rng = new System.Random(Mathf.RoundToInt(w.a.x * 97f + w.a.z * 131f));
                float R01() => (float)rng.NextDouble();
                float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
                Matrix4x4 Frame(float u, float y, float z) => Matrix4x4.TRS(w.a + dir * u + Vector3.up * y + n * z, Quaternion.LookRotation(n), Vector3.one);
                void Box(Batch bt, float u, float y, float z, Vector3 size, Pal c) => Put(bt, pBox, Frame(u, y, z) * Matrix4x4.Scale(size), c);
                void TexBox(Batch bt, float u, float y, float z, Vector3 size, float uScale)
                {
                    var m = Frame(u, y, z) * Matrix4x4.Scale(size);
                    int k = bt.v.Count;
                    foreach (var p in pBox.v) bt.v.Add(m.MultiplyPoint3x4(p));
                    foreach (var p in pBox.v) bt.uv.Add(new Vector2((p.x + 0.5f) * uScale, p.y + 0.5f + p.z));
                    foreach (int i in pBox.t) bt.t.Add(k + i);
                }

                // süpürgelik boyunca
                TexBox(bStone, L / 2f, PlinthH / 2f, 0.06f, new Vector3(L, PlinthH, 0.12f), L / 1.5f);
                TexBox(bStone, L / 2f, PlinthH + 0.03f, 0.08f, new Vector3(L, 0.06f, 0.16f), L / 1.5f);   // süpürgelik pervazı
                TexBox(bStone, L / 2f, WallH + 0.08f, 0.08f, new Vector3(L, 0.16f, 0.18f), L / 1.5f);      // üst bant

                // ayaklar ve aralar
                int nb = Mathf.Max(1, Mathf.RoundToInt((L - PilasterW) / BayTarget));
                float bw = (L - PilasterW) / nb;
                var pil = new List<float>();
                for (int i = 0; i <= nb; i++) pil.Add(PilasterW / 2f + i * bw);
                foreach (float u in pil)
                {
                    TexBox(bStone, u, WallH / 2f, 0.09f, new Vector3(PilasterW, WallH, 0.18f), 0.4f);
                    TexBox(bStone, u, 0.18f, 0.13f, new Vector3(PilasterW + 0.14f, 0.36f, 0.26f), 0.4f);      // kaide
                    TexBox(bStone, u, WallH - 0.08f, 0.13f, new Vector3(PilasterW + 0.16f, 0.16f, 0.26f), 0.4f); // başlık
                }
                for (int i = 0; i < nb; i++)
                {
                    float u0 = pil[i] + PilasterW / 2f, u1 = pil[i + 1] - PilasterW / 2f, span = u1 - u0, uc = (u0 + u1) / 2f;
                    if (span < 1f) continue;
                    bays++;
                    // kemer ayakların arasına tam oturur: dış yarıçap = açıklığın yarısı, tepe üst bandın hemen altında
                    float r = span / 2f, band = Mathf.Min(0.22f, r * 0.25f);
                    float spring = Mathf.Max(PlinthH + 0.9f, WallH - 0.05f - r);
                    float ri = r - band;
                    // niş zemini (koyu, gömülü görünür): dikdörtgen + yarım daire (kemerin iç kavsine kadar)
                    TexBox(bNiche, uc, (PlinthH + 0.06f + spring + NicheLap) / 2f, 0.012f, new Vector3(span, spring + NicheLap - PlinthH - 0.06f, 0.02f), span / 1.5f);
                    ArchStrip(bNiche, Frame(uc, spring, 0.012f), r, 0f, 0.02f, false);
                    // kırmızı-beyaz taşlı kemer bandı (ayaklara dayanır, taşmaz)
                    ArchStrip(bArch, Frame(uc, spring, 0.03f), r, ri, 0.1f, true);
                    TexBox(bArch, uc - r + band / 2f, (PlinthH + spring) / 2f + 0.03f, 0.06f, new Vector3(band, spring - PlinthH - 0.06f, 0.1f), 0.2f);   // söve
                    TexBox(bArch, uc + r - band / 2f, (PlinthH + spring) / 2f + 0.03f, 0.06f, new Vector3(band, spring - PlinthH - 0.06f, 0.1f), 0.2f);
                    float innerW = span - 2f * band;          // söveler arası
                    float innerTop = spring + ri * 0.55f;      // kemer içinde rahat sığan yükseklik
                    float baseY = PlinthH + 0.12f;

                    // niş içi: çeşitli (kapı yok)
                    float pick = R01();
                    bool fountain = false, floorFree = true;
                    if (pick < 0.04f && innerW >= 1.4f && fountains < 8 && w.free >= 3f)
                    {
                        fountain = true; fountains++; floorFree = false;
                        float fw = Mathf.Min(1.3f, innerW - 0.1f);
                        float slabH = Mathf.Min(1.3f, innerTop - 0.55f - fw / 2f), slabY = 0.55f;
                        TexBox(bMarble, uc, slabY + slabH / 2f, 0.05f, new Vector3(fw, slabH, 0.1f), 1f);
                        ArchStrip(bMarble, Frame(uc, slabY + slabH, 0.1f), fw / 2f, 0f, 0.001f, false);
                        ArchStrip(bArch, Frame(uc, slabY + slabH, 0.11f), fw / 2f + 0.06f, fw / 2f - 0.04f, 0.05f, true);
                        TexBox(bMarble, uc, slabY + slabH * 0.45f, 0.1f, new Vector3(fw * 0.55f, slabH * 0.45f, 0.02f), 1f);
                        Box(bGoods, uc, 0.95f, 0.18f, new Vector3(0.05f, 0.05f, 0.18f), Pal.Brass);
                        Put(bGoods, pSph, Frame(uc, 0.95f, 0.1f) * Matrix4x4.Scale(Vector3.one * 0.12f), Pal.Brass);
                        TexBox(bMarble, uc, 0.25f, 0.3f, new Vector3(fw, 0.5f, 0.5f), 1f);
                        TexBox(bMarble, uc, 0.52f, 0.3f, new Vector3(fw + 0.08f, 0.06f, 0.58f), 1f);
                        Put(bWater, pBox, Frame(uc, 0.5f, 0.3f) * Matrix4x4.Scale(new Vector3(fw - 0.14f, 0.01f, 0.38f)), Pal.White);
                        AddCollider(propsParent, Frame(uc, 0.3f, 0.32f), new Vector3(fw + 0.08f, 0.6f, 0.62f), "Cesme");
                    }
                    else if (pick < 0.22f && innerW >= 1f && posters < MaxNichePosters)
                    {
                        // çerçeveli PMGC posteri (nişin içinde, büyük)
                        posters++;
                        float postH = Mathf.Min(1.6f, innerTop - baseY - 0.1f), postW = Mathf.Min(innerW - 0.16f, postH * 0.8f);
                        postH = postW / 0.8f;
                        float postY = baseY + 0.05f + postH / 2f;
                        {
                            // düz UV (TexBox'un derinlik kaydırması ön yüzde görseli kaydırıyordu)
                            var m = Frame(uc, postY, 0.03f) * Matrix4x4.Scale(new Vector3(postW, postH, 0.01f));
                            int k = bPoster.v.Count;
                            foreach (var p in pBox.v) bPoster.v.Add(m.MultiplyPoint3x4(p));
                            // çerçevenin +x'i duvara bakanın solu: u ters (yoksa görsel aynalı çıkıyordu)
                            foreach (var p in pBox.v) bPoster.uv.Add(new Vector2(0.5f - p.x, p.y + 0.5f));
                            foreach (int ti in pBox.t) bPoster.t.Add(k + ti);
                        }
                        Box(bGoods, uc, postY + postH / 2f + 0.025f, 0.035f, new Vector3(postW + 0.1f, 0.05f, 0.03f), Pal.Chain);
                        Box(bGoods, uc, postY - postH / 2f - 0.025f, 0.035f, new Vector3(postW + 0.1f, 0.05f, 0.03f), Pal.Chain);
                        Box(bGoods, uc - postW / 2f - 0.025f, postY, 0.035f, new Vector3(0.05f, postH, 0.03f), Pal.Chain);
                        Box(bGoods, uc + postW / 2f + 0.025f, postY, 0.035f, new Vector3(0.05f, postH, 0.03f), Pal.Chain);
                    }
                    else if (pick < 0.44f && innerW >= 1f)
                    {
                        // asılı kilim: 5 desenden biri, boyu değişken
                        int kk = rng.Next(bKilims.Length);
                        float kw = Mathf.Min(innerW - 0.2f, R(0.9f, 1.3f)), kh = Mathf.Min(innerTop - baseY - 0.2f, kw * R(1.2f, 1.5f));
                        var m = Frame(uc, baseY + 0.1f + kh / 2f, 0.03f) * Matrix4x4.Scale(new Vector3(kw, kh, 0.015f));
                        var bk = bKilims[kk];
                        int k = bk.v.Count;
                        foreach (var p in pBox.v) bk.v.Add(m.MultiplyPoint3x4(p));
                        foreach (var p in pBox.v) bk.uv.Add(new Vector2(0.5f - p.x, p.y + 0.5f));
                        foreach (int ti in pBox.t) bk.t.Add(k + ti);
                        Box(bGoods, uc, baseY + 0.13f + kh, 0.05f, new Vector3(kw + 0.16f, 0.035f, 0.035f), Pal.Brass);
                        Put(bGoods, pSph, Frame(uc - kw / 2f - 0.1f, baseY + 0.13f + kh, 0.05f) * Matrix4x4.Scale(Vector3.one * 0.06f), Pal.Brass);
                        Put(bGoods, pSph, Frame(uc + kw / 2f + 0.1f, baseY + 0.13f + kh, 0.05f) * Matrix4x4.Scale(Vector3.one * 0.06f), Pal.Brass);
                    }
                    else if (pick < 0.56f && innerW >= 1f)
                    {
                        // kafesli pencere: ızgara ya da baklava kafes
                        float ww = Mathf.Min(0.95f, innerW - 0.25f), wh = Mathf.Min(1.15f, innerTop - baseY - 0.5f), wy = innerTop - 0.15f - wh / 2f;
                        Box(bGoods, uc, wy, 0.02f, new Vector3(ww, wh, 0.02f), Pal.Chain);
                        bool diag = rng.Next(2) == 0;
                        if (!diag)
                            for (int q = -3; q <= 3; q++)
                            {
                                Box(bGoods, uc + q * ww / 7f, wy, 0.055f, new Vector3(0.025f, wh, 0.03f), Pal.Wood);
                                Box(bGoods, uc, wy + q * wh / 7f, 0.06f, new Vector3(ww, 0.025f, 0.03f), Pal.Wood);
                            }
                        else
                        {
                            // baklava kafes: küçük baklava çerçeveleri sıra sıra
                            int cols = 4, rows = Mathf.Max(3, Mathf.RoundToInt(wh / (ww / cols)));
                            float cw2 = ww / cols, ch2 = wh / rows;
                            for (int cx2 = 0; cx2 < cols; cx2++)
                                for (int cy2 = 0; cy2 < rows; cy2++)
                                {
                                    float bx = uc - ww / 2f + (cx2 + 0.5f) * cw2, by = wy - wh / 2f + (cy2 + 0.5f) * ch2;
                                    Put(bGoods, pBox, Frame(bx, by, 0.055f) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, 45)) * Matrix4x4.Scale(new Vector3(cw2 * 0.62f, ch2 * 0.62f, 0.03f)), Pal.Wood);
                                    Put(bGoods, pBox, Frame(bx, by, 0.065f) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, 45)) * Matrix4x4.Scale(new Vector3(cw2 * 0.4f, ch2 * 0.4f, 0.03f)), Pal.Chain);
                                }
                        }
                        Box(bGoods, uc, wy + wh / 2f + 0.035f, 0.07f, new Vector3(ww + 0.14f, 0.07f, 0.1f), Pal.WoodDark);
                        Box(bGoods, uc, wy - wh / 2f - 0.035f, 0.07f, new Vector3(ww + 0.14f, 0.07f, 0.1f), Pal.WoodDark);
                        Box(bGoods, uc - ww / 2f - 0.035f, wy, 0.07f, new Vector3(0.07f, wh, 0.1f), Pal.WoodDark);
                        Box(bGoods, uc + ww / 2f + 0.035f, wy, 0.07f, new Vector3(0.07f, wh, 0.1f), Pal.WoodDark);
                        Box(bGoods, uc, wy - wh / 2f - 0.1f, 0.12f, new Vector3(ww + 0.24f, 0.05f, 0.2f), Pal.WoodDark);   // denizlik
                    }
                    else if (pick < 0.66f && innerW >= 1f)
                    {
                        // kapalı ahşap kepenkli pencere (iki kanat, yatay çıtalı)
                        float ww = Mathf.Min(1.0f, innerW - 0.25f), wh = Mathf.Min(1.1f, innerTop - baseY - 0.5f), wy = innerTop - 0.15f - wh / 2f;
                        foreach (float side in new[] { -1f, 1f })
                        {
                            float sx = uc + side * ww / 4f;
                            Box(bGoods, sx, wy, 0.04f, new Vector3(ww / 2f - 0.02f, wh, 0.03f), side < 0 ? Pal.FabricGreen : Pal.FabricGreen);
                            for (int q = 0; q < 7; q++)
                                Box(bGoods, sx, wy - wh / 2f + (q + 0.5f) * wh / 7f, 0.06f, new Vector3(ww / 2f - 0.08f, 0.03f, 0.02f), Pal.PastelGreen);
                        }
                        Box(bGoods, uc, wy + wh / 2f + 0.035f, 0.07f, new Vector3(ww + 0.12f, 0.07f, 0.1f), Pal.WoodDark);
                        Box(bGoods, uc, wy - wh / 2f - 0.1f, 0.12f, new Vector3(ww + 0.24f, 0.05f, 0.2f), Pal.WoodDark);
                        Put(bGoods, pSph, Frame(uc, wy, 0.08f) * Matrix4x4.Scale(Vector3.one * 0.05f), Pal.Brass);
                    }
                    else if (pick < 0.78f && innerW >= 1f)
                    {
                        // ahşap raf: çini vazolar ve kaseler (iki kat)
                        float sw = innerW - 0.1f;
                        for (int lv = 0; lv < 2; lv++)
                        {
                            float sy = baseY + 0.55f + lv * 0.6f;
                            if (sy + 0.45f > innerTop) break;
                            Box(bGoods, uc, sy, 0.13f, new Vector3(sw, 0.04f, 0.24f), Pal.WoodDark);
                            Box(bGoods, uc - sw / 2f + 0.1f, sy - 0.09f, 0.09f, new Vector3(0.04f, 0.14f, 0.16f), Pal.WoodDark);
                            Box(bGoods, uc + sw / 2f - 0.1f, sy - 0.09f, 0.09f, new Vector3(0.04f, 0.14f, 0.16f), Pal.WoodDark);
                            int cnt = Mathf.Max(2, Mathf.FloorToInt(sw / 0.3f));
                            for (int q = 0; q < cnt; q++)
                            {
                                float x = uc - sw / 2f + (q + 0.5f) * sw / cnt;
                                Pal c = CeramicColors[rng.Next(CeramicColors.Length)];
                                if (rng.Next(3) == 0) Put(bGoods, pCyl, Frame(x, sy + 0.05f, 0.14f) * Matrix4x4.Scale(new Vector3(0.18f, 0.06f, 0.18f)), c);
                                else Put(bGoods, pVase, Frame(x, sy + 0.02f, 0.14f) * Matrix4x4.Scale(new Vector3(0.14f, R(0.22f, 0.34f), 0.14f)), c);
                            }
                        }
                    }
                    else if (pick < 0.9f && innerW >= 1f)
                    {
                        // duvara asılı süs tabakları (kenar + beyaz iç + göbek)
                        int cnt = innerW >= 1.6f ? 5 : 3;
                        float cy0 = (baseY + innerTop) / 2f + 0.15f;
                        for (int q = 0; q < cnt; q++)
                        {
                            float ang = cnt == 5 ? (q * 72f) * Mathf.Deg2Rad : (q * 120f + 90f) * Mathf.Deg2Rad;
                            float rr = cnt == 5 ? 0.42f : 0.32f;
                            float x = uc + Mathf.Cos(ang) * rr * (q == 0 && cnt == 5 ? 0f : 1f), y = cy0 + Mathf.Sin(ang) * rr * (q == 0 && cnt == 5 ? 0f : 1f);
                            float s = q == 0 && cnt == 5 ? 0.42f : 0.3f;
                            Pal rim = CeramicColors[rng.Next(CeramicColors.Length)];
                            var rot = Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0));
                            Put(bGoods, pCyl, Frame(x, y, 0.03f) * rot * Matrix4x4.Scale(new Vector3(s, 0.02f, s)), rim);
                            Put(bGoods, pCyl, Frame(x, y, 0.045f) * rot * Matrix4x4.Scale(new Vector3(s * 0.78f, 0.02f, s * 0.78f)), Pal.White);
                            Put(bGoods, pCyl, Frame(x, y, 0.055f) * rot * Matrix4x4.Scale(new Vector3(s * 0.32f, 0.02f, s * 0.32f)), CeramicColors[rng.Next(CeramicColors.Length)]);
                        }
                    }
                    else if (innerW >= 1f)
                    {
                        // çivilere asılı bakır tavalar ve kepçeler
                        int cnt = innerW >= 1.6f ? 4 : 3;
                        for (int q = 0; q < cnt; q++)
                        {
                            float x = uc - innerW / 2f + (q + 0.5f) * innerW / cnt, s = R(0.24f, 0.36f), y = innerTop - 0.3f - s / 2f - (q % 2) * 0.25f;
                            Put(bGoods, pCyl, Frame(x, y + s / 2f + 0.12f, 0.04f) * Matrix4x4.Scale(new Vector3(0.03f, 0.03f, 0.08f)), Pal.Chain);   // çivi
                            Put(bGoods, pBox, Frame(x, y + s / 2f + 0.06f, 0.04f) * Matrix4x4.Scale(new Vector3(0.04f, 0.14f, 0.02f)), Pal.Copper);    // sap
                            Put(bGoods, pCyl, Frame(x, y, 0.05f) * Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0)) * Matrix4x4.Scale(new Vector3(s, 0.05f, s)), Pal.Copper);
                        }
                    }

                    // duvar dibinde eşya (çarpıştırıcılı); sokak dar ise konmaz, çeşme önüne konmaz
                    if (floorFree && w.free >= 3.4f && R01() < 0.42f)
                    {
                        props++;
                        int kind = rng.Next(5);
                        float px = uc + (R01() - 0.5f) * Mathf.Max(0f, span - 1.2f);
                        Vector3 size = WallProps(bGoods, bKilims[0], kind, px, Frame, rng);
                        AddCollider(propsParent, Frame(px, size.y / 2f, size.z / 2f + 0.02f), size, "Esya_" + kind);
                    }
                }
                // ayakların bir kısmında aplik fener
                for (int i = 0; i < pil.Count; i++)
                {
                    if (lights >= 120 || (i + Mathf.RoundToInt(w.a.x)) % 2 != 0 || rng.NextDouble() > 0.32) continue;
                    float u = pil[i];
                    Box(bGoods, u, 2.75f, 0.32f, new Vector3(0.04f, 0.04f, 0.4f), Pal.Chain);   // dirsek
                    var lt = new GameObject("Aplik").transform;
                    lt.SetParent(lightsParent, false);
                    lt.position = w.a + dir * u + n * 0.5f + Vector3.up * 2.35f;
                    lt.rotation = Quaternion.LookRotation(n);
                    lt.localScale = Vector3.one * 0.6f;
                    Spawn("Pirinc", lt, lanternBrass, brassMat, ShadowCastingMode.Off);
                    Spawn("Cam", lt, lanternGlass, glassAmber, ShadowCastingMode.Off);
                    var lg = new GameObject("Isik").AddComponent<Light>();
                    lg.transform.SetParent(lt, false);
                    lg.transform.localPosition = new Vector3(0, 0.07f, 0);
                    lg.type = LightType.Point; lg.color = LampWarm; lg.intensity = 1.6f; lg.range = 4.5f; lg.shadows = LightShadows.None;
                    lights++;
                }

                if (bStone.v.Count > 60000) Flush(ref ps, parent, wm.stone, meshes, bStone.v, bStone.uv, bStone.t, "DuvarTas");
                if (bNiche.v.Count > 60000) Flush(ref pn, parent, wm.niche, meshes, bNiche.v, bNiche.uv, bNiche.t, "DuvarNis");
                if (bArch.v.Count > 60000) Flush(ref pa, parent, wm.arch, meshes, bArch.v, bArch.uv, bArch.t, "DuvarKemer");
                if (bGoods.v.Count > 60000) Flush(ref pg, parent, wm.goods, meshes, bGoods.v, bGoods.uv, bGoods.t, "DuvarEsya");
            }
            Flush(ref ps, parent, wm.stone, meshes, bStone.v, bStone.uv, bStone.t, "DuvarTas");
            Flush(ref pn, parent, wm.niche, meshes, bNiche.v, bNiche.uv, bNiche.t, "DuvarNis");
            Flush(ref pa, parent, wm.arch, meshes, bArch.v, bArch.uv, bArch.t, "DuvarKemer");
            for (int q = 0; q < 5; q++) { int pq = 0; Flush(ref pq, parent, mKilims[q], meshes, bKilims[q].v, bKilims[q].uv, bKilims[q].t, "DuvarKilim" + q); }
            { int pp = 0; Flush(ref pp, parent, mPoster, meshes, bPoster.v, bPoster.uv, bPoster.t, "DuvarPoster"); }
            Flush(ref pw, parent, wm.wood, meshes, bWood.v, bWood.uv, bWood.t, "DuvarKapi");
            Flush(ref pg, parent, wm.goods, meshes, bGoods.v, bGoods.uv, bGoods.t, "DuvarEsya");
            Flush(ref pm, parent, wm.marble, meshes, bMarble.v, bMarble.uv, bMarble.t, "DuvarCesme");
            Flush(ref pwa, parent, wm.water, meshes, bWater.v, bWater.uv, bWater.t, "DuvarSu");
            Debug.Log($"[Duvar] {walls.Count} dükkânsız duvar ({total:0} m), {bays} kemer, {posters} poster, {props} eşya kümesi, {fountains} çeşme, {lights} aplik.");
        }

        /// <summary>Kemer şeridi: yarım halka (iç yarıçap rIn, dış rOut, derinlik d). striped: kırmızı-beyaz taş dokusu.</summary>
        static void ArchStrip(Batch b, Matrix4x4 frame, float rOut, float rIn, float d, bool striped)
        {
            const int seg = 18;
            float arcLen = Mathf.PI * (rOut + rIn) / 2f;
            for (int i = 0; i < seg; i++)
            {
                float a0 = Mathf.PI * i / seg, a1 = Mathf.PI * (i + 1) / seg;
                Vector3 o0 = new Vector3(Mathf.Cos(a0) * rOut, Mathf.Sin(a0) * rOut, d), o1 = new Vector3(Mathf.Cos(a1) * rOut, Mathf.Sin(a1) * rOut, d);
                Vector3 i0 = new Vector3(Mathf.Cos(a0) * rIn, Mathf.Sin(a0) * rIn, d), i1 = new Vector3(Mathf.Cos(a1) * rIn, Mathf.Sin(a1) * rIn, d);
                float u0 = striped ? arcLen * i / seg / ArchStone : 0f, u1 = striped ? arcLen * (i + 1) / seg / ArchStone : 0f;
                int k = b.v.Count;
                // ön yüz (normal +z = sokağa doğru)
                b.v.Add(frame.MultiplyPoint3x4(i0)); b.v.Add(frame.MultiplyPoint3x4(o0)); b.v.Add(frame.MultiplyPoint3x4(o1)); b.v.Add(frame.MultiplyPoint3x4(i1));
                b.uv.Add(new Vector2(u0, 0)); b.uv.Add(new Vector2(u0, 1)); b.uv.Add(new Vector2(u1, 1)); b.uv.Add(new Vector2(u1, 0));
                AddFacing(b, k, frame.MultiplyVector(Vector3.forward));
                if (rIn > 0f)
                {
                    // iç kavis yüzü (kemer altı) ve dış kavis yüzü
                    foreach (var (r, sgn) in new[] { (rIn, -1f), (rOut, 1f) })
                    {
                        Vector3 q0 = new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, 0), q1 = new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, 0);
                        k = b.v.Count;
                        b.v.Add(frame.MultiplyPoint3x4(q0)); b.v.Add(frame.MultiplyPoint3x4(q1));
                        b.v.Add(frame.MultiplyPoint3x4(q1 + Vector3.forward * d)); b.v.Add(frame.MultiplyPoint3x4(q0 + Vector3.forward * d));
                        b.uv.Add(new Vector2(u0, 0)); b.uv.Add(new Vector2(u1, 0)); b.uv.Add(new Vector2(u1, 0.2f)); b.uv.Add(new Vector2(u0, 0.2f));
                        Vector3 mid = (q0 + q1) * 0.5f;
                        AddFacing(b, k, frame.MultiplyVector(new Vector3(mid.x, mid.y, 0).normalized * sgn));
                    }
                }
            }
        }

        static void AddFacing(Batch b, int k, Vector3 outward)
        {
            Vector3 nrm = Vector3.Cross(b.v[k + 1] - b.v[k], b.v[k + 2] - b.v[k]);
            if (nrm.sqrMagnitude < 1e-12f) nrm = Vector3.Cross(b.v[k + 2] - b.v[k], b.v[k + 3] - b.v[k]);
            if (Vector3.Dot(nrm, outward) >= 0) b.t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            else b.t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
        }

        /// <summary>Duvar dibine eşya kümesi; dönen boyut çarpıştırıcı içindir (genişlik, yükseklik, derinlik).</summary>
        static Vector3 WallProps(Batch goods, Batch kilim, int kind, float u, System.Func<float, float, float, Matrix4x4> frame, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            switch (kind)
            {
                case 0:   // çuvallar
                    for (int i = 0; i < 3; i++)
                    {
                        float h = R(0.45f, 0.6f), x = u - 0.45f + i * 0.45f;
                        Put(goods, pSack, frame(x, h / 2f, 0.28f) * Matrix4x4.Scale(new Vector3(0.42f, h, 0.42f)), Pal.Cream);
                        Put(goods, pHeap, frame(x, h - 0.02f, 0.28f) * Matrix4x4.Scale(new Vector3(0.4f, R(0.14f, 0.2f), 0.4f)), SpiceColors[rng.Next(SpiceColors.Length)]);
                    }
                    return new Vector3(1.4f, 0.7f, 0.5f);
                case 1:   // sandık yığını
                    Put(goods, pBox, frame(u - 0.25f, 0.25f, 0.3f) * Matrix4x4.Scale(new Vector3(0.7f, 0.5f, 0.55f)), Pal.Wood);
                    Put(goods, pBox, frame(u + 0.42f, 0.2f, 0.28f) * Matrix4x4.Scale(new Vector3(0.55f, 0.4f, 0.5f)), Pal.WoodDark);
                    Put(goods, pBox, frame(u - 0.2f, 0.68f, 0.3f) * Matrix4x4.Scale(new Vector3(0.55f, 0.36f, 0.45f)), Pal.WoodDark);
                    Put(goods, pBox, frame(u - 0.25f, 0.51f, 0.3f) * Matrix4x4.Scale(new Vector3(0.72f, 0.03f, 0.57f)), Pal.Chain);
                    return new Vector3(1.3f, 0.9f, 0.6f);
                case 2:   // duvara dayalı rulo halılar
                    for (int i = 0; i < 4; i++)
                    {
                        float h = R(1.4f, 1.9f);
                        Put(goods, pCyl, frame(u - 0.42f + i * 0.28f, h / 2f, 0.22f) * Matrix4x4.Rotate(Quaternion.Euler(-12f, 0, R(-5, 5))) * Matrix4x4.Scale(new Vector3(0.24f, h, 0.24f)),
                            FabricColors[rng.Next(FabricColors.Length)]);
                    }
                    return new Vector3(1.2f, 1.9f, 0.45f);
                case 3:   // bakır kazanlar ve ibrik
                    Put(goods, pSph, frame(u - 0.3f, 0.22f, 0.3f) * Matrix4x4.Scale(new Vector3(0.55f, 0.45f, 0.55f)), Pal.Copper);
                    Put(goods, pSph, frame(u + 0.25f, 0.17f, 0.28f) * Matrix4x4.Scale(new Vector3(0.42f, 0.34f, 0.42f)), Pal.Copper);
                    Put(goods, pVase, frame(u + 0.6f, 0f, 0.22f) * Matrix4x4.Scale(new Vector3(0.24f, 0.5f, 0.24f)), Pal.Brass);
                    return new Vector3(1.3f, 0.5f, 0.6f);
                default:  // çay ocağı köşesi: alçak masa, iki tabure, semaver
                    Put(goods, pCyl, frame(u, 0.25f, 0.45f) * Matrix4x4.Scale(new Vector3(0.6f, 0.04f, 0.6f)), Pal.Copper);       // tepsi
                    Put(goods, pCyl, frame(u, 0.12f, 0.45f) * Matrix4x4.Scale(new Vector3(0.12f, 0.24f, 0.12f)), Pal.WoodDark);
                    Put(goods, pCyl, frame(u - 0.6f, 0.15f, 0.4f) * Matrix4x4.Scale(new Vector3(0.36f, 0.3f, 0.36f)), Pal.Wood);    // tabure
                    Put(goods, pCyl, frame(u + 0.6f, 0.15f, 0.4f) * Matrix4x4.Scale(new Vector3(0.36f, 0.3f, 0.36f)), Pal.Wood);
                    Put(goods, pVase, frame(u, 0.27f, 0.45f) * Matrix4x4.Scale(new Vector3(0.2f, 0.42f, 0.2f)), Pal.Brass);       // semaver
                    for (int i = 0; i < 3; i++)
                        Put(goods, pCyl, frame(u - 0.15f + i * 0.15f, 0.3f, 0.6f) * Matrix4x4.Scale(new Vector3(0.05f, 0.08f, 0.05f)), Pal.SpiceRed);   // çay bardakları
                    return new Vector3(1.6f, 0.75f, 0.85f);
            }
        }

        /// <summary>Statik kutu çarpıştırıcı + NPC'ler için oyuk açan NavMeshObstacle.</summary>
        static void AddCollider(Transform parent, Matrix4x4 frame, Vector3 size, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(frame.GetColumn(3), frame.rotation);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            var ob = go.AddComponent<NavMeshObstacle>();
            ob.shape = NavMeshObstacleShape.Box;
            ob.size = size + new Vector3(0.1f, 0f, 0.1f);
            ob.carving = true;
            ob.carveOnlyStationary = true;
            go.isStatic = true;
        }
    }
}
