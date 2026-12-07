using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Harita turu: yürünebilir her yeri göz hizasında gezer, bozuk yerleri arar. Sahneyi değiştirmez.
    /// 1) Delikler: arka plan mor, her noktada beş yöne bakılır; mor piksel = çarşının içinden dışarısı görünüyor (Tools/tur_delik.txt).
    /// 2) Görüntüler: seyrek noktalarda dört yöne, biraz yukarı bakan kareler (Tools/screens/tur_N.png + Tools/tur_kareler.txt).
    /// </summary>
    public static class MapTour
    {
        const float Eye = 1.65f;

        /// <summary>Yürünebilir alanda en az gap m aralıklı noktalar (dünya merkezinden erişilebilen).</summary>
        public static List<Vector3> Points(float gap)
        {
            var list = new List<Vector3>();
            var starts = Object.FindObjectsByType<SpawnPoint>(FindObjectsInactive.Exclude);
            NavMesh.SamplePosition(starts[0].transform.position, out NavMeshHit origin, 3f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            for (float z = -130; z <= 130; z += 1f)
                for (float x = -130; x <= 130; x += 1f)
                {
                    if (!NavMesh.SamplePosition(new Vector3(x, 0.1f, z), out NavMeshHit h, 0.5f, NavMesh.AllAreas)) continue;
                    if (!NavMesh.FindClosestEdge(h.position, out NavMeshHit e, NavMesh.AllAreas) || e.distance < 0.5f) continue;
                    bool near = false;
                    foreach (Vector3 p in list) if ((p - h.position).sqrMagnitude < gap * gap) { near = true; break; }
                    if (near) continue;
                    if (!NavMesh.CalculatePath(origin.position, h.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    list.Add(h.position);
                }
            return list;
        }

        /// <summary>Yalnız dışarıdan görünmesi gereken çatı parçası mı?</summary>
        public static bool IsOutside(Renderer r)
        {
            string m = r.sharedMaterial != null ? r.sharedMaterial.name : "";
            return m == "M_Kiremit" || m == "M_Kursun" || m == "M_Kubbecik";
        }

        static Camera MakeCamera(bool post)
        {
            var go = new GameObject("TurKamera");
            var cam = go.AddComponent<Camera>();
            if (Camera.main != null) cam.CopyFrom(Camera.main);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f;
            var d = go.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = post;
            return cam;
        }

        static string F(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.0} {1:0.0} {2:0.0}", v.x, v.y, v.z);

        [MenuItem("GrandBazaar/World/Harita Turu/1 Delikleri Ara")]
        public static void Leaks() => Leaks(3.5f, 160);

        public static void Leaks(float gap, int size)
        {
            var pts = Points(gap);
            var cam = MakeCamera(false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(1, 0, 1, 1);
            cam.fieldOfView = 90f; cam.aspect = 1f;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var sb = new StringBuilder();
            int bad = 0;
            // dış çatı yüzeyleri de mor: içeriden hiçbiri görünmemeli (turuncu kiremit parçaları)
            var outside = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            outside.SetColor("_BaseColor", new Color(1, 0, 1, 1));
            var swapped = new List<(Renderer r, Material[] m)>();
            foreach (Renderer r in GameObject.Find("World_Kapalicarsi").GetComponentsInChildren<Renderer>())
            {
                if (!IsOutside(r)) continue;
                var old = r.sharedMaterials;
                swapped.Add((r, old));
                var now = new Material[old.Length];
                for (int i = 0; i < now.Length; i++) now[i] = outside;
                r.sharedMaterials = now;
            }
            try
            {
                var dirs = new[] { Quaternion.Euler(-90, 0, 0), Quaternion.Euler(-12, 0, 0), Quaternion.Euler(-12, 90, 0), Quaternion.Euler(-12, 180, 0), Quaternion.Euler(-12, 270, 0) };
                foreach (Vector3 p in pts)
                    foreach (Quaternion q in dirs)
                    {
                        cam.transform.SetPositionAndRotation(p + Vector3.up * Eye, q);
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                        RenderTexture.active = null;
                        Color32[] px = tex.GetPixels32();
                        int n = 0; float sx = 0, sy = 0;
                        for (int i = 0; i < px.Length; i++)
                            if (px[i].r > 225 && px[i].b > 225 && px[i].g < 40) { n++; sx += i % size; sy += i / size; }
                        if (n == 0) continue;
                        bad++;
                        Vector3 dir = cam.ViewportPointToRay(new Vector3((sx / n + 0.5f) / size, (sy / n + 0.5f) / size, 0)).direction;
                        sb.AppendLine($"{n} {F(p + Vector3.up * Eye)} {dir.x.ToString("0.000", CultureInfo.InvariantCulture)} {dir.y.ToString("0.000", CultureInfo.InvariantCulture)} {dir.z.ToString("0.000", CultureInfo.InvariantCulture)}");
                    }
            }
            finally
            {
                foreach (var (r, m) in swapped) r.sharedMaterials = m;
                Object.DestroyImmediate(outside);
                RenderSettings.fog = fog;
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(cam.gameObject);
                Object.DestroyImmediate(tex);
            }
            File.WriteAllText("Tools/tur_delik.txt", sb.ToString());
            Debug.Log($"[Tur] {pts.Count} nokta, {bad} karede delik.");
        }

        [MenuItem("GrandBazaar/World/Harita Turu/2 Görüntüleri Al")]
        public static void Shots() => Shots(11f, 480, 270, 24);

        public static void Shots(float gap, int w, int h, int perSheet)
        {
            var list = new List<(Vector3, Vector3)>();
            var sb = new StringBuilder();
            foreach (Vector3 p in Points(gap))
                for (int k = 0; k < 4; k++)
                {
                    Vector3 eye = p + Vector3.up * Eye;
                    Vector3 d = Quaternion.Euler(0, k * 90f, 0) * Vector3.forward;
                    if (Physics.Raycast(eye, d, 2.2f, ~0, QueryTriggerInteraction.Ignore)) continue;   // duvara bakma
                    sb.AppendLine($"{list.Count / perSheet} {list.Count % perSheet} {F(eye)} {k * 90}");
                    list.Add((eye, eye + d * 3f + Vector3.up * 0.75f));
                }
            for (int s = 0; s * perSheet < list.Count; s++)
                CheckShots.Sheet($"tur_{s}", list.GetRange(s * perSheet, Mathf.Min(perSheet, list.Count - s * perSheet)), w, h);
            File.WriteAllText("Tools/tur_kareler.txt", sb.ToString());
            Debug.Log($"[Tur] {list.Count} kare.");
        }
    }
}
