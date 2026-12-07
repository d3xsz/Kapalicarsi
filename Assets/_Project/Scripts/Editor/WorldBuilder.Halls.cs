using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Bedestenler (Cevahir ve Sandal): avlu, ayaklar üzerinde yelken tonozlu kubbe bölmelerine ayrılır.
    /// - Her bölme: küre parçası (pandantifli kubbe benzeri), tepesinde ışık penceresi.
    /// - Bölme kenarları: ayaktan ayağa kırmızı-beyaz kemer (çevredekiler duvara dayanır).
    /// - Ayaklar: taş, kaide ve başlıklı; çarpıştırıcı + NavMesh oyma (oynanışta gerçek engel).
    /// - Avlu sınırı ile sokak tonozu arasındaki boşluk geçiş duvarıyla kapatılır.
    /// Bölme sayısı Tools/vault_build.py'de (Cevahir 3x5 = 15 kubbe / 8 ayak, Sandal 5x4 = 20 kubbe / 12 ayak).
    /// </summary>
    public static partial class WorldBuilder
    {
        const float PierSize = 1.3f;
        const float HallStep = 0.3f;

        struct HallFrame
        {
            public Vector3 c, u, v;
            public float lu, lv, bu, bv, ax, az, rd, spring;
            public int nu, nv;

            public HallFrame(Hall h)
            {
                c = new Vector3(h.cx, 0, h.cz);
                u = new Vector3(h.ux, 0, h.uz).normalized;
                v = new Vector3(-u.z, 0, u.x);
                lu = h.lu; lv = h.lv; nu = h.nu; nv = h.nv; spring = h.spring;
                bu = lu / nu; bv = lv / nv; ax = bu / 2; az = bv / 2;
                rd = Mathf.Sqrt(ax * ax + az * az);
            }

            public Vector3 World(float a, float b, float y) => c + u * a + v * b + Vector3.up * y;

            public void Local(float x, float z, out float a, out float b)
            {
                var d = new Vector3(x, 0, z) - c;
                a = Vector3.Dot(d, u);
                b = Vector3.Dot(d, v);
            }

            public bool Contains(float x, float z, float margin = 0f)
            {
                Local(x, z, out float a, out float b);
                return Mathf.Abs(a) <= lu / 2 + margin && Mathf.Abs(b) <= lv / 2 + margin;
            }

            /// <summary>Yelken tonoz: bölme merkezli, yarıçapı bölme yarı köşegeni olan küre.</summary>
            public float Height(float a, float b)
            {
                int i = Mathf.Clamp(Mathf.FloorToInt((a + lu / 2) / bu), 0, nu - 1);
                int j = Mathf.Clamp(Mathf.FloorToInt((b + lv / 2) / bv), 0, nv - 1);
                float dx = a - (-lu / 2 + (i + 0.5f) * bu);
                float dz = b - (-lv / 2 + (j + 0.5f) * bv);
                return spring + Mathf.Sqrt(Mathf.Max(0f, rd * rd - dx * dx - dz * dz));
            }

            public Vector2 BayCenter(int i, int j) => new Vector2(-lu / 2 + (i + 0.5f) * bu, -lv / 2 + (j + 0.5f) * bv);
        }

        static bool InAnyHall(VaultData d, float x, float z)
        {
            if (d.halls == null) return false;
            foreach (var h in d.halls) if (new HallFrame(h).Contains(x, z, 0.5f)) return true;
            return false;
        }

        static bool AllInHall(VaultData d, int i, int j)
        {
            if (d.halls == null) return false;
            foreach (var h in d.halls)
            {
                var f = new HallFrame(h);
                bool all = true;
                for (int k = 0; k < 4 && all; k++)
                {
                    float x = d.originX + (i + (k & 1)) * d.cell, z = d.originZ + (j + (k >> 1)) * d.cell;
                    all = f.Contains(x, z);
                }
                if (all) return true;
            }
            return false;
        }

        /// <summary>Bedesten içine düşen sokak tavanı köşesini en yakın avlu kenarına taşır.</summary>
        static bool SnapOutOfHall(VaultData d, ref float x, ref float z, out Vector3 outward)
        {
            outward = Vector3.zero;
            if (d.halls == null) return false;
            foreach (var h in d.halls)
            {
                var f = new HallFrame(h);
                f.Local(x, z, out float a, out float b);
                float da = f.lu / 2 - Mathf.Abs(a), db = f.lv / 2 - Mathf.Abs(b);
                if (da < 0 || db < 0) continue;
                if (da < db) { a = Mathf.Sign(a) * f.lu / 2; outward = f.u * Mathf.Sign(a); }
                else { b = Mathf.Sign(b) * f.lv / 2; outward = f.v * Mathf.Sign(b); }
                var w = f.World(a, b, 0);
                x = w.x; z = w.z;
                return true;
            }
            return false;
        }

        /// <summary>Sokak tavanı yüksekliği (bilinear; tavan olmayan yer blok üstü sayılır).</summary>
        static float StreetHeight(VaultData d, float x, float z)
        {
            int vc = d.cols + 1;
            float fx = Mathf.Clamp((x - d.originX) / d.cell, 0, d.cols - 0.001f);
            float fz = Mathf.Clamp((z - d.originZ) / d.cell, 0, d.rows - 0.001f);
            int i = (int)fx, j = (int)fz;
            float tx = fx - i, tz = fz - j;
            float S(int a, int b) { float hh = d.heights[b * vc + a]; return hh < 0 ? d.@base : Mathf.Max(d.@base, hh); }
            return Mathf.Lerp(Mathf.Lerp(S(i, j), S(i + 1, j), tx), Mathf.Lerp(S(i, j + 1), S(i + 1, j + 1), tx), tz);
        }

        static void BuildHalls(VaultData d, Transform root, Mats mats, List<Mesh> meshes)
        {
            if (d.halls == null || d.halls.Length == 0) return;
            var parent = new GameObject("Bedestenler").transform;
            parent.SetParent(root, false);
            var arches = new List<Arch>(d.arches);
            var lamps = new List<Lamp>(d.lamps);
            var skies = new List<Sky>(d.skylights);
            var ayak = Lit("M_Ayak", TexDir + "T_Siva.png", new Color(0.74f, 0.72f, 0.68f), 0.12f);
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var cyl = Resources.GetBuiltinResource<Mesh>("New-Cylinder.fbx");
            var sph = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");

            int hi = 0;
            foreach (var h in d.halls)
            {
                var f = new HallFrame(h);
                var hp = new GameObject(hi == 0 ? "Bedesten_0" : "Bedesten_" + hi).transform;
                hp.SetParent(parent, false);
                const float oculusR = 0.7f;

                // --- kubbe yüzeyi (bölme kenarları ızgara çizgisine denk gelir)
                var xs = Axis(f.lu, f.nu);
                var zs = Axis(f.lv, f.nv);
                var verts = new List<Vector3>();
                var uvs = new List<Vector2>();
                var tris = new List<int>();
                for (int j = 0; j < zs.Count; j++)
                for (int i = 0; i < xs.Count; i++)
                {
                    verts.Add(f.World(xs[i], zs[j], f.Height(xs[i], zs[j])));
                    uvs.Add(new Vector2(xs[i] / 4f, zs[j] / 4f));
                }
                for (int j = 0; j < zs.Count - 1; j++)
                for (int i = 0; i < xs.Count - 1; i++)
                {
                    float ca = (xs[i] + xs[i + 1]) / 2, cb = (zs[j] + zs[j + 1]) / 2;
                    if (NearOculus(f, ca, cb, oculusR)) continue;
                    int a = j * xs.Count + i, b = a + 1, c = a + xs.Count + 1, e = a + xs.Count;
                    tris.AddRange(new[] { a, b, c, a, c, e });
                }
                var inner = MakeMesh($"Kubbe_{hi}", verts, uvs, tris);
                FixWinding(inner, Vector3.down);
                meshes.Add(inner);
                var ig = Spawn("Kubbeler", hp, inner, mats.tonoz, ShadowCastingMode.Off);
                ig.AddComponent<MeshCollider>().sharedMesh = inner;

                var outerV = new List<Vector3>();
                foreach (var p in verts) outerV.Add(p + Vector3.up * 0.3f);
                var outer = MakeMesh($"KubbeKursun_{hi}", outerV, uvs, new List<int>(tris));
                FixWinding(outer, Vector3.up);
                meshes.Add(outer);
                Spawn("KubbeKursun", hp, outer, mats.kursun, ShadowCastingMode.Off);

                // --- ışık pencereleri (her kubbenin tepesinde)
                for (int i = 0; i < f.nu; i++)
                for (int j = 0; j < f.nv; j++)
                {
                    var bc = f.BayCenter(i, j);
                    var w = f.World(bc.x, bc.y, 0);
                    skies.Add(new Sky { x = w.x, z = w.z, y = f.spring + f.rd, r = oculusR });
                    // dışarıdan görünen fener (kurşun kaplı küçük silindir + başlık)
                    float top = f.spring + f.rd + 0.3f;
                    var lantern = new GameObject($"Fener_{i}_{j}").transform;
                    lantern.SetParent(hp, false);
                    lantern.position = new Vector3(w.x, top, w.z);
                    Child(lantern, "Govde", cyl, mats.kursun, new Vector3(0, 0.45f, 0), new Vector3(1.5f, 0.35f, 1.5f));
                    Child(lantern, "Kapak", sph, mats.kursun, new Vector3(0, 0.8f, 0), new Vector3(1.6f, 0.7f, 1.6f));
                    Child(lantern, "Alem", cyl, mats.kursun, new Vector3(0, 1.25f, 0), new Vector3(0.08f, 0.2f, 0.08f));
                }

                // --- kemerler: tüm bölme kenarları (u ve v yönünde)
                for (int i = 0; i <= f.nu; i++)
                    for (int j = 0; j < f.nv; j++)
                        arches.Add(EdgeArch(f, true, -f.lu / 2 + i * f.bu + Inset(i, f.nu), -f.lv / 2 + j * f.bv, f.bv,
                            i > 0 && i < f.nu, lamps, (i + j) % 2 == 0));
                for (int j = 0; j <= f.nv; j++)
                    for (int i = 0; i < f.nu; i++)
                        arches.Add(EdgeArch(f, false, -f.lv / 2 + j * f.bv + Inset(j, f.nv), -f.lu / 2 + i * f.bu, f.bu,
                            j > 0 && j < f.nv, lamps, false));

                // --- ayaklar
                var piersRoot = new GameObject("Ayaklar").transform;
                piersRoot.SetParent(hp, false);
                for (int k = 0; k + 1 < h.piers.Length; k += 2)
                {
                    var pos = new Vector3(h.piers[k], 0, h.piers[k + 1]);
                    var pier = new GameObject($"Ayak_{k / 2:00}");
                    pier.transform.SetParent(piersRoot, false);
                    pier.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(f.v, Vector3.up));
                    Child(pier.transform, "Govde", cube, ayak, new Vector3(0, f.spring / 2, 0), new Vector3(PierSize, f.spring, PierSize));
                    Child(pier.transform, "Kaide", cube, ayak, new Vector3(0, 0.2f, 0), new Vector3(PierSize + 0.3f, 0.4f, PierSize + 0.3f));
                    Child(pier.transform, "Baslik", cube, mats.korinis, new Vector3(0, f.spring - 0.18f, 0), new Vector3(PierSize + 0.35f, 0.36f, PierSize + 0.35f));
                    var col = pier.AddComponent<BoxCollider>();
                    col.center = new Vector3(0, f.spring / 2, 0);
                    col.size = new Vector3(PierSize + 0.3f, f.spring, PierSize + 0.3f);
                    var obs = pier.AddComponent<NavMeshObstacle>();
                    obs.shape = NavMeshObstacleShape.Box;
                    obs.center = col.center;
                    obs.size = col.size;
                    obs.carving = true;
                    obs.carveOnlyStationary = true;
                    pier.isStatic = true;
                }

                // --- avlu sınırı ile sokak tonozu arası geçiş duvarı (iki yüzlü)
                BuildHallSeam(d, f, hp, mats.tonoz, mats.kursun, mats.kemer, meshes, hi);
                hi++;
            }

            d.arches = arches.ToArray();
            d.lamps = lamps.ToArray();
            d.skylights = skies.ToArray();
        }

        /// <summary>Çevre kemerleri dışarı taşmasın diye kemer yarı genişliği kadar içeri alınır.</summary>
        static float Inset(int index, int count) => index == 0 ? 0.32f : index == count ? -0.32f : 0f;

        /// <summary>Bölme sınırlarını içeren eksen koordinatları (her bölme ~HallStep aralıkla).</summary>
        static List<float> Axis(float length, int bays)
        {
            var list = new List<float>();
            float bay = length / bays;
            int per = Mathf.Max(4, Mathf.CeilToInt(bay / HallStep));
            for (int i = 0; i < bays; i++)
                for (int k = 0; k < per; k++)
                    list.Add(-length / 2 + i * bay + bay * k / per);
            list.Add(length / 2);
            return list;
        }

        static bool NearOculus(HallFrame f, float a, float b, float r)
        {
            for (int i = 0; i < f.nu; i++)
            for (int j = 0; j < f.nv; j++)
            {
                var bc = f.BayCenter(i, j);
                if ((bc.x - a) * (bc.x - a) + (bc.y - b) * (bc.y - b) < r * r) return true;
            }
            return false;
        }

        /// <summary>
        /// Bölme kenarı boyunca kemer. alongU: kenar sabit u'da (v boyunca uzanır).
        /// fixedCoord: sabit eksen değeri, start: diğer eksende başlangıç, span: kenar boyu.
        /// </summary>
        static Arch EdgeArch(HallFrame f, bool alongU, float fixedCoord, float start, float span, bool inner,
                             List<Lamp> lamps, bool lamp)
        {
            const int seg = 24;
            var p = new float[(seg + 1) * 3];
            for (int k = 0; k <= seg; k++)
            {
                float s = start + span * k / seg;
                // kenarı bölmenin içinden örnekle (tam sınırda iki bölme aynı yüksekliği verir)
                float a = alongU ? fixedCoord : s, b = alongU ? s : fixedCoord;
                float ha = alongU ? Mathf.Clamp(a, -f.lu / 2 + 0.001f, f.lu / 2 - 0.001f) : a;
                float hb = alongU ? b : Mathf.Clamp(b, -f.lv / 2 + 0.001f, f.lv / 2 - 0.001f);
                float y = f.Height(ha, hb);
                var w = f.World(a, b, y);
                p[3 * k] = w.x; p[3 * k + 1] = w.y; p[3 * k + 2] = w.z;
            }
            if (inner && lamp)
            {
                int m = seg / 2;
                lamps.Add(new Lamp { x = p[3 * m], y = p[3 * m + 1], z = p[3 * m + 2] });
            }
            return new Arch { p = p, span = span };
        }

        const string HallSeamMeshPath = "Assets/_Project/Art/Generated/BedestenGecis_Meshes.asset";

        /// <summary>Bedesten kenarındaki geçiş duvarlarını (sokak tonozu ile kubbe arası) dünyayı baştan kurmadan yeniden kurar.</summary>
        [MenuItem("GrandBazaar/World/Bedesten Geçişlerini Yeniden Kur")]
        public static void RebuildHallSeams()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
            var halls = GameObject.Find("Bedestenler");
            if (json == null || halls == null) { Debug.LogError("[Bedesten] Veri ya da bedestenler yok."); return; }
            var d = JsonUtility.FromJson<VaultData>(json.text);
            var mats = Materials();
            var meshes = new List<Mesh>();
            for (int hi = 0; hi < d.halls.Length; hi++)
            {
                var hp = halls.transform.Find("Bedesten_" + hi);
                if (hp == null) continue;
                for (int i = hp.childCount - 1; i >= 0; i--)
                {
                    var c = hp.GetChild(i);
                    if (c.name == "GecisDuvari" || c.name == "KubbeKursun_Kasnak" || c.name == "GecisKemer") Object.DestroyImmediate(c.gameObject);
                }
                BuildHallSeam(d, new HallFrame(d.halls[hi]), hp, mats.tonoz, mats.kursun, mats.kemer, meshes, hi);
                var kasnak = hp.Find("KubbeKursun_Kasnak");
                if (kasnak != null) kasnak.GetComponent<Renderer>().renderingLayerMask = 1u | ExteriorLayer;   // güneş alan dış katman
            }
            SaveMeshes(meshes, HallSeamMeshPath);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(halls.scene);
        }

        static readonly float[] LidSteps = { -0.6f, -0.3f, 0f, 0.02f, 0.35f, 0.7f, 1.05f };

        static void BuildHallSeam(VaultData d, HallFrame f, Transform parent, Material mat, Material outerMat, Material archMat, List<Mesh> meshes, int hi)
        {
            var ov = new List<Vector3>(); var ouv = new List<Vector2>(); var ot = new List<int>();
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            int vc = d.cols + 1;
            float Street(float x, float z) => StreetHeight(d, x, z);

            // dört kenar: (sabit eksen, işaret)
            for (int side = 0; side < 4; side++)
            {
                bool uSide = side < 2;
                float sign = side % 2 == 0 ? 1 : -1;
                float fixedC = (uSide ? f.lu : f.lv) / 2 * sign;
                float len = uSide ? f.lv : f.lu;
                int n = Mathf.CeilToInt(len / 0.25f);
                Vector3 outward = (uSide ? f.u : f.v) * sign;
                for (int k = 0; k < n; k++)
                {
                    float s0 = -len / 2 + len * k / n, s1 = -len / 2 + len * (k + 1) / n;
                    Vector3 P(float s, out float lo, out float hiY, out float roof, out bool low)
                    {
                        float a = uSide ? fixedC : s, b = uSide ? s : fixedC;
                        float inA = uSide ? fixedC - sign * 0.001f : a, inB = uSide ? b : fixedC - sign * 0.001f;
                        float dome = f.Height(inA, inB);
                        var w = f.World(a, b, 0);
                        var o = w + outward * 0.6f;
                        float street = Street(o.x, o.z);
                        lo = Mathf.Min(dome, street);
                        hiY = Mathf.Max(dome, street);
                        // tavanların içine uzasın: iki ızgara aynı noktalardan geçmediği için arada ince yarık kalıyordu
                        if (hiY - lo > 0.02f) { hiY += 0.2f; if (lo > d.@base + 0.15f) lo -= 0.15f; }
                        roof = Mathf.Min(dome, street) + 0.3f;   // dışarıdan görünen çatının kotu
                        low = dome < street;
                        return w;
                    }
                    var w0 = P(s0, out float lo0, out float hi0, out float r0, out bool low0);
                    var w1 = P(s1, out float lo1, out float hi1, out float r1, out bool low1);
                    // iki tavanın 15 cm üstünde, birleşme çizgisini örten saçak: yarıktan gök değil sıva görünür
                    Vector3 Lid(float s, float off)
                    {
                        float a = uSide ? fixedC : s, b = uSide ? s : fixedC;
                        var q = f.World(a, b, 0) + outward * off;
                        var far = q + outward * Mathf.Max(0f, 0.6f - off);   // avlu içindeki ızgara boş, yüksekliği dışarıdan al
                        float y = off > 0 ? Mathf.Max(Street(q.x, q.z), Street(far.x, far.z))
                            : uSide ? f.Height(fixedC + sign * Mathf.Min(off, -0.001f), b) : f.Height(a, fixedC + sign * Mathf.Min(off, -0.001f));
                        return q + Vector3.up * (y + 0.15f);
                    }
                    for (int m = 0; m < LidSteps.Length - 1; m++)
                    {
                        if (LidSteps[m] == 0f) continue;   // iki yaka arasını duvar kapatıyor
                        Quad(v, uv, t, Lid(s0, LidSteps[m]), Lid(s1, LidSteps[m]), Lid(s1, LidSteps[m + 1]), Lid(s0, LidSteps[m + 1]), s0 / 4f, s1 / 4f, Vector3.down);
                    }
                    if (hi0 - lo0 < 0.02f && hi1 - lo1 < 0.02f) continue;
                    Vector3 a0 = w0 + Vector3.up * lo0, a1 = w1 + Vector3.up * lo1, b1 = w1 + Vector3.up * hi1, b0 = w0 + Vector3.up * hi0;
                    Quad(v, uv, t, a0, a1, b1, b0, s0 / 4f, s1 / 4f, -outward);
                    Quad(v, uv, t, a0, a1, b1, b0, s0 / 4f, s1 / 4f, outward);
                    // kurşun yüz yalnız çatının üstünde kalan parçada: aşağı inerse içeriden güneşli beyaz bir çizgi görünüyordu
                    if (hi0 <= r0 && hi1 <= r1) continue;
                    Vector3 ext = low0 && low1 ? -outward : outward, off = ext * 0.02f;
                    Vector3 c0 = w0 + Vector3.up * Mathf.Min(r0, hi0) + off, c1 = w1 + Vector3.up * Mathf.Min(r1, hi1) + off;
                    Quad(ov, ouv, ot, c0, c1, b1 + off, b0 + off, s0 / 4f, s1 / 4f, ext);
                }
            }
            if (t.Count == 0) return;
            var mesh = MakeMesh($"KubbeGecis_{hi}", v, uv, t);
            meshes.Add(mesh);
            Spawn("GecisDuvari", parent, mesh, mat, ShadowCastingMode.Off);
            // dış yüz: kurşun kaplı kasnak (kuşbakışı görünüm)
            var omesh = MakeMesh($"KubbeKasnak_{hi}", ov, ouv, ot);
            meshes.Add(omesh);
            Spawn("KubbeKursun_Kasnak", parent, omesh, outerMat, ShadowCastingMode.Off);
        }
    }
}
