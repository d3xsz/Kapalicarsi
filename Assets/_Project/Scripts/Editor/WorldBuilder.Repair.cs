using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrandBazaar.EditorTools
{
    public static partial class WorldBuilder
    {
        static VaultData LoadVaults() => JsonUtility.FromJson<VaultData>(AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath).text);

        /// <summary>Tonoz yüzeyi ızgara verisinden, mesh ile aynı üçgenlerle (tavan penceresi deliğindeki hücreler dahil).</summary>
        static float GridY(VaultData d, float x, float z)
        {
            int vc = d.cols + 1;
            float fx = (x - d.originX) / d.cell, fz = (z - d.originZ) / d.cell;
            int i = Mathf.FloorToInt(fx), j = Mathf.FloorToInt(fz);
            fx -= i; fz -= j;
            float H(int a, int b) => d.heights[(j + b) * vc + i + a];
            return fz <= fx ? H(0, 0) + fx * (H(1, 0) - H(0, 0)) + fz * (H(1, 1) - H(1, 0))
                            : H(0, 0) + fz * (H(0, 1) - H(0, 0)) + fx * (H(1, 1) - H(0, 1));
        }

        static bool VaultY(Vector3 p, out float y)
        {
            y = 0f;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, 3.2f, p.z), Vector3.up, 14f))
                if (h.collider is MeshCollider && h.collider.name.StartsWith("Tonoz") && h.distance < best) { best = h.distance; y = h.point.y; }
            return best < float.MaxValue;
        }

        public static void RepairReport()
        {
            var d = LoadVaults();
            var sb = new StringBuilder();
            foreach (float o in new[] { 0.12f, 0.16f, 0.22f, 0.3f, 0.36f })
            {
                var ys = new List<float>();
                for (int i = 0; i + 5 < d.cornices.Length; i += 6)
                {
                    Vector3 a = new Vector3(d.cornices[i], 0, d.cornices[i + 1]), b = new Vector3(d.cornices[i + 2], 0, d.cornices[i + 3]), n = new Vector3(d.cornices[i + 4], 0, d.cornices[i + 5]);
                    float L = Vector3.Distance(a, b);
                    for (float s = 0.3f; s < L - 0.3f; s += 0.25f)
                        if (VaultY(Vector3.Lerp(a, b, s / L) + n * o, out float y)) ys.Add(y);
                }
                ys.Sort();
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "korniş {0}: n {1} min {2:0.00} %1 {3:0.00} %5 {4:0.00} %10 {5:0.00} %50 {6:0.00}", o, ys.Count, ys[0], ys[ys.Count / 100], ys[ys.Count / 20], ys[ys.Count / 10], ys[ys.Count / 2]));
            }
            var cut = LoadCut();
            int alive = 0;
            for (int i = 0; i < d.arches.Length; i++)
            {
                var a = d.arches[i].p; int n = a.Length / 3;
                if (n < 3) continue;
                Vector3 A = new Vector3(a[0], a[1], a[2]), B = new Vector3(a[3 * n - 3], a[3 * n - 2], a[3 * n - 1]);
                if (!cut.Visible((A + B) / 2)) continue;
                alive++;
                Vector3 across = B - A; across.y = 0; across.Normalize();
                Vector3 along = Vector3.Cross(Vector3.up, across).normalized;
                float Gap(Vector3 e, Vector3 dir)
                {
                    float worst = 0;
                    foreach (float off in new[] { -0.3f, 0f, 0.3f })
                    {
                        var o = new Vector3(e.x, 4.6f, e.z) + along * off - dir * 0.8f;
                        worst = Mathf.Max(worst, Physics.Raycast(o, dir, out var h, 3f, ~0, QueryTriggerInteraction.Ignore) ? h.distance - 0.8f : 9f);
                    }
                    return worst;
                }
                float g0 = Gap(A, -across), g1 = Gap(B, across), off0 = 0f;
                for (int k = 2; k < n - 2; k++)
                    foreach (float s in new[] { -0.3f, 0.3f, -0.72f, 0.72f })
                        if (VaultY(new Vector3(a[3 * k], 0, a[3 * k + 2]) + along * s, out float y)) off0 = Mathf.Max(off0, Mathf.Abs(y - a[3 * k + 1]));
                if (g0 > 0.3f || g1 > 0.3f || off0 > 0.35f)
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "kemer {0} A({1:0.0} {2:0.0}) B({3:0.0} {4:0.0}) boşluk {5:0.00} {6:0.00} tonoz farkı {7:0.00} açıklık {8:0.0}", i, A.x, A.z, B.x, B.z, g0, g1, off0, d.arches[i].span));
            }
            sb.AppendLine($"kemer {alive}, pencere {d.skylights.Length}");
            File.WriteAllText("Tools/tur_tavan.txt", sb.ToString());
        }

        // ------------------------------------------------------------------ Onarım

        const string RepairMeshPath = "Assets/_Project/Art/Generated/TavanOnarim_Meshes.asset";

        /// <summary>
        /// Sokak tavanındaki birleşim bozukluklarını onarır; dünyayı baştan kurmaz, istenildiği kadar çalıştırılabilir:
        /// - Tavan penceresi: kare kare kesilmiş deliğin kenarı tonoza uyan sıva halkasıyla kapanır, çerçeve tonoza uyar, camla arası bilezikle kapanır.
        /// - Kemer ve bordür: üst kenarları gerçek tonoz yüzeyini izler (tonozla arada boşluk ya da gömülme kalmaz), uçları duvara girer.
        /// - Silme (korniş): üst kenarı tonozun altında kalır (tonoz silmeyi yer yer yutuyordu).
        /// - Bedesten geçiş duvarı: altı ve üstü tavanların içine uzar (ince yarık kalmaz).
        /// </summary>
        [MenuItem("GrandBazaar/World/Harita Turu/3 Tavanı Onar")]
        public static void RepairCeilings()
        {
            var d = LoadVaults();
            var world = GameObject.Find(RootName).transform;
            var old = new Dictionary<string, Mesh>();
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(CutMeshPath))
                if (o is Mesh m && !old.ContainsKey(m.name)) old[m.name] = m;
            var meshes = new List<Mesh>();
            Physics.SyncTransforms();
            int arches = RepairArches(d, world, old, meshes);
            int cornices = RepairCornices(d, world, old, meshes);
            int windows = RepairSkylights(d, world, meshes);
            RepairSeams(d, world, meshes);
            RepairNiches(meshes);
            RepairTiles(d, world, meshes);
            SaveMeshes(meshes, RepairMeshPath);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            Debug.Log($"[Tavan] {arches} kemer, {cornices} silme, {windows} tavan penceresi onarıldı.");
        }

        static void Swap(Transform world, string group, Mesh mesh)
        {
            var mf = world.Find(group).GetComponentInChildren<MeshFilter>();
            mf.sharedMesh = mesh;
        }

        /// <summary>Eski mesh'in, verilen koşula uyan (atılacak) üçgenler dışındaki kısmını listelere kopyalar.</summary>
        static void CopyExcept(Mesh src, System.Func<Vector3, bool> drop, List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var sv = src.vertices; var su = src.uv; var st = src.triangles;
            var map = new Dictionary<int, int>();
            for (int i = 0; i < st.Length; i += 3)
            {
                if (drop((sv[st[i]] + sv[st[i + 1]] + sv[st[i + 2]]) / 3f)) continue;
                for (int k = 0; k < 3; k++)
                {
                    if (!map.TryGetValue(st[i + k], out int j)) { j = v.Count; map[st[i + k]] = j; v.Add(sv[st[i + k]]); uv.Add(su[st[i + k]]); }
                    t.Add(j);
                }
            }
        }

        static int RepairArches(VaultData d, Transform world, Dictionary<string, Mesh> old, List<Mesh> meshes)
        {
            var cut = LoadCut();
            var list = new List<(Vector3 a, Vector3 b, Vector3 across, Vector3 along, float span, float[] p)>();
            foreach (var arch in d.arches)
            {
                int n = arch.p.Length / 3;
                if (n < 3) continue;
                Vector3 a = new Vector3(arch.p[0], 0, arch.p[2]), b = new Vector3(arch.p[3 * n - 3], 0, arch.p[3 * n - 1]);
                if (!cut.Visible((a + b) / 2) || !VaultY((a + b) / 2, out _)) continue;
                Vector3 across = (b - a).normalized;
                list.Add((a, b, across, Vector3.Cross(Vector3.up, across).normalized, Vector3.Distance(a, b), arch.p));
            }
            System.Func<Vector3, bool> Near(float half) => c =>
            {
                foreach (var l in list)
                {
                    Vector3 r = c - l.a; r.y = 0;
                    float s = Vector3.Dot(r, l.across);
                    if (Mathf.Abs(Vector3.Dot(r, l.along)) < half && s > -0.6f && s < l.span + 0.6f) return true;
                }
                return false;
            };
            var kv = new List<Vector3>(); var ku = new List<Vector2>(); var kt = new List<int>();
            var bv = new List<Vector3>(); var bu = new List<Vector2>(); var bt = new List<int>();
            // bedesten kemerleri baştan kurulur (RepairHallArches)
            var halls = new List<HallFrame>();
            foreach (var h in d.halls) if (cut.Visible(new Vector3(h.cx, 0, h.cz))) halls.Add(new HallFrame(h));
            bool InHall(Vector3 c) { foreach (var f in halls) if (f.Contains(c.x, c.z, 0.5f)) return true; return false; }
            var nearArch = Near(ArchHalfWidth + 0.05f); var nearBand = Near(ArchHalfWidth + 0.45f);
            CopyExcept(old["Kemerler_0"], c => InHall(c) || nearArch(c), kv, ku, kt);
            CopyExcept(old["Bordurler_0"], c => InHall(c) || nearBand(c), bv, bu, bt);
            foreach (var f in halls) RepairHallArches(f, kv, ku, kt, bv, bu, bt);

            foreach (var l in list)
            {
                const float ext = 0.3f;   // uçlar duvarın içine girer
                int n = Mathf.Max(24, Mathf.CeilToInt((l.span + 2 * ext) / 0.2f));
                // verilen yan uzaklıktaki tonoz çizgisi (tonozun olmadığı uçta son değer sürer)
                float[] Line(float side)
                {
                    var y = new float[n + 1];
                    var ok = new bool[n + 1];
                    for (int k = 0; k <= n; k++)
                    {
                        Vector3 q = l.a + l.across * (-ext + (l.span + 2 * ext) * k / n) + l.along * side;
                        ok[k] = VaultY(q, out y[k]);
                        if (ok[k]) continue;
                        y[k] = GridY(d, q.x, q.z);   // tavan penceresinin deliği
                        ok[k] = y[k] > 4f;
                    }
                    for (int k = n / 2; k <= n; k++) if (!ok[k] && k > 0) y[k] = y[k - 1];
                    for (int k = n / 2; k >= 0; k--) if (!ok[k]) y[k] = y[k + 1];
                    return y;
                }
                float w = ArchHalfWidth;
                float[] front = Line(w), back = Line(-w), mid = Line(0f);
                var prof = new float[n + 1];
                for (int k = 0; k <= n; k++) prof[k] = Mathf.Min(mid[k], Mathf.Min(front[k], back[k]));
                for (int pass = 0; pass < 3; pass++)   // kemer içi düzgün bir eğri olsun
                {
                    var s = (float[])prof.Clone();
                    for (int k = 1; k < n; k++) s[k] = (prof[k - 1] + 2f * prof[k] + prof[k + 1]) / 4f;
                    prof = s;
                }
                Vector3 At(int k, float y) { Vector3 q = l.a + l.across * (-ext + (l.span + 2 * ext) * k / n); q.y = y; return q; }
                var inner = new Vector3[n + 1];
                var len = new float[n + 1];
                for (int k = 0; k <= n; k++)
                {
                    Vector3 p = At(k, prof[k]);
                    Vector3 tan = (At(Mathf.Min(n, k + 1), prof[Mathf.Min(n, k + 1)]) - At(Mathf.Max(0, k - 1), prof[Mathf.Max(0, k - 1)])).normalized;
                    Vector3 nor = new Vector3(0, 0, 0) - Vector3.Cross(l.along, tan).normalized;
                    if (nor.y > 0) nor = -nor;
                    inner[k] = p + nor * ArchDepth;
                    inner[k].y = Mathf.Max(inner[k].y, 4.74f);   // ayak silmenin üstüne otursun
                    len[k] = k == 0 ? 0 : len[k - 1] + Vector3.Distance(p, At(k - 1, prof[k - 1]));
                }
                // iki yandan gelen iç çizgi tepede birbirini geçmesin
                float half = (l.span + 2 * ext) / 2;
                for (int k = 0; k <= n; k++)
                {
                    float s = Vector3.Dot(inner[k] - l.a, l.across) + ext;
                    float over = k <= n / 2 ? s - half : half - s;
                    if (over > 0) inner[k] -= l.across * (k <= n / 2 ? over : -over);
                }
                for (int k = 0; k < n; k++)
                {
                    float u0 = len[k] / ArchStone, u1 = len[k + 1] / ArchStone;
                    Vector3 o = l.along * w;
                    const float into = 0.05f;   // üst kenar tonozun içinde
                    Quad(kv, ku, kt, At(k, front[k] + into) + o, At(k + 1, front[k + 1] + into) + o, inner[k + 1] + o, inner[k] + o, u0, u1, l.along);
                    Quad(kv, ku, kt, At(k, back[k] + into) - o, At(k + 1, back[k + 1] + into) - o, inner[k + 1] - o, inner[k] - o, u0, u1, -l.along);
                    Vector3 down = ((inner[k] + inner[k + 1]) * 0.5f - (At(k, prof[k]) + At(k + 1, prof[k + 1])) * 0.5f).normalized;
                    Quad(kv, ku, kt, inner[k] - o, inner[k + 1] - o, inner[k + 1] + o, inner[k] + o, u0, u1, down);
                }
                // bordür: tonoza yapışık, kendi yerindeki yüksekliği izler
                foreach (float side in new[] { 1f, -1f })
                {
                    const int strips = 2;
                    for (int j = 0; j < strips; j++)
                    {
                        float s0 = side * (w + 0.4f * j / strips), s1 = side * (w + 0.4f * (j + 1) / strips);
                        float[] y0 = Line(s0), y1 = Line(s1);
                        for (int k = 0; k < n; k++)
                        {
                            int i = bv.Count;
                            const float lift = 0.02f;
                            Vector3 a = At(k, y0[k] - lift) + l.along * s0, b = At(k + 1, y0[k + 1] - lift) + l.along * s0;
                            Vector3 c = At(k + 1, y1[k + 1] - lift) + l.along * s1, e = At(k, y1[k] - lift) + l.along * s1;
                            Quad(bv, bu, bt, a, b, c, e, len[k], len[k + 1], Vector3.down);
                            float v0 = 1f - (float)j / strips, v1 = 1f - (j + 1f) / strips;
                            bu[i] = new Vector2(len[k], v0); bu[i + 1] = new Vector2(len[k + 1], v0);
                            bu[i + 2] = new Vector2(len[k + 1], v1); bu[i + 3] = new Vector2(len[k], v1);
                        }
                    }
                }
            }
            var km = MakeMesh("Kemerler_0", kv, ku, kt); meshes.Add(km); Swap(world, "Kemerler", km);
            var bm = MakeMesh("Bordurler_0", bv, bu, bt); meshes.Add(bm); Swap(world, "Bordurler", bm);
            return list.Count;
        }

        /// <summary>
        /// Bedesten kemerleri: bölme kenarının gerçek profili (daire yayı) ve eşmerkezli iç yay. Gövdeler köşelerde birbirinin içinden
        /// düzgün geçer; kalem işi bantlar köşegende birleşir (başka kemerin gövdesine girmez). Çevre kemerleri 0,32 m içeridedir.
        /// </summary>
        static void RepairHallArches(HallFrame f, List<Vector3> kv, List<Vector2> ku, List<int> kt, List<Vector3> bv, List<Vector2> bu, List<int> bt)
        {
            const float inset = 0.32f, w = ArchHalfWidth, band = 0.28f;   // bant yatayda dar: kubbe eğiminde ~0,4 m görünür
            for (int dir = 0; dir < 2; dir++)
            {
                bool alongV = dir == 0;                 // kemer v boyunca uzanır, u sabittir
                int lines = alongV ? f.nu : f.nv, bays = alongV ? f.nv : f.nu;
                float bl = alongV ? f.bu : f.bv, bs = alongV ? f.bv : f.bu;         // çizgi aralığı, açıklık
                float fullL = alongV ? f.lu : f.lv, fullS = alongV ? f.lv : f.lu;
                Vector3 across = alongV ? f.v : f.u, side = alongV ? f.u : f.v;
                for (int i = 0; i <= lines; i++)
                for (int j = 0; j < bays; j++)
                {
                    int edge = i == 0 ? 1 : i == lines ? -1 : 0;                    // çevre kemeri: içeri yön
                    float line = -fullL / 2 + i * bl + edge * inset, s0 = -fullS / 2 + j * bs, half = bs / 2, mid = s0 + half;
                    float da = bl / 2 - (edge != 0 ? inset : 0f);
                    float R = Mathf.Sqrt(f.rd * f.rd - da * da), r = R - ArchDepth;
                    Vector3 P(float lat, float s, float y) => alongV ? f.World(line + lat, s, y) : f.World(s, line + lat, y);
                    // kubbe yüzeyi (bu açıklığın kendi bölmesinden)
                    float Dome(float lat, float s)
                    {
                        float l = Mathf.Clamp(line + lat, -fullL / 2 + 0.001f, fullL / 2 - 0.001f), q = Mathf.Clamp(s, s0 + 0.001f, s0 + bs - 0.001f);
                        return alongV ? f.Height(l, q) : f.Height(q, l);
                    }
                    const int n = 36;
                    var os = new float[n + 3]; var inS = new float[n + 3]; var inY = new float[n + 3]; var u = new float[n + 3];
                    float th0 = Mathf.Acos(Mathf.Min(1f, half / R));
                    for (int k = 0; k <= n; k++)
                    {
                        float th = Mathf.Lerp(th0, Mathf.PI - th0, (float)k / n);
                        os[k + 1] = mid - R * Mathf.Cos(th);
                        inS[k + 1] = mid - r * Mathf.Cos(th);
                        inY[k + 1] = f.spring + r * Mathf.Sin(th);
                        u[k + 1] = R * (th - Mathf.PI / 2f) / ArchStone + 100.25f;  // tepede taşın ortası
                    }
                    float InnerY(float off) => f.spring + Mathf.Sqrt(Mathf.Max(0f, r * r - (half - off) * (half - off)));
                    float footS = r, foot = f.spring - 0.06f;
                    if (edge != 0)
                    {
                        // çevre kemeri komşu gövdenin içinde biter: arada iç kemerin gövdesi, avlu köşesinde öteki çevre kemeri
                        float stop0 = j == 0 ? inset + w : w - 0.04f, stop1 = j == bays - 1 ? inset + w : w - 0.04f;
                        for (int k = 1; k <= n + 1; k++)
                        {
                            if (inS[k] < s0 + stop0) { inS[k] = s0 + stop0; inY[k] = InnerY(stop0); }
                            if (inS[k] > s0 + bs - stop1) { inS[k] = s0 + bs - stop1; inY[k] = InnerY(stop1); }
                        }
                    }
                    os[0] = s0; os[n + 2] = s0 + bs;
                    inS[0] = mid - footS; inS[n + 2] = mid + footS; inY[0] = inY[n + 2] = foot;
                    if (edge != 0) { inS[0] = inS[1]; inY[0] = inY[1]; inS[n + 2] = inS[n + 1]; inY[n + 2] = inY[n + 1]; }
                    float du = edge == 0 ? (inY[1] - foot) / ArchStone : 0.2f;
                    u[0] = u[1] - du; u[n + 2] = u[n + 1] + du;
                    for (int k = 0; k < n + 2; k++)
                    {
                        float Top(int q, float lat) => q == 0 || q == n + 2 ? (edge == 0 ? foot : inY[q]) : Dome(lat, os[q]) + 0.05f;
                        foreach (float sg in new[] { 1f, -1f })
                            Quad(kv, ku, kt, P(sg * w, os[k], Top(k, sg * w)), P(sg * w, os[k + 1], Top(k + 1, sg * w)),
                                 P(sg * w, inS[k + 1], inY[k + 1]), P(sg * w, inS[k], inY[k]), u[k], u[k + 1], side * sg);
                        Vector3 m = P(0, (inS[k] + inS[k + 1]) / 2, (inY[k] + inY[k + 1]) / 2);
                        Quad(kv, ku, kt, P(-w, inS[k], inY[k]), P(-w, inS[k + 1], inY[k + 1]), P(w, inS[k + 1], inY[k + 1]), P(w, inS[k], inY[k]),
                             u[k], u[k + 1], P(0, mid, f.spring) - m);
                    }
                    // iç (çevre) kemerin duvara gelen ucunun altı: konsol gibi geriye çekilir
                    if (edge == 0)
                        foreach (int end in new[] { -1, 1 })
                        {
                            if (end < 0 ? j > 0 : j < bays - 1) continue;
                            float inner = end < 0 ? inS[0] : inS[n + 2], wall = end < 0 ? s0 : s0 + bs, back = Mathf.Lerp(wall, inner, 0.35f), low = foot - 0.26f;
                            Quad(kv, ku, kt, P(-w, inner, foot), P(w, inner, foot), P(w, back, low), P(-w, back, low), 0.05f, 0.45f, Vector3.down - across * end);
                            foreach (float sg in new[] { 1f, -1f })
                                Quad(kv, ku, kt, P(sg * w, wall, foot), P(sg * w, inner, foot), P(sg * w, back, low), P(sg * w, wall, low), 0.05f, 0.45f, side * sg);
                        }

                    // avlu köşesi: iki çevre kemerinin birleştiği kare taşın altı, köşeye inen üçgen konsol (bir yönde kurulur)
                    if (edge != 0 && alongV)
                        foreach (int end in new[] { -1, 1 })
                        {
                            if (end < 0 ? j > 0 : j < bays - 1) continue;
                            const float q = inset + w;
                            float Y = InnerY(q), o = -edge * inset;     // o: avlu sınırının çizgiye göre yeri
                            float c0 = end < 0 ? s0 : s0 + bs, c1 = c0 - end * q;
                            Vector3 tip = P(o + edge * 0.03f, c0 - end * 0.03f, Mathf.Max(f.spring + 0.05f, Y - 1.1f));
                            Vector3 A = P(o + edge * q, c1, Y), B1 = P(o, c1, Y), B2 = P(o + edge * q, c0, Y);
                            Vector3 low = Vector3.down * 0.3f;
                            Quad(kv, ku, kt, B1, A, tip, tip, 0.05f, 0.45f, low - across * end);
                            Quad(kv, ku, kt, A, B2, tip, tip, 0.55f, 0.95f, low + side * edge);
                        }

                    // bantlar
                    foreach (float sg in new[] { 1f, -1f })
                    {
                        if (edge != 0 && sg != edge) continue;      // dış yanda kubbe yok
                        const int strips = 4, m = 40;
                        float e0 = j == 0 ? inset : 0f, e1 = j == bays - 1 ? inset : 0f;   // uçta çevre kemeri var
                        Vector3 B(float l, int k, out float len)
                        {
                            float a = s0 + l + e0, b = s0 + bs - l - e1, g = (1f - Mathf.Cos(Mathf.PI * k / m)) / 2f, s = Mathf.Lerp(a, b, g);
                            len = R * Mathf.Asin(Mathf.Clamp((s - mid) / R, -1f, 1f));
                            Vector3 p = P(sg * l, s, Dome(sg * l, s));
                            Vector3 c = P(sg * da, mid, f.spring);          // kürenin merkezi
                            return p + (c - p).normalized * 0.025f;
                        }
                        for (int q = 0; q < strips; q++)
                            for (int k = 0; k < m; k++)
                            {
                                float l0 = w + band * q / strips, l1 = w + band * (q + 1) / strips;
                                Vector3 a = B(l0, k, out float ua), b = B(l0, k + 1, out float ub), c = B(l1, k + 1, out float uc), e = B(l1, k, out float ue);
                                int at = bv.Count;
                                Quad(bv, bu, bt, a, b, c, e, 0, 1, P(sg * da, mid, f.spring) - a);
                                float v0 = 1f - (float)q / strips, v1 = 1f - (q + 1f) / strips;
                                bu[at] = new Vector2(ua, v0); bu[at + 1] = new Vector2(ub, v0); bu[at + 2] = new Vector2(uc, v1); bu[at + 3] = new Vector2(ue, v1);
                            }
                    }
                }
            }
        }

        static int RepairCornices(VaultData d, Transform world, Dictionary<string, Mesh> old, List<Mesh> meshes)
        {
            const float bottom = 4.72f, top = 5.06f, outV = 0.3f, ext = 0.15f, oldOut = 0.22f;
            var have = new HashSet<Vector2Int>();
            Vector2Int Key(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x * 50f), Mathf.RoundToInt(p.z * 50f));
            foreach (var p in old["Kornisler_0"].vertices) have.Add(Key(p));
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int count = 0;
            for (int i = 0; i + 5 < d.cornices.Length; i += 6)
            {
                var a = new Vector3(d.cornices[i], 0, d.cornices[i + 1]);
                var b = new Vector3(d.cornices[i + 2], 0, d.cornices[i + 3]);
                var n = new Vector3(d.cornices[i + 4], 0, d.cornices[i + 5]);
                var dir = (b - a).normalized;
                if (!have.Contains(Key(a - dir * ext + n * oldOut)) && !have.Contains(Key(b + dir * ext + n * oldOut))) continue;   // harita küçülürken kalkmış
                count++;
                a -= dir * ext; b += dir * ext;
                float len = Vector3.Distance(a, b);
                var o = n * outV;
                Vector3 lo = Vector3.up * bottom, hi = Vector3.up * top;
                Quad(v, uv, t, a + o + lo, b + o + lo, b + o + hi, a + o + hi, 0, len / 2f, n);
                Quad(v, uv, t, a + lo, b + lo, b + o + lo, a + o + lo, 0, len / 2f, Vector3.down);
                Quad(v, uv, t, a + o + hi, b + o + hi, b + hi, a + hi, 0, len / 2f, Vector3.up);
                // uç kapakları (köşeden bakınca içi görünmesin)
                Quad(v, uv, t, a + lo, a + o + lo, a + o + hi, a + hi, 0, outV / 2f, -dir);
                Quad(v, uv, t, b + lo, b + o + lo, b + o + hi, b + hi, 0, outV / 2f, dir);
            }
            var m = MakeMesh("Kornisler_0", v, uv, t);
            meshes.Add(m);
            Swap(world, "Kornisler", m);
            return count;
        }

        static int RepairSkylights(VaultData d, Transform world, List<Mesh> meshes)
        {
            // Bedesten'in kubbeleri kendi yüzeyinden, sokaklar ızgaradan
            HallFrame? hall = null;
            float Grid(float x, float z)
            {
                if (hall == null) return GridY(d, x, z);
                hall.Value.Local(x, z, out float a, out float b);
                return hall.Value.Height(a, b);
            }
            var plaster = world.Find("Tonozlar").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            int count = 0;
            foreach (Transform w in world.Find("TavanPencereleri"))
            {
                if (!w.name.StartsWith("Pencere")) continue;
                Vector3 c = w.position;
                hall = null;
                foreach (var h in d.halls)
                {
                    var f = new HallFrame(h);
                    if (f.Contains(c.x, c.z)) { hall = f; break; }
                }
                var frame = w.Find("Cerceve"); var sky = w.Find("Gok");
                if (frame == null || sky == null) continue;
                count++;
                const int seg = 40;
                const float r0 = 0.62f, r1 = 0.86f, r2 = 1.2f;
                float glass = sky.localPosition.y;

                Mesh Band(string name, float[] radii, System.Func<int, float, float, float> height, float uScale, bool worldUv)
                {
                    var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                    int rn = radii.Length;
                    for (int i = 0; i <= seg; i++)
                    {
                        float a = i * Mathf.PI * 2 / seg;
                        for (int k = 0; k < rn; k++)
                        {
                            float x = Mathf.Cos(a) * radii[k], z = Mathf.Sin(a) * radii[k];
                            v.Add(new Vector3(x, height(k, c.x + x, c.z + z), z));
                            uv.Add(worldUv ? new Vector2((c.x + x) / 4f, (c.z + z) / 4f) : new Vector2(i / (float)seg * uScale, k / (rn - 1f)));
                        }
                    }
                    for (int i = 0; i < seg; i++)
                        for (int k = 0; k < rn - 1; k++)
                        {
                            int p = i * rn + k, q = p + rn;
                            t.AddRange(new[] { p, p + 1, q + 1, p, q + 1, q });
                        }
                    return MakeMesh(name, v, uv, t);
                }

                // kesik kenarı kapatan sıva halkası
                var patch = Band($"PencereSiva_{count}", new[] { r0, 0.75f, 0.9f, 1.05f, r2 }, (k, x, z) => Grid(x, z) - (k == 4 ? 0.004f : 0.015f), 1f, true);
                FixWinding(patch, Vector3.down);
                meshes.Add(patch);
                var pt = w.Find("Siva");
                if (pt == null) pt = Child(w, "Siva", patch, plaster, Vector3.zero, Vector3.one).transform;
                pt.GetComponent<MeshFilter>().sharedMesh = patch;

                // çerçeve: dış kenar, alt yüz, iç bilezik (cama kadar); tek mesh
                var ring = Band($"PencereCerceve_{count}", new[] { r1, r1, r0, r0 },
                    (k, x, z) => k == 0 ? Grid(x, z) + 0.02f : k == 3 ? glass + 0.02f : Grid(x, z) - 0.09f, 8f, false);
                SplitBands(ring, seg, 4);
                meshes.Add(ring);
                frame.localPosition = Vector3.zero;
                frame.localScale = Vector3.one;
                frame.GetComponent<MeshFilter>().sharedMesh = ring;
            }
            return count;
        }

        /// <summary>Halka şeritlerini ayırır (keskin kenar), yüzleri içeri ve aşağı baktırır.</summary>
        static void SplitBands(Mesh m, int seg, int rn)
        {
            var sv = m.vertices; var su = m.uv;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int k = 0; k < rn - 1; k++)
                for (int i = 0; i < seg; i++)
                {
                    int p = i * rn + k, q = p + rn;
                    Vector3 mid = (sv[p] + sv[q + 1]) / 2f, radial = new Vector3(mid.x, 0, mid.z).normalized;
                    Vector3 face = k == 0 ? radial : k == 1 ? Vector3.down : -radial;
                    int o = v.Count;
                    Quad(v, uv, t, sv[p], sv[q], sv[q + 1], sv[p + 1], 0, 1, face);
                    // taş deseni alt yüzde; yan yüzler aynı taşın devamı
                    uv[o] = new Vector2(su[p].x, 0); uv[o + 1] = new Vector2(su[q].x, 0); uv[o + 2] = new Vector2(su[q].x, 1); uv[o + 3] = new Vector2(su[p].x, 1);
                }
            m.Clear();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        }

        /// <summary>
        /// Sokak çatısının dış kiremidi Bedesten'in geçiş duvarıyla aynı düzlemde bitiyordu, içeriden turuncu parçalar görünüyordu:
        /// kenar köşeleri duvarın 8 cm dışına alınır, köşeden içeri giren üçgenler atılır.
        /// </summary>
        static void RepairTiles(VaultData d, Transform world, List<Mesh> meshes)
        {
            const float gap = 0.08f;
            foreach (Transform c in world.Find("Tonozlar"))
            {
                var mf = c.GetComponent<MeshFilter>();
                if (!c.name.StartsWith("Kiremit_") || mf == null || mf.sharedMesh == null) continue;
                var v = mf.sharedMesh.vertices;
                bool touched = false;
                foreach (var h in d.halls)
                {
                    var f = new HallFrame(h);
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (!f.Contains(v[i].x, v[i].z, gap - 0.002f)) continue;
                        f.Local(v[i].x, v[i].z, out float a, out float b);
                        if (f.lu / 2 - Mathf.Abs(a) < f.lv / 2 - Mathf.Abs(b)) a = Mathf.Sign(a) * (f.lu / 2 + gap);
                        else b = Mathf.Sign(b) * (f.lv / 2 + gap);
                        v[i] = f.World(a, b, v[i].y);
                        touched = true;
                    }
                }
                bool repaired = AssetDatabase.GetAssetPath(mf.sharedMesh) == RepairMeshPath;
                if (!touched && !repaired) continue;
                var mesh = Object.Instantiate(mf.sharedMesh);
                mesh.name = mf.sharedMesh.name;
                mesh.vertices = v;
                var t = mesh.triangles; var keep = new List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3)
                {
                    bool cut = false;
                    for (int k = 0; k < 3 && !cut; k++)
                    {
                        Vector3 m = (v[t[i + k]] + v[t[i + (k + 1) % 3]]) / 2f;
                        foreach (var h in d.halls) cut |= new HallFrame(h).Contains(m.x, m.z, gap * 0.25f);
                    }
                    if (!cut) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                }
                mesh.triangles = keep.ToArray();
                mesh.RecalculateBounds();
                mf.sharedMesh = mesh;
                meshes.Add(mesh);
            }
        }

        /// <summary>Duvar nişlerinde dikdörtgen zemin ile yarım daire arasındaki ince ışık çizgisini kapatır (zemin 5 cm yukarı uzar).</summary>
        static void RepairNiches(List<Mesh> meshes)
        {
            const int box = 24, bay = box + 18 * 4;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
            {
                if (mf.sharedMesh == null || !mf.name.StartsWith("DuvarNis_") || mf.sharedMesh.vertexCount % bay != 0) continue;
                var mesh = Object.Instantiate(mf.sharedMesh);
                mesh.name = mf.sharedMesh.name;
                var v = mesh.vertices;
                for (int b = 0; b < v.Length; b += bay)
                {
                    float lo = float.MaxValue, spring = float.MaxValue;
                    for (int k = 0; k < box; k++) lo = Mathf.Min(lo, v[b + k].y);
                    for (int k = box; k < bay; k++) spring = Mathf.Min(spring, v[b + k].y);
                    for (int k = 0; k < box; k++) if (v[b + k].y > lo + 0.1f) v[b + k].y = spring + NicheLap;
                }
                mesh.vertices = v;
                mesh.RecalculateBounds();
                mf.sharedMesh = mesh;
                meshes.Add(mesh);
            }
        }

        static void RepairSeams(VaultData d, Transform world, List<Mesh> meshes)
        {
            var halls = world.Find("Bedestenler");
            for (int hi = 0; hi < d.halls.Length; hi++)
            {
                var hp = halls.Find("Bedesten_" + hi);
                if (hp == null) continue;
                Material inner = null, outer = null;
                for (int i = hp.childCount - 1; i >= 0; i--)
                {
                    var c = hp.GetChild(i);
                    if (c.name == "GecisDuvari") inner = c.GetComponent<Renderer>().sharedMaterial;
                    else if (c.name == "KubbeKursun_Kasnak") outer = c.GetComponent<Renderer>().sharedMaterial;
                    else continue;
                    Object.DestroyImmediate(c.gameObject);
                }
                BuildHallSeam(d, new HallFrame(d.halls[hi]), hp, inner, outer, null, meshes, hi);
                var kasnak = hp.Find("KubbeKursun_Kasnak");
                if (kasnak != null) kasnak.GetComponent<Renderer>().renderingLayerMask = 1u | ExteriorLayer;
            }
        }
    }
}
