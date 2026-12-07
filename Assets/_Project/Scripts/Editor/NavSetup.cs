using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Graybox sahnesinin NavMesh'ini pişirir. Bloklar veya dükkânlar her yeniden üretildiğinde tekrar çalıştırın.
    /// 1) Görünen mesh'lerden normal pişirme (tavan pencerelerinin ışık hüzmeleri hariç: katı değiller, sokakları kesiyorlardı).
    /// 2) Temizlik: sadece çarşı içinden (NPC başlangıç noktasından) yürünerek ulaşılan üçgenler kalır;
    ///    çatı üstleri, blok içleri ve çarşı dışı atılır. Kalan üçgenlerden NavMesh ince bir aşınmayla yeniden kurulur.
    /// 3) Çarşının zemini her yerde y = 0: üçgenler düzlenir. Yoksa yürüyüş alanı duvar dibindeki eşyalara tırmanıp görünmez
    ///    rampalar oluşturur, NPC'ler havada yürür. Yükseklik oyuncununkiyle aynıdır (CharacterController.skinWidth).
    /// </summary>
    public static class NavSetup
    {
        const string SurfaceName = "NavMesh";
        const string DataPath = "Assets/_Project/Scenes/Graybox_NavMesh.asset";
        static readonly Vector3 DefaultOrigin = new Vector3(-15f, 0f, -0.5f);   // Cevahir Bedesteni (NpcSpawner ile aynı)

        internal const float WalkY = 0.08f;

        /// <summary>Pişirmeden, eldeki NavMesh'i aynı sınırlarla zemine oturtur.</summary>
        [MenuItem("GrandBazaar/Graybox/NavMesh'i Zemine Oturt")]
        public static void FlattenMenu()
        {
            var go = GameObject.Find(SurfaceName);
            var surface = go != null ? go.GetComponent<NavMeshSurface>() : null;
            if (surface == null) { Debug.LogWarning("[NavMesh] Sahnede yüzey yok."); return; }
            NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
            var m = new UnityEngine.Mesh { name = "NavKaynak", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < tri.indices.Length; i += 3) AddUp(v, t, tri.vertices[tri.indices[i]], tri.vertices[tri.indices[i + 1]], tri.vertices[tri.indices[i + 2]]);
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            Debug.Log(BuildClean(surface, m) ? "[NavMesh] Zemine oturtuldu." : "[NavMesh] Zemine oturtulamadı.");
        }

        /// <summary>Üçgeni düzleyip yukarı bakan yüzle ekler.</summary>
        static void AddUp(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            a.y = b.y = c.y = 0f;
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            if (Vector3.Cross(b - a, c - a).y >= 0f) tris.AddRange(new[] { i, i + 1, i + 2 });
            else tris.AddRange(new[] { i, i + 2, i + 1 });
        }

        [MenuItem("GrandBazaar/Graybox/NavMesh Pişir")]
        public static void BakeMenu() => Debug.Log(Bake());

        public static string Bake()
        {
            GameObject go = GameObject.Find(SurfaceName);
            if (go == null)
            {
                go = new GameObject(SurfaceName);
                Undo.RegisterCreatedObjectUndo(go, "NavMesh");
            }
            NavMeshSurface surface = go.GetComponent<NavMeshSurface>();
            if (surface == null) surface = go.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;

            go.transform.position = Vector3.zero;
            int ignored = IgnoreVisualOnly();

            // 1) normal pişirme
            surface.RemoveData();
            surface.navMeshData = null;
            surface.BuildNavMesh();
            if (surface.navMeshData == null) return "[NavMesh] Pişirme başarısız.";
            int before = NavMesh.CalculateTriangulation().indices.Length / 3;

            // 2) ulaşılabilir sokaklar
            UnityEngine.Mesh walk = ReachableMesh(Origin(), out int kept, out int total);
            if (walk == null) return "[NavMesh] Başlangıç noktası NavMesh üzerinde değil; temizlik yapılmadı.";

            if (!BuildClean(surface, walk)) return "[NavMesh] Temiz NavMesh kurulamadı.";

            NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
            return $"[NavMesh] Pişirildi: ilk {before} üçgen, ulaşılabilir {kept}/{total}; temiz NavMesh {tri.indices.Length / 3} üçgen. " +
                   $"Hariç tutulan görsel parça: {ignored}.";
        }

        static Vector3 Origin()
        {
            var spawner = Object.FindAnyObjectByType<NpcSpawner>();
            var p = spawner != null ? new SerializedObject(spawner).FindProperty("reachabilityOrigin") : null;
            return p != null ? p.vector3Value : DefaultOrigin;
        }

        /// <summary>Kurar; yeniden kurulumda ana sokaklardan kopan küçük adacıklar kalırsa ayıklayıp bir daha kurar.</summary>
        static bool BuildClean(NavMeshSurface surface, UnityEngine.Mesh walk)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                if (!BuildOnce(surface, walk)) return false;
                walk = ReachableMesh(Origin(), out int kept, out int total);
                if (walk == null) return false;
                Debug.Log($"[NavMesh] {pass + 1}. kurulum: ulaşılabilir {kept}/{total}");
                if (kept == total) { Object.DestroyImmediate(walk); break; }
            }
            return true;
        }

        /// <summary>Düz kaynak üçgenlerden NavMesh'i kurar, kaydeder ve yürüyüş yüksekliğini WalkY'ye getirir (walk silinir).</summary>
        static bool BuildOnce(NavMeshSurface surface, UnityEngine.Mesh walk)
        {
            var settings = NavMesh.GetSettingsByID(surface.agentTypeID);
            settings.agentRadius = 0.04f;          // kaynak üçgenler zaten 0,5 m aşınmış: tek adım. 0 olmaz: kenardaki noktalara yol bulunamıyor
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.04f;             // kaba çözünürlük dar geçitleri kapatıyordu
            settings.overrideTileSize = true;
            settings.tileSize = 256;
            settings.minRegionArea = 1f;
            var src = new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Mesh,
                sourceObject = walk,
                transform = Matrix4x4.identity,
                area = 0,
            };
            Bounds b = walk.bounds;
            b.Expand(new Vector3(2f, 4f, 2f));
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, new List<NavMeshBuildSource> { src }, b, Vector3.zero, Quaternion.identity);
            if (data == null) return false;
            data.name = "Graybox_NavMesh";

            NavMesh.RemoveAllNavMeshData();
            surface.RemoveData();
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(DataPath) != null) AssetDatabase.DeleteAsset(DataPath);
            AssetDatabase.CreateAsset(data, DataPath);
            surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(DataPath);
            // kurulum yüzeyi bir iki adım yukarı yuvarlar: fark, yüzey nesnesinin yüksekliğiyle alınır
            surface.transform.position = Vector3.zero;
            surface.AddData();
            float y = NavMesh.CalculateTriangulation().vertices[0].y;
            surface.RemoveData();
            surface.transform.position = new Vector3(0f, WalkY - y, 0f);
            surface.AddData();
            Object.DestroyImmediate(walk);
            EditorUtility.SetDirty(surface);
            EditorSceneManager.MarkSceneDirty(surface.gameObject.scene);
            return true;
        }

        /// <summary>Katı olmayan görsel parçaları (ışık hüzmeleri) pişirmeden hariç tutar.</summary>
        static int IgnoreVisualOnly()
        {
            int n = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                if (r.name != "Huzme") continue;
                var m = r.GetComponent<NavMeshModifier>();
                if (m == null) m = Undo.AddComponent<NavMeshModifier>(r.gameObject);
                m.ignoreFromBuild = true;
                n++;
            }
            return n;
        }

        /// <summary>İlk pişirmenin üçgenlerinden, başlangıç noktasından tam yolla ulaşılanlar (dünya koordinatında tek mesh).</summary>
        static UnityEngine.Mesh ReachableMesh(Vector3 origin, out int kept, out int total)
        {
            kept = total = 0;
            if (!NavMesh.SamplePosition(origin, out NavMeshHit o, 5f, NavMesh.AllAreas)) return null;
            NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
            var path = new NavMeshPath();
            var verts = new List<Vector3>();
            var tris = new List<int>();
            total = tri.indices.Length / 3;
            for (int t = 0; t < total; t++)
            {
                Vector3 a = tri.vertices[tri.indices[t * 3]], b = tri.vertices[tri.indices[t * 3 + 1]], c = tri.vertices[tri.indices[t * 3 + 2]];
                Vector3 cen = (a + b + c) / 3f;
                if (!NavMesh.SamplePosition(cen, out NavMeshHit h, 0.3f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(o.position, h.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                AddUp(verts, tris, a, b, c);
                kept++;
            }
            var m = new UnityEngine.Mesh { name = "NavKaynak", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
