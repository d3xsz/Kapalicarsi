using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static GrandBazaar.EditorTools.PropMesh;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Dükkân tabelalarının çerçevesi: pahlı ceviz pervaz, altın çizgi, sedef baklavalar, uçlarda tornalı sütun, üst ortada küçük tepelik.
    /// Tabela tahtasına ve yazıya dokunmaz; hepsi World_Kapalicarsi/TabelaSusleri altındadır, aynı genişliktekiler mesh'i paylaşır.
    /// </summary>
    public static class SignTrimBuilder
    {
        const string ParentName = "TabelaSusleri", MeshPath = "Assets/_Project/Art/Generated/TabelaSusleri_Mesh.asset";

        [MenuItem("GrandBazaar/World/Eşya Modelleri/Tabela Çerçevelerini Kur")]
        public static void Build()
        {
            var world = GameObject.Find("World_Kapalicarsi");
            if (world == null) { Debug.LogError("[Tabela] World_Kapalicarsi yok."); return; }
            Transform old = world.transform.Find(ParentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            CounterGoodsBuilder.LoadMaterials();

            var parent = new GameObject(ParentName).transform;
            parent.SetParent(world.transform, false);
            var bySize = new Dictionary<string, GameObject>();
            var meshes = new List<Mesh>();
            int count = 0, tris = 0;
            foreach (HideSpot h in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude))
            {
                Transform t = h.transform.Find("Tabela");
                if (t == null || !t.gameObject.activeSelf) continue;
                Vector3 s = t.localScale;
                string key = $"{s.x:0.00}x{s.y:0.00}";
                GameObject go;
                if (bySize.TryGetValue(key, out GameObject same)) go = Object.Instantiate(same, parent);
                else
                {
                    var p = new PropMesh();
                    Frame(p, s.x, s.y);
                    go = p.Make("Tabela_" + key, parent, meshes);
                    bySize[key] = go;
                    tris = Mathf.Max(tris, p.Triangles);
                }
                go.name = "Tabela_" + h.name;
                // tabelanın ön yüzünün ortası
                go.transform.SetPositionAndRotation(h.transform.TransformPoint(t.localPosition + Vector3.forward * s.z / 2f), h.transform.rotation);
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
                count++;
            }
            AssetDatabase.DeleteAsset(MeshPath);
            for (int i = 0; i < meshes.Count; i++)
                if (i == 0) AssetDatabase.CreateAsset(meshes[0], MeshPath); else AssetDatabase.AddObjectToAsset(meshes[i], MeshPath);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(world.scene);
            Debug.Log($"[Tabela] {count} tabela çerçevesi kuruldu ({meshes.Count} genişlik, en çok {tris} üçgen).");
        }

        static void Frame(PropMesh p, float w, float h)
        {
            Material walnut = CounterGoodsBuilder.walnut, gold = CounterGoodsBuilder.gold, pearl = CounterGoodsBuilder.cream, velvet = CounterGoodsBuilder.velvet;
            float hw = w / 2f, hh = h / 2f;
            foreach (float s in new[] { -1f, 1f })
            {
                // pervaz: dışta kalın, içte ince basamak, arada altın çizgi
                p.Box(walnut, new Vector3(0, s * (hh + 0.022f), 0.034f), new Vector3(w + 0.1f, 0.076f, 0.1f), null, 0.016f);
                p.Box(walnut, new Vector3(0, s * (hh - 0.03f), 0.026f), new Vector3(w, 0.034f, 0.05f), null, 0.01f);
                p.Box(gold, new Vector3(0, s * (hh - 0.053f), 0.024f), new Vector3(w, 0.014f, 0.03f), null, 0.005f);
                var f = new Face(new Vector3(0, s * (hh + 0.022f), 0.0845f), Vector3.right, Vector3.forward);
                int n = Mathf.Max(2, Mathf.RoundToInt((hw - 0.12f) / 0.17f));
                for (int i = -n; i <= n; i++)
                {
                    float x = i * (hw - 0.12f) / n;
                    if (s > 0 && Mathf.Abs(x) < 0.3f) continue;   // tepelik
                    if (i % 2 == 0) OrnamentMesh.Diamond(p, pearl, f, x, 0, 0.034f, 0.018f, 0.001f);
                    else OrnamentMesh.Diamond(p, gold, f, x, 0, 0.016f, 0.012f, 0.001f);
                }

                // uç sütunu
                float ex = s * (hw + 0.04f);
                Matrix4x4 m = At(ex, 0, 0.045f);
                foreach (float y in new[] { -1f, 1f }) p.Box(walnut, new Vector3(ex, y * (hh + 0.022f), 0.045f), new Vector3(0.13f, 0.1f, 0.13f), null, 0.014f);
                p.Lathe(walnut, m, 10, (0.045f, -hh - 0.02f), (0.032f, -hh + 0.07f), (0.042f, -hh * 0.4f), (0.042f, hh * 0.4f), (0.032f, hh - 0.07f), (0.045f, hh + 0.02f));
                foreach (float y in new[] { -hh + 0.07f, 0f, hh - 0.07f }) p.Lathe(gold, m, 10, (0.036f, y - 0.018f), (0.052f, y - 0.008f), (0.052f, y + 0.008f), (0.036f, y + 0.018f));
                p.Lathe(gold, At(ex, hh + 0.07f, 0.045f), 10, (0.034f, 0f), (0.018f, 0.014f), (0.042f, 0.042f), (0.03f, 0.068f), (0.008f, 0.088f), (0f, 0.112f));
                var cap = new Face(new Vector3(ex, 0, 0.111f), Vector3.right, Vector3.forward);
                foreach (float y in new[] { -1f, 1f }) OrnamentMesh.Diamond(p, gold, cap, 0, y * (hh + 0.022f), 0.034f, 0.034f, 0f);
            }

            // tepelik: sivri kemer biçimli küçük levha, ortasında yıldız
            var c = new Face(new Vector3(0, hh - 0.03f, 0.092f), Vector3.right, Vector3.forward);
            List<Vector2> arch = OrnamentMesh.Arch(0, 0.24f, 0f, 0.07f, 0.19f);
            OrnamentMesh.Fill(p, walnut, c, arch, 0.004f);
            for (int i = 0; i < arch.Count; i++)
            {
                Vector2 a = arch[i], b = arch[(i + 1) % arch.Count];
                Vector2 o = (a + b) / 2 - new Vector2(0, 0.07f);
                p.Poly(walnut, new Vector3(o.x, o.y, 0), c.P(a.x, a.y, 0.004f), c.P(b.x, b.y, 0.004f), c.P(b.x, b.y, -0.06f), c.P(a.x, a.y, -0.06f));
            }
            OrnamentMesh.Line(p, gold, c, arch, 0.005f, 0.009f);
            OrnamentMesh.Star(p, gold, velvet, c, 0, 0.085f, 0.058f, 0.007f);
            foreach (float s in new[] { -1f, 1f }) OrnamentMesh.Diamond(p, pearl, c, s * 0.13f, 0.055f, 0.026f, 0.026f, 0.007f);
        }
    }
}
