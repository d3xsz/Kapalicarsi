using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Assets/_Project/Data/GrayboxBlocks.json dosyasından (Tools/graybox_extract.py üretir)
    /// dükkân bloklarını kurar. Oyun alanının dış sınırı henüz kapatılmıyor.
    /// "Bazaar_Blocks" altındaki her şey yeniden üretilir, oraya elle nesne koymayın.
    /// </summary>
    public static class GrayboxBuilder
    {
        const string JsonPath = "Assets/_Project/Data/GrayboxBlocks.json";
        const string MaterialPath = "Assets/_Project/Materials/M_Graybox.mat";
        const string BlocksParentName = "Bazaar_Blocks";
        const string BoundsParentName = "Bazaar_Bounds";

        [Serializable]
        class BlockFile
        {
            public float metersPerPixel;
            public BlockData[] blocks;
        }

        [Serializable]
        class BlockData
        {
            public string name;
            public string kind;
            public float[] center;
            public float[] size;
            public float yaw;
            public float[] points;
            public float height;
            public float thickness;
        }

        [MenuItem("GrandBazaar/Graybox/Blokları JSON'dan Kur")]
        public static void BuildMenu() => Build();

        /// <returns>Kurulan blok sayısı.</returns>
        public static int Build()
        {
            TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath);
            if (json == null)
            {
                Debug.LogError($"[Graybox] {JsonPath} bulunamadı. Önce Tools/graybox_extract.py çalıştırın.");
                return 0;
            }

            BlockFile file = JsonUtility.FromJson<BlockFile>(json.text);
            Material mat = GetOrCreateMaterial();

            Transform blocksParent = ResetParent(BlocksParentName);
            int built = 0;
            foreach (BlockData block in file.blocks)
            {
                GameObject go;
                switch (block.kind)
                {
                    case "rect": go = BuildRect(block); break;
                    case "wall": go = BuildWall(block, mat); break;
                    default: go = BuildPoly(block); break;
                }
                if (go == null) continue;
                go.transform.SetParent(blocksParent, true);
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = mat;
                go.isStatic = true;
                Undo.RegisterCreatedObjectUndo(go, "Graybox blok");
                built++;
            }

            // Eski kare sınır duvarları varsa kaldır (dış kare oyun sınırı değil, 3. bölgeydi).
            GameObject oldBounds = GameObject.Find(BoundsParentName);
            if (oldBounds != null) Undo.DestroyObjectImmediate(oldBounds);

            EditorSceneManager.MarkSceneDirty(blocksParent.gameObject.scene);
            Debug.Log($"[Graybox] {built}/{file.blocks.Length} blok kuruldu.");
            return built;
        }

        static Transform ResetParent(string name)
        {
            GameObject parent = GameObject.Find(name);
            if (parent == null)
            {
                parent = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(parent, "Graybox parent");
            }
            for (int i = parent.transform.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(parent.transform.GetChild(i).gameObject);
            return parent.transform;
        }

        static Material GetOrCreateMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.62f, 0.6f, 0.57f));
            AssetDatabase.CreateAsset(mat, MaterialPath);
            return mat;
        }

        static GameObject BuildRect(BlockData b)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = b.name;
            go.transform.position = new Vector3(b.center[0], b.height * 0.5f, b.center[1]);
            go.transform.rotation = Quaternion.Euler(0f, b.yaw, 0f);
            go.transform.localScale = new Vector3(b.size[0], b.height, b.size[1]);
            return go;
        }

        /// <summary>Çoklu çizgi boyunca, her parça için bir küp olan duvar.</summary>
        static GameObject BuildWall(BlockData b, Material mat)
        {
            if (b.points == null || b.points.Length < 4) return null;
            float thickness = b.thickness > 0f ? b.thickness : 1f;
            GameObject root = new GameObject(b.name);

            for (int i = 0; i + 3 < b.points.Length; i += 2)
            {
                Vector2 a = new Vector2(b.points[i], b.points[i + 1]);
                Vector2 c = new Vector2(b.points[i + 2], b.points[i + 3]);
                Vector2 d = c - a;
                float length = d.magnitude;
                if (length < 0.01f) continue;

                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"{b.name}_{i / 2}";
                seg.transform.SetParent(root.transform, false);
                Vector2 mid = (a + c) * 0.5f;
                seg.transform.position = new Vector3(mid.x, b.height * 0.5f, mid.y);
                seg.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg, 0f);
                // Köşelerde boşluk kalmasın diye uzunluğa kalınlık eklenir.
                seg.transform.localScale = new Vector3(length + thickness, b.height, thickness);
                seg.GetComponent<MeshRenderer>().sharedMaterial = mat;
                seg.isStatic = true;
            }
            return root;
        }

        static GameObject BuildPoly(BlockData b)
        {
            List<Vector2> pts = new List<Vector2>();
            for (int i = 0; i + 1 < b.points.Length; i += 2)
            {
                Vector2 p = new Vector2(b.points[i], b.points[i + 1]);
                if (pts.Count == 0 || (pts[pts.Count - 1] - p).sqrMagnitude > 0.0001f) pts.Add(p);
            }
            if (pts.Count > 1 && (pts[0] - pts[pts.Count - 1]).sqrMagnitude < 0.0001f) pts.RemoveAt(pts.Count - 1);
            if (pts.Count < 3) return null;
            if (SignedArea(pts) < 0f) pts.Reverse();

            List<int> capTris = Triangulate(pts);
            if (capTris.Count < 3)
            {
                Debug.LogWarning($"[Graybox] {b.name} üçgenlenemedi, atlandı.");
                return null;
            }

            Mesh mesh = Extrude(pts, capTris, b.height);
            mesh.name = b.name;

            GameObject go = new GameObject(b.name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static Mesh Extrude(List<Vector2> pts, List<int> capTris, float height)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            // Üst yüz
            int top = verts.Count;
            foreach (Vector2 p in pts) verts.Add(new Vector3(p.x, height, p.y));
            for (int i = 0; i < capTris.Count; i += 3)
                AddTriangle(verts, tris, top + capTris[i], top + capTris[i + 1], top + capTris[i + 2], Vector3.up);

            // Yan duvarlar (her kenar için ayrı köşeler: düz gölgeleme)
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = pts[i];
                Vector2 c = pts[(i + 1) % pts.Count];
                Vector2 d = c - a;
                Vector3 outward = new Vector3(d.y, 0f, -d.x).normalized;

                int s = verts.Count;
                verts.Add(new Vector3(a.x, 0f, a.y));
                verts.Add(new Vector3(c.x, 0f, c.y));
                verts.Add(new Vector3(c.x, height, c.y));
                verts.Add(new Vector3(a.x, height, a.y));
                AddTriangle(verts, tris, s, s + 1, s + 2, outward);
                AddTriangle(verts, tris, s, s + 2, s + 3, outward);
            }

            Mesh mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Üçgeni, normali beklenen yöne bakacak sırayla ekler.</summary>
        static void AddTriangle(List<Vector3> v, List<int> tris, int a, int b, int c, Vector3 expectedNormal)
        {
            Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(n, expectedNormal) < 0f)
            {
                tris.Add(a); tris.Add(c); tris.Add(b);
            }
            else
            {
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
        }

        static float SignedArea(List<Vector2> pts)
        {
            float area = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[(i + 1) % pts.Count];
                area += a.x * b.y - b.x * a.y;
            }
            return area * 0.5f;
        }

        /// <summary>Saat yönünün tersine sıralı çokgen için kulak kırpma üçgenlemesi.</summary>
        static List<int> Triangulate(List<Vector2> pts)
        {
            List<int> idx = new List<int>();
            for (int i = 0; i < pts.Count; i++) idx.Add(i);
            List<int> result = new List<int>();

            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count];
                    int b = idx[i];
                    int c = idx[(i + 1) % idx.Count];
                    if (Cross(pts[a], pts[b], pts[c]) <= 1e-6f) continue;

                    bool inside = false;
                    foreach (int p in idx)
                    {
                        if (p == a || p == b || p == c) continue;
                        if (PointInTriangle(pts[p], pts[a], pts[b], pts[c])) { inside = true; break; }
                    }
                    if (inside) continue;

                    result.Add(a); result.Add(b); result.Add(c);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped)
                {
                    // Neredeyse doğrusal köşe kaldıysa onu at ve devam et
                    int worst = 0;
                    float best = float.MaxValue;
                    for (int i = 0; i < idx.Count; i++)
                    {
                        float cr = Mathf.Abs(Cross(pts[idx[(i + idx.Count - 1) % idx.Count]], pts[idx[i]], pts[idx[(i + 1) % idx.Count]]));
                        if (cr < best) { best = cr; worst = i; }
                    }
                    idx.RemoveAt(worst);
                }
            }
            if (idx.Count == 3) { result.Add(idx[0]); result.Add(idx[1]); result.Add(idx[2]); }
            return result;
        }

        static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(a, b, p);
            float d2 = Cross(b, c, p);
            float d3 = Cross(c, a, p);
            bool hasNeg = d1 < 0f || d2 < 0f || d3 < 0f;
            bool hasPos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(hasNeg && hasPos);
        }

    }
}
