using System.Collections.Generic;
using System.IO;
using GrandBazaar;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static GrandBazaar.EditorTools.PropMesh;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Saklama tezgâhlarının süsü: panolara ince altın kemer ve sedef yıldız, uçlara yivli sütun, tabla altına sedef sıra.
    /// Tezgâhın kendisine, mallara, kilime ve çarpıştırıcıya dokunmaz; hepsi World_Kapalicarsi/TezgahSusleri altındadır (silinirse eski hali kalır).
    /// Öndeki parçalar 1,2 cm'den az çıkar: sarkan kilim üstlerini örter.
    /// </summary>
    public static class CounterTrimBuilder
    {
        const string ParentName = "TezgahSusleri", MeshPath = "Assets/_Project/Art/Generated/TezgahSusleri_Mesh.asset";
        const float Cell = 0.5f;   // ahşap pano dokusundaki bölme genişliği

        static Material walnut, gold, pearl, velvet;

        [MenuItem("GrandBazaar/World/Eşya Modelleri/Tezgâh Süslerini Kur")]
        public static void Build()
        {
            var world = GameObject.Find("World_Kapalicarsi");
            if (world == null) { Debug.LogError("[Tezgâh] World_Kapalicarsi yok."); return; }
            Transform old = world.transform.Find(ParentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            LoadMaterials();

            var parent = new GameObject(ParentName).transform;
            parent.SetParent(world.transform, false);
            var bySize = new Dictionary<string, GameObject>();
            var meshes = new List<Mesh>();
            int count = 0;
            foreach (HideSpot h in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude))
            {
                Transform t = h.transform.Find("Tezgah");
                if (!h.HasCounter || t == null || !t.gameObject.activeSelf) continue;
                Vector3 s = t.localScale;
                string key = $"{s.x:0.00}x{s.y:0.00}x{s.z:0.00}";
                GameObject go;
                if (bySize.TryGetValue(key, out GameObject same)) go = Object.Instantiate(same, parent);   // aynı ölçüdekiler aynı mesh'i paylaşır
                else
                {
                    var p = new PropMesh();
                    Counter(p, s);
                    go = p.Make("Tezgah_" + key, parent, meshes);
                    bySize[key] = go;
                }
                go.name = "Sus_" + h.name;
                // tezgâhın ön yüzünün alt ortası
                go.transform.SetPositionAndRotation(h.transform.TransformPoint(t.localPosition - Vector3.up * s.y / 2f), h.transform.rotation);
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
                count++;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(MeshPath));
            AssetDatabase.DeleteAsset(MeshPath);
            for (int i = 0; i < meshes.Count; i++)
                if (i == 0) AssetDatabase.CreateAsset(meshes[0], MeshPath); else AssetDatabase.AddObjectToAsset(meshes[i], MeshPath);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(world.scene);
            Debug.Log($"[Tezgâh] {count} tezgâh süslendi ({meshes.Count} ölçü).");
        }

        /// <summary>Dükkân içi odalarındaki arka tezgâh için aynı süsler (ön yüzün altı orta, derinlik merkezde).</summary>
        public static void Dress(PropMesh p, Vector3 size)
        {
            LoadMaterials();
            Counter(p, size);
        }

        static void LoadMaterials()
        {
            gold = Mat("M_TezgahAltin", new Color(1f, 0.72f, 0.28f), 0.2f, 0.6f, 0.3f);      // tezgâh önü karanlık: biraz daha ışıyan altın ve sedef
            pearl = Mat("M_TezgahSedef", new Color(0.9f, 0.86f, 0.77f), 0f, 0.6f, 0.2f);
            velvet = Mat("M_Kadife", new Color(0.58f, 0.05f, 0.08f), 0f, 0.12f);
            walnut = Mat("M_TezgahCeviz", new Color(0.4f, 0.22f, 0.12f), 0f, 0.35f, 0.1f);
        }

        static void Counter(PropMesh p, Vector3 s)
        {
            float L = s.x, H = s.y, hz = s.z / 2f;
            var front = new Face(new Vector3(-L / 2, 0, hz + 0.004f), Vector3.right, Vector3.forward);
            int n = Mathf.FloorToInt(L / Cell + 0.02f);
            for (int i = 0; i < n; i++) Panel(p, front, L - (i + 0.5f) * Cell, 0.165f, H, i % 2 == 0);   // pano dokusu sağ uçtan başlar
            Frieze(p, front, L, H);

            foreach (float side in new[] { -1f, 1f })
            {
                // yan yüz
                var f = new Face(new Vector3(side * (L / 2 + 0.002f), 0, side * hz), new Vector3(0, 0, -side), new Vector3(side, 0, 0));
                Panel(p, f, hz, Mathf.Min(0.3f, hz - 0.1f), H, true);
                // uç sütunu: kare ayak, dönel gövde, altın bilezikler
                float x = side * (L / 2 - 0.035f), z = hz + 0.012f;
                p.Box(walnut, new Vector3(x, 0.09f, z), new Vector3(0.13f, 0.18f, 0.1f), null, 0.012f);
                p.Box(walnut, new Vector3(x, H - 0.085f, z), new Vector3(0.13f, 0.1f, 0.1f), null, 0.012f);
                Matrix4x4 m = At(x, 0, z);
                p.Lathe(walnut, m, 12, (0.044f, 0.18f), (0.048f, 0.22f), (0.034f, 0.27f), (0.043f, 0.42f), (0.043f, 0.6f), (0.033f, H - 0.22f), (0.046f, H - 0.17f), (0.044f, H - 0.135f));
                foreach (float y in new[] { 0.205f, 0.51f, H - 0.165f })
                    p.Lathe(gold, m, 12, (0.042f, y - 0.016f), (0.053f, y - 0.009f), (0.053f, y + 0.009f), (0.042f, y + 0.016f));
                var cap = new Face(new Vector3(x, 0, z + 0.0515f), Vector3.right, Vector3.forward);
                OrnamentMesh.Diamond(p, gold, cap, 0, 0.09f, 0.03f, 0.045f, 0);
                OrnamentMesh.Diamond(p, gold, cap, 0, H - 0.085f, 0.028f, 0.028f, 0);
            }
        }

        static void Panel(PropMesh p, Face f, float x, float half, float H, bool star)
        {
            float y0 = 0.19f, apex = H - 0.17f;
            OrnamentMesh.Line(p, gold, f, OrnamentMesh.Arch(x, half, y0, apex - 0.16f, apex), 0.003f, 0.0085f);
            float cy = (y0 + apex) / 2f - 0.02f;
            if (star)
            {
                OrnamentMesh.Star(p, pearl, velvet, f, x, cy, 0.062f, 0.002f);
                OrnamentMesh.Diamond(p, gold, f, x, cy + 0.12f, 0.012f, 0.026f, 0.003f);
                OrnamentMesh.Diamond(p, gold, f, x, cy - 0.12f, 0.012f, 0.026f, 0.003f);
            }
            else
            {
                OrnamentMesh.Diamond(p, gold, f, x, cy, 0.05f, 0.085f, 0.002f);
                OrnamentMesh.Diamond(p, velvet, f, x, cy, 0.04f, 0.07f, 0.004f);
                OrnamentMesh.Diamond(p, pearl, f, x, cy, 0.018f, 0.032f, 0.006f);
            }
        }

        // tabla altında sedef-altın baklava sırası
        static void Frieze(PropMesh p, Face f, float L, float H)
        {
            int n = Mathf.RoundToInt((L - 0.24f) / 0.125f);
            for (int i = 0; i <= n; i++)
            {
                float x = Mathf.Lerp(0.12f, L - 0.12f, i / (float)n);
                if (i % 2 == 0) OrnamentMesh.Diamond(p, pearl, f, x, H - 0.085f, 0.028f, 0.02f, 0.004f);
                else OrnamentMesh.Diamond(p, gold, f, x, H - 0.085f, 0.013f, 0.013f, 0.004f);
            }
        }
    }
}
