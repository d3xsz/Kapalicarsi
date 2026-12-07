using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Bıçak modeli: hafif kıvrık namlulu, altın balçaklı, ahşap saplı küçük hançer (low-poly, düz gölgeli).
    /// Kök noktası sapın ortası, namlu +Z yönünde. Çıktı: Resources/Model/Bicak.prefab (Revolver.Knife yükler).
    /// </summary>
    public static class KnifeBuilder
    {
        const string Dir = "Assets/_Project/Resources/Model";

        [MenuItem("GrandBazaar/Karakter/Bıçağı Kur")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();
            Material steel = Mat("M_BicakCelik", new Color(0.78f, 0.8f, 0.84f), 0.35f, 0.62f);
            Material gold = Mat("M_BicakAltin", new Color(0.83f, 0.6f, 0.2f), 0.4f, 0.55f);
            Material wood = Mat("M_BicakSap", new Color(0.34f, 0.15f, 0.08f), 0f, 0.35f);

            var verts = new List<Vector3>();
            var subs = new[] { new List<int>(), new List<int>(), new List<int>() };   // çelik, altın, ahşap

            // namlu: baklava kesit, uca doğru incelir ve yukarı kıvrılır
            var blade = new List<Vector3[]>();
            const int N = 7;
            for (int i = 0; i < N; i++)
            {
                float u = i / (float)N;
                float z = 0.066f + 0.235f * u, y = 0.045f * u * u;
                float h = Mathf.Lerp(0.021f, 0.013f, u * u), w = Mathf.Lerp(0.0065f, 0.004f, u);
                blade.Add(new[] { new Vector3(0, y + h, z), new Vector3(w, y, z), new Vector3(0, y - h, z), new Vector3(-w, y, z) });
            }
            Loft(verts, subs[0], blade, true, false);
            Vector3 tip = new Vector3(0, 0.062f, 0.318f);
            Cap(verts, subs[0], blade[N - 1], tip);

            // balçak: ortası kalın, uçları namluya doğru kalkık
            Loft(verts, subs[1], new List<Vector3[]> { Box(0.011f, 0.026f, 0.05f), Box(0.014f, 0.03f, 0.059f), Box(0.009f, 0.024f, 0.068f) }, true, true);
            foreach (float s in new[] { 1f, -1f })
            {
                var arm = new List<Vector3[]>();
                foreach (var (y, z, r) in new[] { (0.022f, 0.059f, 0.009f), (0.042f, 0.062f, 0.0075f), (0.056f, 0.071f, 0.0085f), (0.061f, 0.079f, 0.004f) })
                    arm.Add(new[] { new Vector3(r, y * s, z + r * 0.8f), new Vector3(-r, y * s, z + r * 0.8f), new Vector3(-r, y * s, z - r * 0.8f), new Vector3(r, y * s, z - r * 0.8f) });
                Loft(verts, subs[1], arm, true, true, s < 0);
            }

            // sap: beli ince sekizgen, sonunda altın topuz
            Loft(verts, subs[2], Rings((-0.06f, 0.0165f), (-0.035f, 0.0185f), (0f, 0.015f), (0.03f, 0.0175f), (0.051f, 0.0155f)), false, false);
            Loft(verts, subs[1], Rings((-0.093f, 0.007f), (-0.085f, 0.018f), (-0.072f, 0.022f), (-0.062f, 0.0165f), (-0.057f, 0.0175f)), true, true);
            Loft(verts, subs[1], Rings((-0.003f, 0.0155f), (0f, 0.0175f), (0.006f, 0.0175f), (0.009f, 0.0165f)), false, false);

            var mesh = new Mesh { name = "Bicak", subMeshCount = 3 };
            mesh.SetVertices(verts);
            for (int i = 0; i < 3; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateNormals();   // köşeler paylaşılmadığı için düz gölge
            mesh.RecalculateBounds();
            string meshPath = Dir + "/Bicak.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject("Bicak");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { steel, gold, wood };
            PrefabUtility.SaveAsPrefabAsset(go, Dir + "/Bicak.prefab");
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Bicak] kuruldu: {verts.Count / 3} üçgen.");
        }

        static Material Mat(string name, Color color, float metallic, float smooth)
        {
            string path = $"Assets/_Project/Resources/Malzeme/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Vector3[] Box(float x, float y, float z) =>
            new[] { new Vector3(x, y, z), new Vector3(x, -y, z), new Vector3(-x, -y, z), new Vector3(-x, y, z) };

        static List<Vector3[]> Rings(params (float z, float r)[] rings)
        {
            var list = new List<Vector3[]>();
            foreach (var (z, r) in rings)
            {
                var ring = new Vector3[8];
                for (int i = 0; i < 8; i++)
                {
                    float a = -(i + 0.5f) * Mathf.PI / 4f;
                    ring[i] = new Vector3(Mathf.Cos(a) * r * 0.85f, Mathf.Sin(a) * r, z);
                }
                list.Add(ring);
            }
            return list;
        }

        /// <summary>Halkalar arası yüzey. Halkalar +Z'den bakınca aynı yönde dizili olmalı.</summary>
        static void Loft(List<Vector3> v, List<int> t, List<Vector3[]> rings, bool capStart, bool capEnd, bool flip = false)
        {
            int n = rings[0].Length;
            for (int k = 0; k + 1 < rings.Count; k++)
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Tri(v, t, rings[k][i], rings[k + 1][i], rings[k + 1][j], flip);
                    Tri(v, t, rings[k][i], rings[k + 1][j], rings[k][j], flip);
                }
            for (int i = 1; i + 1 < n; i++)
            {
                if (capStart) Tri(v, t, rings[0][0], rings[0][i], rings[0][i + 1], flip);
                var e = rings[rings.Count - 1];
                if (capEnd) Tri(v, t, e[0], e[i + 1], e[i], flip);
            }
        }

        static void Cap(List<Vector3> v, List<int> t, Vector3[] ring, Vector3 tip)
        {
            for (int i = 0; i < ring.Length; i++) Tri(v, t, ring[i], tip, ring[(i + 1) % ring.Length], false);
        }

        static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, bool flip)
        {
            int o = v.Count;
            v.Add(a); v.Add(flip ? c : b); v.Add(flip ? b : c);
            t.Add(o); t.Add(o + 1); t.Add(o + 2);
        }
    }
}
