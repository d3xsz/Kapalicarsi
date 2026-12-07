using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GrandBazaar.EditorTools
{
    /// <summary>Kodla model kurmak için yardımcı: pahlı kutu, dönel yüzey, eğri boru, çokgen. Malzeme başına bir alt mesh.</summary>
    public class PropMesh
    {
        readonly List<Material> mats = new List<Material>();
        readonly List<List<int>> tris = new List<List<int>>();
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public int Triangles => v.Count / 3;

        List<int> T(Material m)
        {
            int i = mats.IndexOf(m);
            if (i < 0) { i = mats.Count; mats.Add(m); tris.Add(new List<int>()); }
            return tris[i];
        }

        /// <summary>Üçgen; yönü normallerin toplamına göre ayarlanır.</summary>
        public void Tri(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
        {
            Vector3 g = Vector3.Cross(b - a, c - a);
            if (g.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(g, na + nb + nc) < 0) { (b, c) = (c, b); (nb, nc) = (nc, nb); }
            var t = T(m);
            int o = v.Count;
            v.Add(a); v.Add(b); v.Add(c); n.Add(na); n.Add(nb); n.Add(nc);
            t.Add(o); t.Add(o + 1); t.Add(o + 2);
        }

        /// <summary>Düz gölgeli çokgen (dışbükey); outward: bakması gereken yön.</summary>
        public void Poly(Material m, Vector3 outward, params Vector3[] p)
        {
            Vector3 nor = Vector3.zero;
            for (int i = 1; i + 1 < p.Length; i++) nor += Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]);
            nor = nor.sqrMagnitude > 1e-16f ? nor / nor.magnitude : Vector3.up;
            if (Vector3.Dot(nor, outward) < 0) nor = -nor;
            for (int i = 1; i + 1 < p.Length; i++) Tri(m, p[0], p[i], p[i + 1], nor, nor, nor);
        }

        public void Box(Material m, Vector3 c, Vector3 size, Quaternion? rot = null, float bevel = 0.01f)
        {
            Quaternion q = rot ?? Quaternion.identity;
            Vector3 h = size / 2f;
            float b = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.6f);
            Vector3 P(int corner, int axis)
            {
                var p = new Vector3();
                for (int k = 0; k < 3; k++) p[k] = ((corner >> k & 1) == 0 ? -1 : 1) * (h[k] - (k == axis ? 0 : b));
                return c + q * p;
            }
            Vector3 S(int corner, params int[] axes)
            {
                var p = new Vector3();
                foreach (int k in axes) p[k] = (corner >> k & 1) == 0 ? -1 : 1;
                return q * p;
            }
            for (int ax = 0; ax < 3; ax++)
            {
                int i = (ax + 1) % 3, j = (ax + 2) % 3;
                for (int s = 0; s < 2; s++)
                {
                    int o = s << ax;
                    Poly(m, S(o, ax), P(o, ax), P(o | 1 << i, ax), P(o | 1 << i | 1 << j, ax), P(o | 1 << j, ax));
                }
                for (int s = 0; s < 4; s++)   // ax boyunca uzanan kenarlar
                {
                    int o = (s & 1) << i | (s >> 1) << j, e = o | 1 << ax;
                    Poly(m, S(o, i, j), P(o, i), P(e, i), P(e, j), P(o, j));
                }
            }
            for (int k = 0; k < 8; k++) Poly(m, S(k, 0, 1, 2), P(k, 0), P(k, 1), P(k, 2));
        }

        /// <summary>Dönel yüzey (yerel Y ekseni). Profil aşağıdan yukarı verilirse yüz dışarı bakar. seg 8 ve altı köşelidir.</summary>
        public void Lathe(Material m, Matrix4x4 x, int seg, params (float r, float y)[] p)
        {
            bool flat = seg <= 8;
            for (int k = 0; k + 1 < p.Length; k++)
            {
                float dr = p[k + 1].r - p[k].r, dy = p[k + 1].y - p[k].y;
                if (Mathf.Abs(dr) + Mathf.Abs(dy) < 1e-6f) continue;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * 2 * i / seg, a1 = Mathf.PI * 2 * (i + 1) / seg, am = (a0 + a1) / 2;
                    Vector3 D(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Vector3 N(float a) => x.MultiplyVector((D(a) * dy + Vector3.down * dr) / Mathf.Sqrt(dy * dy + dr * dr)).normalized;
                    Vector3 V(float a, int q) => x.MultiplyPoint3x4(D(a) * p[q].r + Vector3.up * p[q].y);
                    Vector3 n0 = flat ? N(am) : N(a0), n1 = flat ? N(am) : N(a1);
                    Tri(m, V(a0, k), V(a1, k), V(a1, k + 1), n0, n1, n1);
                    Tri(m, V(a0, k), V(a1, k + 1), V(a0, k + 1), n0, n1, n0);
                }
            }
        }

        public void Sphere(Material m, Vector3 c, Vector3 r, int seg = 12)
        {
            const int rows = 8;
            Vector3 D(int i, int k)
            {
                float a = Mathf.PI * 2 * i / seg, b = -Mathf.PI / 2 + Mathf.PI * k / rows;
                return new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
            }
            Vector3 P(Vector3 d) => c + Vector3.Scale(d, r);
            for (int k = 0; k < rows; k++)
                for (int i = 0; i < seg; i++)
                {
                    Vector3 a = D(i, k), b = D(i + 1, k), e = D(i + 1, k + 1), f = D(i, k + 1);
                    Tri(m, P(a), P(b), P(e), a, b, e);
                    Tri(m, P(a), P(e), P(f), a, e, f);
                }
        }

        /// <summary>Eğri boru; closed: halka.</summary>
        public void Tube(Material m, IList<Vector3> p, float radius, int seg = 6, bool closed = false, float endRadius = -1f)
        {
            int c = p.Count;
            if (endRadius < 0) endRadius = radius;
            Vector3 Tan(int i) => closed ? (p[(i + 1) % c] - p[(i + c - 1) % c]).normalized : (p[Mathf.Min(c - 1, i + 1)] - p[Mathf.Max(0, i - 1)]).normalized;
            var side = new Vector3[c];
            Vector3 s0 = Vector3.Cross(Tan(0), Mathf.Abs(Tan(0).y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            for (int i = 0; i < c; i++) { s0 = Vector3.ProjectOnPlane(s0, Tan(i)).normalized; side[i] = s0; }
            Vector3 N(int i, int k) { float a = Mathf.PI * 2 * k / seg; return side[i] * Mathf.Cos(a) + Vector3.Cross(Tan(i), side[i]) * Mathf.Sin(a); }
            float R(int i) => Mathf.Lerp(radius, endRadius, c > 1 ? i / (c - 1f) : 0);
            for (int i = 0; i < (closed ? c : c - 1); i++)
            {
                int j = (i + 1) % c;
                for (int k = 0; k < seg; k++)
                {
                    Vector3 a = N(i, k), b = N(i, k + 1), d = N(j, k + 1), e = N(j, k);
                    Vector3 A = p[i] + a * R(i), B = p[i] + b * R(i), D = p[j] + d * R(j), E = p[j] + e * R(j);
                    Tri(m, A, B, D, a, b, d);
                    Tri(m, A, D, E, a, d, e);
                }
            }
            if (closed) return;
            foreach (int i in new[] { 0, c - 1 })
            {
                var ring = new Vector3[seg];
                for (int k = 0; k < seg; k++) ring[k] = p[i] + N(i, k) * R(i);
                Poly(m, i == 0 ? -Tan(0) : Tan(i), ring);
            }
        }

        public GameObject Make(string name, Transform parent, List<Mesh> save)
        {
            // aynı yer ve normaldeki köşeler birleşir (dosya ve bellek küçülür)
            var map = new Dictionary<(Vector3, Vector3), int>();
            var wv = new List<Vector3>(); var wn = new List<Vector3>();
            var index = new int[v.Count];
            for (int i = 0; i < v.Count; i++)
            {
                if (!map.TryGetValue((v[i], n[i]), out int k)) { k = wv.Count; map[(v[i], n[i])] = k; wv.Add(v[i]); wn.Add(n[i]); }
                index[i] = k;
            }
            var mesh = new Mesh { name = name, indexFormat = wv.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(wv);
            mesh.SetNormals(wn);
            mesh.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i].ConvertAll(t => index[t]), i);
            mesh.RecalculateBounds();
            save.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats.ToArray();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------------ Ortak

        public const string Dir = "Assets/_Project/Resources/Model";

        public static Matrix4x4 At(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));
        public static Matrix4x4 At(Vector3 p, Quaternion q) => Matrix4x4.TRS(p, q, Vector3.one);

        public static Material Mat(string name, Color color, float metallic, float smooth, float glow = 0.06f)
        {
            string path = $"Assets/_Project/Resources/Malzeme/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Existing("M_SandikIsaret"));   // build'e giren shader varyantı
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            // karanlık sokakta tamamen kararmasın: kendi renginde çok hafif ışıma
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", color * glow);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Existing(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Resources/Malzeme/{name}.mat");

        public static void Save(string name, GameObject root, List<Mesh> meshes)
        {
            Directory.CreateDirectory(Dir);
            string path = $"{Dir}/{name}_Mesh.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(meshes[0], path);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], path);
            PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/{name}.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
        }
    }
}
