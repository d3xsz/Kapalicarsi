using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Tek bir dükkânı sahneden kaldırır (dünyanın geri kalanını yeniden kurmadan):
    /// saklanma yeri kapatılır (kapı yüzünden kaldırılan dükkânlar gibi; yeniden kurulumlar onu zaten atlar),
    /// ayrı süsleri (tabela çerçevesi, tezgâh malı, tezgâh süsü) silinir, toplu dükkân mesh'lerinden de
    /// dükkânın önündeki kutuya düşen üçgenler çıkarılır (vitrin, iç oda, tabela yazısı, saçak, tezgâh panosu).
    /// </summary>
    public static class ShopRemover
    {
        [MenuItem("GrandBazaar/World/Seçili Dükkânı Kaldır")]
        static void RemoveSelected()
        {
            var go = Selection.activeGameObject;
            var spot = go != null ? go.GetComponentInParent<HideSpot>() : null;
            if (spot == null) { Debug.LogError("[Dükkân] Bir dükkân (HideSpot) seçin."); return; }
            Remove(spot.name, false);
        }

        /// <summary>dryRun: sadece sayar, hiçbir şeyi değiştirmez.</summary>
        public static string Remove(string spotName, bool dryRun)
        {
            var world = GameObject.Find("World_Kapalicarsi");
            HideSpot spot = null;
            foreach (var h in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Include))
                if (h.name == spotName) spot = h;
            if (world == null || spot == null) return "dükkân bulunamadı: " + spotName;
            Transform st = spot.transform, vit = st.Find("Vitrin"), tez = st.Find("Tezgah");
            if (vit == null) return "vitrin yok";

            // dükkânın kendi kutusu (yerel): vitrin genişliği + kenar, tabelanın üstüne kadar, tezgâhın önüne kadar
            Vector3 vp = vit.localPosition, vs = vit.localScale;
            float zFront = tez != null ? tez.localPosition.z + tez.localScale.z / 2f : vp.z + 1f;
            var box = new Bounds();
            box.SetMinMax(new Vector3(vp.x - vs.x / 2f - 0.5f, -0.2f, vp.z - vs.z / 2f - 0.05f),
                          new Vector3(vp.x + vs.x / 2f + 0.5f, 4.8f, zFront + 0.9f));

            var log = new System.Text.StringBuilder();
            int total = 0;
            foreach (string group in new[] { "Dukkanlar", "DukkanSuslemeleri" })
            {
                Transform g = world.transform.Find(group);
                if (g == null) continue;
                foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh mesh = mf.sharedMesh;
                    if (mesh == null) continue;
                    Vector3[] v = mesh.vertices;
                    Matrix4x4 toShop = st.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    int removed = 0;
                    var keep = new List<int>[mesh.subMeshCount];
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        int[] t = mesh.GetTriangles(s);
                        keep[s] = new List<int>(t.Length);
                        for (int i = 0; i < t.Length; i += 3)
                        {
                            Vector3 c = toShop.MultiplyPoint3x4((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f);
                            if (box.Contains(c)) { removed++; continue; }
                            keep[s].Add(t[i]); keep[s].Add(t[i + 1]); keep[s].Add(t[i + 2]);
                        }
                    }
                    if (removed == 0) continue;
                    total += removed;
                    log.Append($"{group}/{mf.name}: {removed} üçgen; ");
                    if (dryRun) continue;
                    for (int s = 0; s < mesh.subMeshCount; s++) mesh.SetTriangles(keep[s], s, true);
                    EditorUtility.SetDirty(mesh);
                }
            }

            var separate = new[] { "TabelaSusleri/Tabela_", "TezgahMallari/Mal_", "TezgahSusleri/Sus_" };
            foreach (string path in separate)
            {
                Transform t = world.transform.Find(path + spotName);
                if (t == null) continue;
                log.Append($"{path}{spotName} silindi; ");
                if (!dryRun) Object.DestroyImmediate(t.gameObject);
            }
            if (!dryRun)
            {
                spot.gameObject.SetActive(false);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(st.gameObject.scene);
                Debug.Log($"[Dükkân] {spotName} kaldırıldı. {log}");
            }
            return $"{(dryRun ? "deneme" : "yapıldı")}: toplam {total} üçgen. {log}";
        }
    }
}
