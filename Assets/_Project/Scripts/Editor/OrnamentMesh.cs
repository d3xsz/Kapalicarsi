using System.Collections.Generic;
using UnityEngine;

namespace GrandBazaar.EditorTools
{
    /// <summary>Düz bir yüzün üstüne işlenen süsler (satıcı masası ve tezgâhlar aynı dili kullanır). o: yüzdeki köşe, r/u/n: sağ, yukarı, dışarı.</summary>
    public struct Face
    {
        public Vector3 o, r, u, n;
        public Face(Vector3 origin, Vector3 right, Vector3 normal) { o = origin; r = right.normalized; u = Vector3.up; n = normal.normalized; }
        public Vector3 P(float x, float y, float z = 0f) => o + r * x + u * y + n * z;
    }

    public static class OrnamentMesh
    {
        /// <summary>Sivri kemerli ince çerçeve.</summary>
        public static List<Vector2> Arch(float cx, float half, float y0, float spring, float apex)
        {
            var p = new List<Vector2> { new Vector2(cx - half, y0) };
            const int K = 8;
            for (int k = 0; k <= K; k++)
            {
                float u = Mathf.Lerp(-1, 1, k / (float)K), f = Mathf.Abs(u);
                p.Add(new Vector2(cx + u * half, spring + (apex - spring) * (1f - f) * (1f + 0.9f * f)));
            }
            p.Add(new Vector2(cx + half, y0));
            return p;
        }

        public static void Line(PropMesh m, Material mat, Face f, List<Vector2> p, float z, float radius, bool closed = true)
        {
            var q = new List<Vector3>();
            foreach (Vector2 v in p) q.Add(f.P(v.x, v.y, z));
            m.Tube(mat, q, radius, 4, closed);
        }

        /// <summary>Kemerin içini dolduran düz yüz (dışbükey sayılır).</summary>
        public static void Fill(PropMesh m, Material mat, Face f, List<Vector2> p, float z)
        {
            Vector2 c = Vector2.zero;
            foreach (Vector2 v in p) c += v;
            c /= p.Count;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                m.Poly(mat, f.n, f.P(c.x, c.y, z), f.P(a.x, a.y, z), f.P(b.x, b.y, z));
            }
        }

        public static void Diamond(PropMesh m, Material mat, Face f, float x, float y, float w, float h, float z) =>
            m.Poly(mat, f.n, f.P(x + w, y, z), f.P(x, y + h, z), f.P(x - w, y, z), f.P(x, y - h, z));

        /// <summary>Sekiz kollu Selçuklu yıldızı: ortası hafif kabarık.</summary>
        public static void Star(PropMesh m, Material mat, Material center, Face f, float x, float y, float r, float z)
        {
            for (int i = 0; i < 16; i++)
            {
                float a0 = Mathf.PI * i / 8, a1 = Mathf.PI * (i + 1) / 8;
                float r0 = i % 2 == 0 ? r : r * 0.7f, r1 = i % 2 == 0 ? r * 0.7f : r;
                m.Poly(mat, f.n, f.P(x, y, z + r * 0.12f), f.P(x + Mathf.Sin(a0) * r0, y + Mathf.Cos(a0) * r0, z), f.P(x + Mathf.Sin(a1) * r1, y + Mathf.Cos(a1) * r1, z));
            }
            Diamond(m, center, f, x, y, r * 0.34f, r * 0.34f, z + r * 0.14f);
        }
    }
}
