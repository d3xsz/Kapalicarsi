using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Yansıma probları: çarşı içinde 22 m'lik ızgara (yürünebilir yerlerde), kutu izdüşümlü, pişirilmiş (128 px).
    /// Parlak taş zemin mavi gökyüzü yerine vitrinleri ve fenerleri yansıtır. Çalışma anında maliyeti yok (pişmiş küp doku).
    /// Menü: GrandBazaar/World/Yansıma Problarını Pişir (ışık/fener değişince tekrar çalıştırılır).
    /// </summary>
    public static partial class WorldBuilder
    {
        const string ProbeDir = "Assets/_Project/Art/Generated/Probes/";
        const string ProbeRootName = "YansimaProbalari";
        const float ProbeStep = 22f;

        [MenuItem("GrandBazaar/World/Yansıma Problarını Pişir")]
        public static void BakeReflectionProbes()
        {
            var old = GameObject.Find(ProbeRootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(ProbeRootName);
            Directory.CreateDirectory(ProbeDir);
            foreach (var f in Directory.GetFiles(ProbeDir, "*.exr")) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));

            int n = 0;
            for (float x = -100f + ProbeStep / 2; x < 100f; x += ProbeStep)
            for (float z = -91.5f + ProbeStep / 2; z < 91.5f; z += ProbeStep)
            {
                if (!NavMesh.SamplePosition(new Vector3(x, 0, z), out var hit, ProbeStep * 0.45f, NavMesh.AllAreas)) continue;
                var go = new GameObject($"Prob_{n:00}");
                go.transform.SetParent(root.transform, false);
                go.transform.position = hit.position + Vector3.up * 2.2f;
                var p = go.AddComponent<ReflectionProbe>();
                p.mode = ReflectionProbeMode.Baked;
                p.boxProjection = true;
                p.resolution = 128;
                p.hdr = true;
                p.size = new Vector3(ProbeStep + 4f, 14f, ProbeStep + 4f);
                p.center = new Vector3(x - hit.position.x, 3f, z - hit.position.z);   // kutu ızgara hücresini kaplasın
                p.blendDistance = 2f;
                p.nearClipPlane = 0.3f;
                p.farClipPlane = 60f;
                p.clearFlags = ReflectionProbeClearFlags.Skybox;
                p.importance = 1;
                n++;
            }

            // gökyüzü kaynaklı genel yansıma kısık kalsın (prob dışı yerler maviye çalmasın)
            int ok = 0;
            foreach (var p in root.GetComponentsInChildren<ReflectionProbe>())
            {
                string path = ProbeDir + p.name + ".exr";
                if (Lightmapping.BakeReflectionProbe(p, path))
                {
                    AssetDatabase.ImportAsset(path);
                    p.bakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                    ok++;
                }
            }
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"[World] Yansıma probu: {n} kuruldu, {ok} pişirildi.");
        }
    }
}
