using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Görünüm kontrolü: çarşının içinden sabit noktalarda göz hizasında ekran görüntüsü alır (Tools/screens/ic_*.png).
    /// Işık/atmosfer değişikliklerini exe çalıştırmadan karşılaştırmak için. Menü: GrandBazaar/World/İç Mekân Görüntüleri
    /// </summary>
    public static class LookShots
    {
        public static readonly Vector3[] Points =
        {
            new Vector3(0, 0, 0), new Vector3(-30, 0, 10), new Vector3(25, 0, -20), new Vector3(40, 0, 30),
            new Vector3(-55, 0, -35), new Vector3(-10, 0, 45),
        };

        [MenuItem("GrandBazaar/World/İç Mekân Görüntüleri")]
        public static void Capture() => Capture("ic");

        /// <summary>Dükkân önünden (3,6 m, göz hizası) yakın görüntüler: Tools/screens/{prefix}_{i}.png</summary>
        public static void CaptureShops(string prefix, int count = 6, int width = 1280, int height = 720, float lookY = 1.2f, float dist = 3.6f)
        {
            var spots = new System.Collections.Generic.List<HideSpot>(Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude));
            spots.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var go = new GameObject("DukkanKamera");
            try
            {
                var cam = go.AddComponent<Camera>();
                if (Camera.main != null) cam.CopyFrom(Camera.main);
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f;
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true; data.stopNaN = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                int step = Mathf.Max(1, spots.Count / count);
                for (int i = 0; i < count && i * step < spots.Count; i++)
                {
                    var st = spots[i * step + 3 % step].transform;
                    var t = st.Find("Tezgah") ?? st;
                    Vector3 front = st.TransformPoint(new Vector3(t.localPosition.x, 0, t.localPosition.z + dist));
                    Vector3 eye = new Vector3(front.x, st.position.y + 1.65f, front.z);
                    Vector3 look = st.TransformPoint(new Vector3(t.localPosition.x, lookY, t.localPosition.z - 0.6f));
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes($"Tools/screens/{prefix}_{i}.png", tex.EncodeToPNG());
                }
                rt.Release();
                Object.DestroyImmediate(tex);
            }
            finally { Object.DestroyImmediate(go); }
        }

        public static void Capture(string prefix, int width = 1280, int height = 720)
        {
            Directory.CreateDirectory("Tools/screens");
            var go = new GameObject("GorunumKamera");
            try
            {
                var cam = go.AddComponent<Camera>();
                var main = Camera.main;
                if (main != null) cam.CopyFrom(main);
                cam.fieldOfView = 65f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 300f;
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.stopNaN = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                for (int i = 0; i < Points.Length; i++)
                {
                    if (!NavMesh.SamplePosition(Points[i], out var hit, 15f, NavMesh.AllAreas)) continue;
                    Vector3 eye = hit.position + Vector3.up * 1.65f;
                    // en uzun açık yöne bak (sokak boyunca)
                    Vector3 best = Vector3.forward; float bestD = -1;
                    for (int a = 0; a < 16; a++)
                    {
                        var dir = Quaternion.Euler(0, a * 22.5f, 0) * Vector3.forward;
                        float d = Physics.Raycast(eye, dir, out var h, 200f) ? h.distance : 200f;
                        if (d > bestD) { bestD = d; best = dir; }
                    }
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(Quaternion.AngleAxis(-6f, Vector3.Cross(Vector3.up, best)) * best));
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes($"Tools/screens/{prefix}_{i}.png", tex.EncodeToPNG());
                }
                rt.Release();
                Object.DestroyImmediate(tex);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
