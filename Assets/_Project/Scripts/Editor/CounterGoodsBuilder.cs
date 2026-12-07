using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static GrandBazaar.EditorTools.PropMesh;
using Object = UnityEngine.Object;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Saklama tezgâhlarının üstündeki mallar: her esnafın (tabeladaki ad) kendi malları. Derin tezgâhta arkada yüksek, önde alçak parçalar; ince tezgâhta tek sıra.
    /// Hepsi World_Kapalicarsi/TezgahMallari altında, çarpıştırıcısız. Aynı esnaf, ölçü ve dizilişteki tezgâhlar mesh'i paylaşır.
    /// Parçaların kendisi CounterGoodsBuilder.Items.cs dosyasındadır.
    /// </summary>
    public static partial class CounterGoodsBuilder
    {
        const string ParentName = "TezgahMallari", MeshPath = "Assets/_Project/Art/Generated/TezgahMallari_Mesh.asset";
        const float TopGap = 0.058f;   // pervaz ve örtünün üstü
        const int Variants = 2;
        const float FarSwitch = 0.45f;   // 5 m'lik tezgâhta yaklaşık 10 m'den sonra sade hali

        /// <summary>Tezgâha konan parça: genişliği ve çizimi.</summary>
        class Item
        {
            public float width;
            public Action<Pen, System.Random> draw;
            public Item(float w, Action<Pen, System.Random> d) { width = w; draw = d; }
        }

        /// <summary>Parçanın kendi yerinde ve yönünde çizen kalem (y = 0 tezgâh üstü, +z sokak).</summary>
        class Pen
        {
            public PropMesh m;
            public bool far;   // uzaktan görünen sade hali
            public Vector3 o;
            public Quaternion q;
            public Vector3 P(float x, float y, float z) => o + q * new Vector3(x, y, z);
            public Matrix4x4 M(float x, float y, float z, Quaternion? r = null, Vector3? s = null) => Matrix4x4.TRS(P(x, y, z), q * (r ?? Quaternion.identity), s ?? Vector3.one);
            public void Box(Material a, float x, float y, float z, float sx, float sy, float sz, float bevel = 0.006f, Quaternion? r = null)
            {
                Quaternion w = q * (r ?? Quaternion.identity);
                if (!far) { m.Box(a, P(x, y, z), new Vector3(sx, sy, sz), w, bevel); return; }
                Vector3 c = P(x, y, z), i = w * Vector3.right * (sx / 2), j = w * Vector3.up * (sy / 2), k = w * Vector3.forward * (sz / 2);
                void Pair(Vector3 n, Vector3 u, Vector3 v) { foreach (float s in new[] { -1f, 1f }) m.Poly(a, n * s, c + n * s - u - v, c + n * s + u - v, c + n * s + u + v, c + n * s - u + v); }
                Pair(i, j, k); Pair(j, i, k); Pair(k, i, j);
            }
            public void Turn(Material a, Matrix4x4 x, int seg, params (float r, float y)[] p) 
            {
                if (!far) { m.Lathe(a, x, seg, p); return; }
                var few = new List<(float r, float y)> { p[0] };   // uzakta seçilmeyen ince kıvrımlar atılır
                for (int i = 1; i < p.Length; i++)
                    if (i == p.Length - 1 || Mathf.Abs(p[i].r - few[few.Count - 1].r) + Mathf.Abs(p[i].y - few[few.Count - 1].y) > 0.018f) few.Add(p[i]);
                m.Lathe(a, x, seg > 8 ? 9 : 4, few.ToArray());
            }
            public void Lathe(Material a, float x, float y, float z, int seg, params (float r, float y)[] p) => Turn(a, M(x, y, z), seg, p);
            public void Tube(Material a, float radius, int seg, bool closed, params Vector3[] p) => Line(a, radius, seg, closed, -1f, p);
            public void Line(Material a, float radius, int seg, bool closed, float end, params Vector3[] p)
            {
                var w = new Vector3[p.Length];
                for (int i = 0; i < p.Length; i++) w[i] = P(p[i].x, p[i].y, p[i].z);
                m.Tube(a, w, radius, far ? 3 : seg, closed, end);
            }
            public void Quad(Material a, Vector3 n, params Vector3[] p)
            {
                var w = new Vector3[p.Length];
                for (int i = 0; i < p.Length; i++) w[i] = P(p[i].x, p[i].y, p[i].z);
                m.Poly(a, q * n, w);
            }
            /// <summary>Ucuz küçük küre (boncuk, inci).</summary>
            public void Bead(Material a, Vector3 c, float r)
            {
                if (far) Turn(a, M(c.x, c.y, c.z), 4, (0f, -r), (r, 0f), (0f, r));
                else Turn(a, M(c.x, c.y, c.z), 6, (0f, -r), (r * 0.9f, -r * 0.4f), (r * 0.9f, r * 0.4f), (0f, r));
            }
            public void Gem(Material a, Vector3 c, float r) => Turn(a, M(c.x, c.y, c.z), 6, (0f, -r), (r, r * 0.25f), (r * 0.6f, r * 0.7f), (0f, r * 0.75f));
            public Face Front(float x, float y, float z) => new Face(P(x, y, z), q * Vector3.right, q * Vector3.forward);
        }

        [MenuItem("GrandBazaar/World/Eşya Modelleri/Tezgâh Mallarını Kur")]
        public static void Build()
        {
            var world = GameObject.Find("World_Kapalicarsi");
            if (world == null) { Debug.LogError("[Tezgâh] World_Kapalicarsi yok."); return; }
            Transform old = world.transform.Find(ParentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            LoadMaterials();

            var parent = new GameObject(ParentName).transform;
            parent.SetParent(world.transform, false);
            var made = new Dictionary<string, GameObject>();
            var meshes = new List<Mesh>();
            var used = new Dictionary<string, int>();
            int count = 0, most = 0, mostFar = 0;
            var spots = new List<HideSpot>(Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude));
            spots.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (HideSpot h in spots)
            {
                Transform t = h.transform.Find("Tezgah");
                if (!h.HasCounter || t == null || !t.gameObject.activeSelf) continue;
                Vector3 s = t.localScale;
                string trade = WorldBuilder.ShopNameFor(h.name);
                if (trade == KebabShopBuilder.Trade) continue;   // kebapçının malları KebabShopBuilder'da
                used.TryGetValue(trade, out int n);
                used[trade] = n + 1;
                int variant = n % Variants;
                string key = $"{trade}_{s.x:0.00}x{s.z:0.00}_{variant}";
                GameObject go;
                if (made.TryGetValue(key, out GameObject same)) go = Object.Instantiate(same, parent);
                else
                {
                    go = new GameObject();
                    go.transform.SetParent(parent, false);
                    var lods = new LOD[2];
                    for (int far = 0; far < 2; far++)
                    {
                        var p = new PropMesh();
                        Fill(p, trade, s, new System.Random(trade.Length * 131 + trade[0] * 7 + variant * 977), far == 1);
                        GameObject part = p.Make(far == 1 ? "Uzak" : "Yakin", go.transform, meshes);
                        meshes[meshes.Count - 1].name = $"Mal_{key}_{part.name}";
                        GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.OccludeeStatic);
                        lods[far] = new LOD(far == 1 ? 0f : FarSwitch, new[] { part.GetComponent<Renderer>() });
                        if (far == 1) mostFar = Mathf.Max(mostFar, p.Triangles); else most = Mathf.Max(most, p.Triangles);
                    }
                    var group = go.AddComponent<LODGroup>();
                    group.SetLODs(lods);
                    group.RecalculateBounds();
                    made[key] = go;
                }
                go.name = "Mal_" + h.name;
                go.transform.SetPositionAndRotation(h.transform.TransformPoint(t.localPosition + Vector3.up * (s.y / 2f + TopGap)), h.transform.rotation);
                count++;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(MeshPath));
            AssetDatabase.DeleteAsset(MeshPath);
            for (int i = 0; i < meshes.Count; i++)
                if (i == 0) AssetDatabase.CreateAsset(meshes[0], MeshPath); else AssetDatabase.AddObjectToAsset(meshes[i], MeshPath);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(world.scene);
            string list = "";
            foreach (var kv in used) list += $" {kv.Key} {kv.Value}";
            Debug.Log($"[Tezgâh] {count} tezgâha mal kondu ({made.Count} diziliş, en çok {most} üçgen, uzaktan {mostFar}):{list}");
        }

        static void Fill(PropMesh p, string trade, Vector3 s, System.Random rng, bool far)
        {
            Stock(trade, out Item[] tall, out Item[] low);
            float hz = s.z / 2f;
            if (hz > 0.4f)
            {
                Row(p, tall, s.x, -0.2f, 0.1f, rng, far);
                Row(p, low, s.x, 0.26f, 0.09f, rng, far);
                return;
            }
            var mix = new List<Item>();   // ince tezgâh: yüksek ve alçak sırayla
            for (int i = 0; i < Mathf.Max(tall.Length, low.Length); i++) { mix.Add(tall[i % tall.Length]); mix.Add(low[i % low.Length]); }
            Row(p, mix.ToArray(), s.x, 0f, 0.07f, rng, far);
        }

        // parçaları sırayla, aralıkları eşit dağıtarak dizer
        static void Row(PropMesh p, Item[] items, float L, float z, float gap, System.Random rng, bool far)
        {
            float room = L - 0.2f, sum = 0f;
            int start = rng.Next(items.Length);
            var row = new List<Item>();
            while (true)
            {
                Item it = items[(start + row.Count) % items.Length];
                if (sum + it.width + gap * row.Count > room) break;
                row.Add(it);
                sum += it.width;
            }
            float space = row.Count > 1 ? (room - sum) / (row.Count - 1) : 0f, x = -room / 2f;
            foreach (Item it in row)
            {
                float yaw = ((float)rng.NextDouble() - 0.5f) * 14f;
                it.draw(new Pen { m = p, far = far, o = new Vector3(x + it.width / 2f, 0f, z + ((float)rng.NextDouble() - 0.5f) * 0.03f), q = Quaternion.Euler(0, yaw, 0) }, rng);
                x += it.width + space;
            }
        }
    }
}
