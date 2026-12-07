using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;

namespace GrandBazaar.EditorTools
{
    /// <summary>Kontrol görüntüleri: verilen göz/bakış çiftlerini tek sayfada (4 sütun) Tools/screens/{name}.png'ye çizer.</summary>
    public static class CheckShots
    {
        public static void Sheet(string name, List<(Vector3 eye, Vector3 look)> shots, int w = 480, int h = 270, int colsN = 4)
        {
            var go = new GameObject("KontrolKamera");
            try
            {
                var cam = go.AddComponent<Camera>();
                if (Camera.main != null) cam.CopyFrom(Camera.main);
                cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 300f;
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                int rows = Mathf.CeilToInt(shots.Count / (float)colsN);
                var tex = new Texture2D(w * colsN, h * rows, TextureFormat.RGB24, false);
                for (int i = 0; i < shots.Count; i++)
                {
                    cam.transform.SetPositionAndRotation(shots[i].eye, Quaternion.LookRotation(shots[i].look - shots[i].eye));
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), (i % colsN) * w, (rows - 1 - i / colsN) * h);
                    RenderTexture.active = null;
                }
                tex.Apply();
                Directory.CreateDirectory("Tools/screens");
                File.WriteAllBytes($"Tools/screens/{name}.png", tex.EncodeToPNG());
                cam.targetTexture = null; rt.Release();
                Object.DestroyImmediate(tex);
            }
            finally { Object.DestroyImmediate(go); }
        }

        public static void CutWalls()
        {
            var shots = new List<(Vector3, Vector3)>();
            foreach (Transform w in GameObject.Find("Bazaar_Blocks").transform.Find("Kesim_Duvar"))
                foreach (float s in new[] { 1f, -1f })
                {
                    Vector3 c = new Vector3(w.position.x, 0, w.position.z);
                    if (!NavMesh.SamplePosition(c + w.forward * s * 1.6f, out var h, 0.8f, NavMesh.AllAreas)) continue;
                    if (!NavMesh.Raycast(h.position, h.position + w.forward * s * 5.5f, out var hit, NavMesh.AllAreas)) hit.position = h.position + w.forward * s * 5.5f;
                    shots.Add((hit.position + Vector3.up * 1.65f, c + Vector3.up * 3.0f));
                    break;
                }
            Debug.Log($"[Kontrol] {shots.Count} duvar");
            Sheet("kesim_duvar", shots);
        }
    }
}
