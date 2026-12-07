using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Dışarıdan (kuşbakışı) görünüm: Kapalıçarşı'nın turuncu kiremit çatıları ve üstündeki kubbecik sıraları.
    /// - Blokların üst yüzü kiremitle kaplanır (çevre duvarları hariç).
    /// - Blok üstüne, blok eksenine hizalı ~3,2 m aralıkla küçük kurşun kubbecikler (dükkân üstü havalandırma/ışıklık).
    /// Çarpıştırıcı yok; sadece görünüm.
    /// </summary>
    public static partial class WorldBuilder
    {
        const float DomeletSpacing = 4.2f;
        const float DomeletRadius = 0.45f;

        static void BuildBlockRoofs(Transform root, Mats mats, List<Mesh> meshes)
        {
            var blocks = GameObject.Find("Bazaar_Blocks");
            if (blocks == null) return;
            var parent = new GameObject("Catilar").transform;
            parent.SetParent(root, false);

            var tv = new List<Vector3>(); var tuv = new List<Vector2>(); var tt = new List<int>();
            var dv = new List<Vector3>(); var duv = new List<Vector2>(); var dt = new List<int>();
            int tpart = 0, dpart = 0;
            DomeletTemplate(out var dVerts, out var dUv, out var dTris);
            var domeletMat = Lit("M_Kubbecik", TexDir + "T_Kursun.png", new Color(0.62f, 0.63f, 0.66f), 0.35f);
            Physics.SyncTransforms();

            foreach (var mf in blocks.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var tr = mf.transform;
                bool wall = mf.name.Contains("Duvar");
                if (wall) continue;

                // üst yüzler -> kiremit
                var mv = mf.sharedMesh.vertices;
                var mt = mf.sharedMesh.triangles;
                for (int i = 0; i < mt.Length; i += 3)
                {
                    Vector3 a = tr.TransformPoint(mv[mt[i]]), b = tr.TransformPoint(mv[mt[i + 1]]), c = tr.TransformPoint(mv[mt[i + 2]]);
                    var n = Vector3.Cross(b - a, c - a);
                    if (n.sqrMagnitude < 1e-8f || n.normalized.y < 0.9f) continue;
                    int k = tv.Count;
                    foreach (var p in new[] { a, b, c })
                    {
                        tv.Add(p + Vector3.up * 0.04f);
                        // kiremit sıraları bloğun uzun kenarına paralel
                        Vector3 lp = Quaternion.Inverse(tr.rotation) * p;
                        tuv.Add(new Vector2(lp.x / 4f, lp.z / 4f));
                    }
                    tt.AddRange(new[] { k, k + 1, k + 2 });
                }
                if (tv.Count > 60000) Flush(ref tpart, parent, mats.kiremit, meshes, tv, tuv, tt, "Kiremit");

                // kubbecikler: blok yerel eksenlerinde ızgara, kenardan içeride ve blok üstünde olanlar
                var col = mf.GetComponent<Collider>();
                if (col == null) continue;
                var lb = mf.sharedMesh.bounds;
                Vector3 s = tr.lossyScale;
                float wx = lb.size.x * s.x, wz = lb.size.z * s.z;
                int nx = Mathf.FloorToInt(wx / DomeletSpacing), nz = Mathf.FloorToInt(wz / DomeletSpacing);
                for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                {
                    float fx = (ix + 0.5f) / nx, fz = (iz + 0.5f) / nz;
                    var local = new Vector3(lb.min.x + fx * lb.size.x, lb.max.y, lb.min.z + fz * lb.size.z);
                    var wp = tr.TransformPoint(local);
                    if (!OnTop(col, wp, out float top)) continue;
                    bool inside = true;
                    foreach (var off in new[] { tr.right, -tr.right, tr.forward, -tr.forward })
                        if (!OnTop(col, wp + off * 1.0f, out _)) { inside = false; break; }
                    if (!inside) continue;
                    int k = dv.Count;
                    var basePos = new Vector3(wp.x, top + 0.04f, wp.z);
                    for (int q = 0; q < dVerts.Count; q++) { dv.Add(basePos + dVerts[q]); duv.Add(dUv[q]); }
                    foreach (int ti in dTris) dt.Add(k + ti);
                    if (dv.Count > 60000) Flush(ref dpart, parent, domeletMat, meshes, dv, duv, dt, "Kubbecik");
                }
            }
            Flush(ref tpart, parent, mats.kiremit, meshes, tv, tuv, tt, "Kiremit");
            Flush(ref dpart, parent, domeletMat, meshes, dv, duv, dt, "Kubbecik");
        }

        static bool OnTop(Collider col, Vector3 p, out float top)
        {
            top = 0;
            var ray = new Ray(new Vector3(p.x, 40f, p.z), Vector3.down);
            if (!col.Raycast(ray, out RaycastHit hit, 60f)) return false;
            top = hit.point.y;
            return top > 4.5f;
        }

        /// <summary>Basık yarım küre (kubbecik), tabanı y=0.</summary>
        static void DomeletTemplate(out List<Vector3> v, out List<Vector2> uv, out List<int> t)
        {
            v = new List<Vector3>(); uv = new List<Vector2>(); t = new List<int>();
            const int seg = 10, rings = 4;
            for (int r = 0; r <= rings; r++)
            {
                float a = r / (float)rings * Mathf.PI / 2;
                float rad = Mathf.Cos(a) * DomeletRadius, y = Mathf.Sin(a) * DomeletRadius * 0.8f;
                for (int i = 0; i <= seg; i++)
                {
                    float b = i / (float)seg * Mathf.PI * 2;
                    v.Add(new Vector3(Mathf.Cos(b) * rad, y, Mathf.Sin(b) * rad));
                    uv.Add(new Vector2(i / (float)seg, r / (float)rings));
                }
            }
            for (int r = 0; r < rings; r++)
            for (int i = 0; i < seg; i++)
            {
                int a = r * (seg + 1) + i, b = a + 1, c = a + seg + 2, d = a + seg + 1;
                // dışa bakan ön yüz
                Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                Vector3 mid = (v[a] + v[c]) * 0.5f;
                if (Vector3.Dot(n, mid) >= 0) t.AddRange(new[] { a, b, c, a, c, d });
                else t.AddRange(new[] { a, c, b, a, d, c });
            }
        }
    }
}
