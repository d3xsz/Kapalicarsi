using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Bölge sınırlarının sokak ağızlarına çarşı kapısı kurar (Assets/_Project/Data/ZoneBarriers.json,
    /// Tools/zone_map_build.py üretir).
    /// Her kapı: iki yanda taş söve, üstte kırmızı-beyaz lento, lentodan tonoza kadar alınlık duvarı (hep görünür)
    /// ve lentonun altında bölge kapanınca yukarıdan aşağı inen kepenk (RollShutter; çarpışır, NavMesh'i keser).
    /// Kapı çizgisine değen vitrin/tabela/tezgâh/kepenkler kapıdan 0,6 m geride bitecek şekilde kısaltılır.
    /// İç ve orta sınırın aynı sokak ağzına düştüğü yerde tek kapı kurulur (iç bölge önce kapandığı için iç kapı).
    /// Sıra: Dükkân ve Spawn Yerleştir → Bölge Bariyerleri Yerleştir → (World) Kapalıçarşı Görünümünü Kur.
    /// </summary>
    public static class ZoneBarrierPlacer
    {
        const string JsonPath = "Assets/_Project/Data/ZoneBarriers.json";
        const string ParentName = "ZoneBarriers";
        const string MeshPath = "Assets/_Project/Art/Generated/Gate_Meshes.asset";
        const float MaxPieceLength = 3f;
        const float ShutterHeight = 3.9f;
        const float LintelBottom = 3.9f, LintelTop = 4.4f;
        const float Thickness = 0.25f;
        const float JambWidth = 0.55f, JambDepth = 0.7f;
        const float ShopClearance = 0.6f;
        const float DuplicateDistance = 1.5f;

        [Serializable]
        class BarrierFile
        {
            public float endOverlap = 0.6f;
            public BarrierData[] barriers;
        }

        [Serializable]
        class BarrierData
        {
            public int zone;
            public float[] a;
            public float[] b;
        }

        [MenuItem("GrandBazaar/Graybox/Bölge Bariyerleri Yerleştir")]
        public static void PlaceMenu() => Debug.Log(Place());

        public static string Place()
        {
            TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath);
            if (json == null) return $"[Bariyer] {JsonPath} yok. Önce Tools/zone_map_build.py çalıştırın.";
            BarrierFile file = JsonUtility.FromJson<BarrierFile>(json.text);

            Transform parent = ResetParent(ParentName);
            Physics.SyncTransforms();
            var mats = new Mats
            {
                shutter = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_Kepenk.mat"),
                stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/World/M_Ayak.mat"),
                lintel = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/World/M_Kemer.mat"),
                wall = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/World/M_Siva.mat"),
            };
            var meshes = new List<Mesh>();

            // iç sınır önce: aynı ağza düşen orta sınır kapısı atlanır
            var list = new List<BarrierData>(file.barriers);
            list.Sort((x, y) => x.zone.CompareTo(y.zone));
            var mids = new List<Vector3>();
            int[] counts = new int[2];
            int pieces = 0, trimmed = 0, skipped = 0;
            foreach (BarrierData d in list)
            {
                var a = new Vector3(d.a[0], 0f, d.a[1]);
                var b = new Vector3(d.b[0], 0f, d.b[1]);
                var mid = (a + b) * 0.5f;
                bool dup = false;
                foreach (var m in mids) if (Vector3.Distance(m, mid) < DuplicateDistance) dup = true;
                if (dup) { skipped++; continue; }
                mids.Add(mid);
                ZoneId zone = (ZoneId)d.zone;
                counts[d.zone]++;
                pieces += CreateGate(parent, zone, counts[d.zone], a, b, mats, meshes, ref trimmed);
            }
            SaveMeshes(meshes);
            AddShopShutterRollers();
            // vitrini tamamen kalkan dükkân (kapıya çok yakın) bütünüyle kaldırılır
            int removedShops = 0;
            foreach (var hs in UnityEngine.Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Include))
            {
                var vit = hs.transform.Find("Vitrin");
                if (vit != null && !vit.gameObject.activeSelf && hs.gameObject.activeSelf)
                {
                    Undo.RecordObject(hs.gameObject, "Dükkân kaldır");
                    hs.gameObject.SetActive(false);
                    removedShops++;
                }
            }
            EditorSceneManager.MarkSceneDirty(parent.gameObject.scene);
            return $"[Bariyer] İç sınır: {counts[0]} kapı | Orta sınır: {counts[1]} kapı | çift olduğu için atlanan: {skipped} | " +
                   $"{pieces} kepenk parçası | kısaltılan dükkân parçası: {trimmed} | kaldırılan dükkân: {removedShops}";
        }

        class Mats { public Material shutter, stone, lintel, wall; }

        static int CreateGate(Transform parent, ZoneId zone, int index, Vector3 a, Vector3 b, Mats mats, List<Mesh> meshes, ref int trimmed)
        {
            string zoneName = zone == ZoneId.Inner ? "Ic" : "Orta";
            Vector3 n = (b - a).normalized;
            Vector3 mid = (a + b) * 0.5f;
            Vector3 m = Vector3.Cross(Vector3.up, n).normalized;   // kapı düzleminin normali (sokak yönü)

            // uçlar: ortadan iki yana cepheye (blok/duvar) ışın
            Vector3 ea = End(mid, -n, (b - a).magnitude), eb = End(mid, n, (b - a).magnitude);
            float len = Vector3.Distance(ea, eb);
            mid = (ea + eb) * 0.5f;

            trimmed += TrimShops(mid, m, n, len / 2f);

            GameObject root = new GameObject($"Bariyer_{zoneName}_{index:00}");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(m, Vector3.up));
            // yerel eksenler: x = kapı boyunca (n veya -n), z = sokak yönü (m)

            // --- çerçeve (hep görünür, çarpıştırıcısız)
            var frame = new GameObject("Cerceve").transform;
            frame.SetParent(root.transform, false);
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (float s in new[] { -1f, 1f })
            {
                // söve: yarısı cepheye gömülü
                Box(frame, "Sove", cube, mats.stone, new Vector3(s * (len / 2 - JambWidth * 0.2f), LintelTop / 2, 0), new Vector3(JambWidth, LintelTop, JambDepth));
            }
            var lintelMesh = TiledBox($"Lento_{zoneName}_{index:00}", len + JambWidth, LintelTop - LintelBottom, JambDepth * 0.9f, (len + JambWidth) / 1.2f);
            meshes.Add(lintelMesh);
            Box(frame, "Lento", lintelMesh, mats.lintel, new Vector3(0, (LintelBottom + LintelTop) / 2, 0), Vector3.one);
            var tymp = Tympanum($"Alinlik_{zoneName}_{index:00}", root.transform, len + JambWidth, LintelTop);
            if (tymp != null)
            {
                meshes.Add(tymp);
                Box(frame, "Alinlik", tymp, mats.wall, Vector3.zero, Vector3.one);
            }

            // --- kepenk (yukarıdan aşağı iner)
            GameObject shutter = new GameObject("Kepenk");
            shutter.transform.SetParent(root.transform, false);
            float inner = len - JambWidth * 0.6f;
            int count = Mathf.Max(1, Mathf.CeilToInt(inner / MaxPieceLength));
            float pieceLen = inner / count;
            for (int i = 0; i < count; i++)
            {
                GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.name = $"Parca_{i:00}";
                piece.transform.SetParent(shutter.transform, false);
                piece.transform.localPosition = new Vector3(-inner / 2 + pieceLen * (i + 0.5f), ShutterHeight / 2, 0);
                piece.transform.localScale = new Vector3(pieceLen + 0.02f, ShutterHeight, Thickness);
                if (mats.shutter != null) piece.GetComponent<MeshRenderer>().sharedMaterial = mats.shutter;
                NavMeshObstacle obstacle = piece.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.size = Vector3.one;
                obstacle.carving = true;
                obstacle.carveOnlyStationary = true;
                piece.AddComponent<RollShutter>();
                piece.SetActive(false);
            }

            ZoneBarrier barrier = root.AddComponent<ZoneBarrier>();
            SerializedObject so = new SerializedObject(barrier);
            so.FindProperty("zone").enumValueIndex = (int)zone;
            so.FindProperty("shutter").objectReferenceValue = shutter;
            so.ApplyModifiedPropertiesWithoutUndo();

            Undo.RegisterCreatedObjectUndo(root, "Kapı");
            return count;
        }

        /// <summary>Ortadan verilen yöne cepheye kadar ışın (dükkân parçalarını yok sayar).</summary>
        static Vector3 End(Vector3 mid, Vector3 dir, float len)
        {
            var o = mid + Vector3.up * 1.0f;
            float best = len / 2 + 0.6f;
            foreach (var hit in Physics.RaycastAll(o, dir, len / 2 + 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<HideSpot>() != null) continue;
                if (hit.collider.GetComponentInParent<ZoneBarrier>() != null) continue;
                Transform t = hit.collider.transform;
                bool block = false;
                for (var x = t; x != null; x = x.parent) if (x.name == "Bazaar_Blocks") block = true;
                if (!block) continue;
                best = Mathf.Min(best, hit.distance);
            }
            return mid + dir * best;
        }

        /// <summary>Kapı düzlemine 0,6 m'den yakın dükkân parçalarını kısaltır (uzun tarafı kalır).</summary>
        static int TrimShops(Vector3 planePoint, Vector3 planeNormal, Vector3 gateDir, float halfLen)
        {
            int count = 0;
            var probe = Physics.OverlapBox(planePoint + Vector3.up * 2f, new Vector3(8f, 2.5f, 8f), Quaternion.LookRotation(planeNormal));
            var done = new HashSet<Transform>();
            foreach (var col in probe)
            {
                var hs = col.GetComponentInParent<HideSpot>();
                if (hs == null) continue;
                foreach (Transform part in hs.transform)
                {
                    if (done.Contains(part)) continue;
                    done.Add(part);
                    if (part.name != "Vitrin" && part.name != "Tabela" && part.name != "Tezgah" && part.name != "Kepenk") continue;
                    // sadece kapı açıklığının iki yanındaki cepheler (bloğun arkasındaki sokaklar değil)
                    float along = Mathf.Abs(Vector3.Dot(part.position - planePoint, gateDir));
                    float extent = Mathf.Abs(Vector3.Dot(part.right, gateDir)) * part.lossyScale.x / 2f
                                 + Mathf.Abs(Vector3.Dot(part.forward, gateDir)) * part.lossyScale.z / 2f;
                    if (along - extent > halfLen + 0.3f) continue;
                    if (TrimPart(part, planePoint, planeNormal)) count++;
                }
            }
            return count;
        }

        static bool TrimPart(Transform part, Vector3 p0, Vector3 nrm)
        {
            Vector3 ax = part.right;                       // parçanın uzun ekseni (yerel x)
            float half = part.lossyScale.x / 2f;
            float halfDepth = part.lossyScale.z / 2f;
            float c = Vector3.Dot(part.position - p0, nrm);
            float slope = Vector3.Dot(ax, nrm);
            float depthReach = Mathf.Abs(Vector3.Dot(part.forward, nrm)) * halfDepth;
            if (Mathf.Abs(slope) < 0.25f)
            {
                // kapıya paralel parça: tamamen yakınsa kapat
                if (Mathf.Abs(c) - depthReach < ShopClearance) { part.gameObject.SetActive(false); return true; }
                return false;
            }
            // parça boyunca t (-half..half) için kapı düzlemine işaretli uzaklık: c + t*slope
            float clear = ShopClearance + depthReach;
            float t0 = (-clear - c) / slope, t1 = (clear - c) / slope;
            if (t0 > t1) { var tmp = t0; t0 = t1; t1 = tmp; }
            if (Mathf.Min(t1, half) - Mathf.Max(t0, -half) < 0.05f) return false;    // çakışma yok (tekrar çalıştırmada kesmez)
            float leftLen = Mathf.Max(0, t0 - (-half)), rightLen = Mathf.Max(0, half - t1);
            float newMin, newMax;
            if (leftLen >= rightLen) { newMin = -half; newMax = t0; } else { newMin = t1; newMax = half; }
            float newLen = newMax - newMin;
            if (newLen < 1.0f) { part.gameObject.SetActive(false); return true; }
            float centerShift = (newMin + newMax) / 2f;
            Undo.RecordObject(part, "Dükkân kısalt");
            part.position += ax * centerShift;
            var ls = part.localScale;
            ls.x *= newLen / (2f * half);
            part.localScale = ls;
            return true;
        }

        /// <summary>Lentodan tonoza kadar alınlık: üst kenar tonoz çarpıştırıcısına ışınla bulunur.</summary>
        static Mesh Tympanum(string name, Transform gate, float width, float bottom)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int seg = Mathf.Max(4, Mathf.CeilToInt(width / 0.25f));
            var tops = new float[seg + 1];
            bool any = false;
            for (int i = 0; i <= seg; i++)
            {
                float x = -width / 2 + width * i / seg;
                Vector3 w = gate.TransformPoint(new Vector3(x, bottom, 0));
                float top = bottom;
                foreach (var hit in Physics.RaycastAll(w + Vector3.up * 0.05f, Vector3.up, 12f))
                    if (hit.collider is MeshCollider && hit.collider.name.StartsWith("Tonoz")) { top = Mathf.Max(top, w.y + 0.05f + hit.distance + 0.05f); any = true; break; }
                if (top <= bottom + 0.01f) top = bottom + 3.5f;   // tavan bulunamazsa sabit yükseklik
                tops[i] = top;
            }
            if (!any) return null;
            foreach (float face in new[] { -1f, 1f })
            {
                float z = face * 0.12f;
                for (int i = 0; i < seg; i++)
                {
                    float x0 = -width / 2 + width * i / seg, x1 = -width / 2 + width * (i + 1) / seg;
                    int k = v.Count;
                    v.Add(new Vector3(x0, bottom, z)); v.Add(new Vector3(x1, bottom, z));
                    v.Add(new Vector3(x1, tops[i + 1], z)); v.Add(new Vector3(x0, tops[i], z));
                    uv.Add(new Vector2(x0 / 3, bottom / 3)); uv.Add(new Vector2(x1 / 3, bottom / 3));
                    uv.Add(new Vector2(x1 / 3, tops[i + 1] / 3)); uv.Add(new Vector2(x0 / 3, tops[i] / 3));
                    var nrm = Vector3.Cross(v[k + 1] - v[k], v[k + 2] - v[k]);
                    if (Vector3.Dot(nrm, new Vector3(0, 0, face)) >= 0) t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                    else t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>u yönünde döşenen UV'li kutu (lento: kırmızı-beyaz taşlar).</summary>
        static Mesh TiledBox(string name, float w, float h, float d, float uTiles)
        {
            var mesh = UnityEngine.Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
            mesh.name = name;
            var v = mesh.vertices;
            var uv = mesh.uv;
            for (int i = 0; i < v.Length; i++)
            {
                uv[i] = new Vector2((v[i].x + 0.5f) * uTiles, uv[i].y);
                v[i] = Vector3.Scale(v[i], new Vector3(w, h, d));
            }
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.RecalculateBounds();
            return mesh;
        }

        static GameObject Box(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.isStatic = true;
            return go;
        }

        /// <summary>Dükkân kepenklerine yukarıdan aşağı inme bileşeni ekler.</summary>
        static void AddShopShutterRollers()
        {
            foreach (var hs in UnityEngine.Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Include))
            {
                var k = hs.transform.Find("Kepenk");
                if (k != null && k.GetComponent<RollShutter>() == null) Undo.AddComponent<RollShutter>(k.gameObject);
            }
        }

        static void SaveMeshes(List<Mesh> meshes)
        {
            var holder = AssetDatabase.LoadMainAssetAtPath(MeshPath);
            if (holder == null)
            {
                holder = new Mesh { name = "Gate_Meshes" };
                AssetDatabase.CreateAsset(holder, MeshPath);
            }
            else
                foreach (var sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(MeshPath))
                    AssetDatabase.RemoveObjectFromAsset(sub);
            foreach (var m in meshes) AssetDatabase.AddObjectToAsset(m, holder);
            AssetDatabase.SaveAssets();
        }

        static Transform ResetParent(string name)
        {
            GameObject parent = GameObject.Find(name);
            if (parent == null)
            {
                parent = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(parent, "Parent");
            }
            for (int i = parent.transform.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(parent.transform.GetChild(i).gameObject);
            return parent.transform;
        }
    }
}
