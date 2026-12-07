using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Karakter setindeki her modelin baş portresi (saydam zemin, 256 px) -> Resources/UI/Portre/&lt;model adı&gt;.png
    /// HUD'da sürenin yanında oyuncuları temsil eder. Bekleme pozunda, hafif yukarıdan, sıcak ön ışık + arka kenar ışığı.
    /// Menü: GrandBazaar/Karakter/Portreleri Çek
    /// </summary>
    public static class PortraitBaker
    {
        const string SetPath = "Assets/_Project/Art/Characters/KarakterSeti.asset";
        const string OutDir = "Assets/_Project/Resources/UI/Portre/";
        const int Size = 256;
        const int Layer = 31;

        [MenuItem("GrandBazaar/Karakter/Portreleri Çek")]
        public static void Bake()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(SetPath);
            if (set == null) { Debug.LogError("[Portre] Karakter seti yok."); return; }
            Directory.CreateDirectory(OutDir);
            var idle = set.controller != null && set.controller.animationClips.Length > 0 ? set.controller.animationClips[0] : null;
            foreach (var c in set.controller.animationClips) if (c.name.Contains("Idle")) idle = c;

            Vector3 origin = new Vector3(0, -600, 0);
            var root = new GameObject("PortreKurulum");
            bool fog = RenderSettings.fog;
            var amb = RenderSettings.ambientMode;
            Color sky = RenderSettings.ambientSkyColor, eq = RenderSettings.ambientEquatorColor, gr = RenderSettings.ambientGroundColor;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.5f, 0.45f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.4f, 0.35f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.26f, 0.22f);
            try
            {
                var key = new GameObject("Anahtar").AddComponent<Light>();
                key.transform.SetParent(root.transform);
                key.cullingMask = 1 << Layer;
                key.type = LightType.Directional; key.color = new Color(1f, 0.9f, 0.78f); key.intensity = 1.6f;
                key.transform.rotation = Quaternion.Euler(20, 160, 0);
                var rim = new GameObject("Kenar").AddComponent<Light>();
                rim.transform.SetParent(root.transform);
                rim.cullingMask = 1 << Layer;
                rim.type = LightType.Directional; rim.color = new Color(1f, 0.75f, 0.45f); rim.intensity = 1.2f;
                rim.transform.rotation = Quaternion.Euler(10, -20, 0);

                var camGo = new GameObject("PortreKamera");
                camGo.transform.SetParent(root.transform);
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.fieldOfView = 22f;
                cam.nearClipPlane = 0.05f; cam.farClipPlane = 20f;
                cam.allowHDR = false;
                cam.cullingMask = 1 << Layer;   // sadece model (sahne arkada görünmesin)
                var data = camGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
                var rt = new RenderTexture(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;

                int n = 0;
                foreach (var prefab in set.models)
                {
                    if (prefab == null) continue;
                    var go = (GameObject)Object.Instantiate(prefab, root.transform);
                    go.transform.SetPositionAndRotation(origin, Quaternion.Euler(0, 180, 0));   // kameraya dönük (kamera -z'de değil, +z'de)
                    go.transform.localScale = Vector3.one * set.scale;
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                    var anim = go.GetComponent<Animator>();
                    if (idle != null)
                    {
                        AnimationMode.StartAnimationMode();
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(go, idle, 0.4f);
                        AnimationMode.EndSampling();
                    }
                    Transform head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                    Vector3 hp = head != null ? head.position : origin + Vector3.up * 1.6f;
                    // baş + omuz üstü: başın biraz üstü merkez, önden hafif yukarıdan
                    Vector3 center = hp + Vector3.up * 0.1f;
                    Vector3 fwd = go.transform.forward;
                    cam.transform.position = center + fwd * 1.95f + Vector3.up * 0.14f;
                    cam.transform.LookAt(center);
                    cam.Render();
                    if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();

                    RenderTexture.active = rt;
                    var big = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                    big.ReadPixels(new UnityEngine.Rect(0, 0, rt.width, rt.height), 0, 0);
                    big.Apply();
                    RenderTexture.active = null;
                    // 2x'ten küçült (kenar yumuşar)
                    var small = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                    var src = big.GetPixels();
                    var dst = new Color[Size * Size];
                    for (int y = 0; y < Size; y++)
                        for (int x = 0; x < Size; x++)
                        {
                            Color s = Color.clear;
                            for (int dy = 0; dy < 2; dy++)
                                for (int dx = 0; dx < 2; dx++)
                                    s += src[(y * 2 + dy) * rt.width + x * 2 + dx];
                            dst[y * Size + x] = s / 4f;
                        }
                    small.SetPixels(dst);
                    small.Apply();
                    string path = OutDir + prefab.name + ".png";
                    File.WriteAllBytes(path, small.EncodeToPNG());
                    Object.DestroyImmediate(big);
                    Object.DestroyImmediate(small);
                    Object.DestroyImmediate(go);
                    n++;
                }
                rt.Release();
                AssetDatabase.Refresh();
                foreach (var prefab in set.models)
                {
                    if (prefab == null) continue;
                    var ti = AssetImporter.GetAtPath(OutDir + prefab.name + ".png") as TextureImporter;
                    if (ti == null) continue;
                    ti.textureType = TextureImporterType.Sprite;
                    ti.alphaIsTransparency = true;
                    ti.mipmapEnabled = true;
                    ti.filterMode = FilterMode.Trilinear;
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                }
                Debug.Log($"[Portre] {n} portre çekildi -> {OutDir}");
            }
            finally
            {
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                RenderSettings.fog = fog;
                RenderSettings.ambientMode = amb;
                RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = eq; RenderSettings.ambientGroundColor = gr;
                Object.DestroyImmediate(root);
            }
        }
    }
}
