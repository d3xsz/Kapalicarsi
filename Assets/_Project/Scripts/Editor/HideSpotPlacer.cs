using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Graybox bloklarının sokağa bakan her cephesini dükkânlara böler. Her dükkân bir saklama
    /// noktasıdır (HideSpot): vitrin, tabela, önünde tezgâh ve kapanınca inen kepenk.
    /// Ardından doğma noktalarını (SpawnPoint) yerleştirir.
    /// "HideSpots" ve "SpawnPoints" altındaki her şey yeniden üretilir.
    /// Önce blokları kurun (GrandBazaar/Graybox/Blokları JSON'dan Kur).
    /// </summary>
    public static class HideSpotPlacer
    {
        // Ayarlar (öneri değerler, playtest'te değişebilir)
        const float ShopWidth = 8f;            // hedef dükkân genişliği
        const float MinFaceLength = 4f;        // bundan kısa cepheye dükkân konmaz
        const float MinBlockThickness = 3.5f;  // bundan ince bloklar duvar/kolon gibi kalır, dükkân konmaz
        const float ShopfrontHeight = 3.5f;
        public const float SignHeight = 0.75f;
        /// <summary>Eski tabela genişliğinden (vitrinin %70'i) yenisi: %70'i, en az 2,4 m (daha dar olan daralmaz), en çok 4,4 m.</summary>
        public static float SignWidth(float oldWidth) => Mathf.Min(4.4f, Mathf.Min(oldWidth, Mathf.Max(2.4f, oldWidth * 0.7f)));
        const float CounterMaxWidth = 5f;
        const float CounterFullDepth = 1.1f;   // geniş sokakta tezgâh derinliği
        const float CounterHalfDepth = 0.55f;  // orta genişlikte sokakta
        const float FreeForFullCounter = 5f;   // cepheden karşıya en az bu kadar boşluk varsa tam tezgâh
        const float FreeForHalfCounter = 3.5f; // bundan dar sokakta tezgâh yok, sadece vitrin
        const int SearchSpawnsPerZone = 8;
        const float GridStep = 2f;
        static readonly Vector2 MapMin = new Vector2(-100f, -91.5f);
        static readonly Vector2 MapMax = new Vector2(100f, 91.5f);
        // Cevahir Bedesteni avlusunun yaklaşık merkezi (plan px 425,460)
        static readonly Vector3 BedestenCenter = new Vector3(-15f, 0f, -0.5f);

        const string JsonPath = "Assets/_Project/Data/GrayboxBlocks.json";
        const string ShopParentName = "HideSpots";
        const string SpawnParentName = "SpawnPoints";
        const string BlocksParentName = "Bazaar_Blocks";

        static readonly Color[] ShopColors =
        {
            new Color(0.86f, 0.80f, 0.66f), // krem taş
            new Color(0.55f, 0.36f, 0.22f), // ahşap
            new Color(0.55f, 0.16f, 0.14f), // koyu kırmızı
            new Color(0.16f, 0.36f, 0.52f), // çini mavisi
            new Color(0.78f, 0.62f, 0.25f)  // altın
        };

        [Serializable]
        class BlockFile { public BlockData[] blocks; }

        [Serializable]
        class BlockData
        {
            public string name;
            public string kind;
            public float[] center;
            public float[] size;
            public float yaw;
            public float[] points;
        }

        [MenuItem("GrandBazaar/Graybox/Dükkân ve Spawn Yerleştir")]
        public static void PlaceMenu() => Debug.Log(Place());

        public static string Place()
        {
            ZoneManager zones = UnityEngine.Object.FindAnyObjectByType<ZoneManager>();
            if (zones == null) return "[Dükkân] ZoneManager bulunamadı.";
            if (GameObject.Find(BlocksParentName) == null) return "[Dükkân] Önce blokları kurun.";
            TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath);
            if (json == null) return $"[Dükkân] {JsonPath} bulunamadı.";
            BlockFile file = JsonUtility.FromJson<BlockFile>(json.text);

            // Eski dükkânlar taramayı etkilemesin diye önce temizlenir (sonuç her seferinde aynı).
            Transform shopParent = ResetParent(ShopParentName);
            Transform spawnParent = ResetParent(SpawnParentName);
            Physics.SyncTransforms();

            Material[] shopMats = ShopColors.Select((c, i) => GetMaterial($"M_Dukkan_{i}", c)).ToArray();
            Material counterMat = GetMaterial("M_Tezgah", new Color(0.62f, 0.42f, 0.24f));
            Material signMat = GetMaterial("M_Tabela", new Color(0.22f, 0.18f, 0.15f));
            Material shutterMat = GetMaterial("M_Kepenk", new Color(0.25f, 0.26f, 0.28f));

            // 1) Önce tüm dükkân konumları hesaplanır (fizik sorguları yeni nesnelerden etkilenmesin).
            var shops = new List<ShopSpec>();
            var thinBlocks = new List<string>();
            foreach (BlockData b in file.blocks)
            {
                if (b.kind != "rect" && b.kind != "poly") continue;
                if (b.name.Contains("Kapali")) continue;
                List<Vector2> poly = Footprint(b);
                if (poly == null || poly.Count < 3) continue;
                if (MinThickness(poly) < MinBlockThickness)
                {
                    thinBlocks.Add(b.name);
                    continue;
                }
                if (SignedArea(poly) < 0f) poly.Reverse();

                for (int e = 0; e < poly.Count; e++)
                {
                    Vector2 a = poly[e];
                    Vector2 c = poly[(e + 1) % poly.Count];
                    AddShopsOnFace(a, c, zones, shops);
                }
            }

            // 2) Dükkânları oluştur.
            var counts = new Dictionary<ZoneId, int> { { ZoneId.Inner, 0 }, { ZoneId.Middle, 0 }, { ZoneId.Outer, 0 } };
            int counters = 0;
            foreach (ShopSpec s in shops)
            {
                counts[s.zone]++;
                if (s.counterDepth > 0f) counters++;
                CreateShop(shopParent, s, counts[s.zone], shopMats[(counts[s.zone] * 7 + (int)s.zone) % shopMats.Length],
                    counterMat, signMat, shutterMat);
            }
            Physics.SyncTransforms();

            // 3) Doğma noktaları
            int hideStarts = CreateHideStartSpawns(spawnParent);
            var spawnCandidates = new List<(Vector3 pos, ZoneId zone)>();
            for (float x = MapMin.x; x <= MapMax.x; x += GridStep)
            {
                for (float z = MapMin.y; z <= MapMax.y; z += GridStep)
                {
                    if (!IsOpenGround(x, z)) continue;
                    Vector3 p = new Vector3(x, 0f, z);
                    // Zemine değmeyen kapsül: yaklaşık 1,2 m yarıçapında boşluk ister (tezgâhlardan da uzak).
                    if (Physics.CheckCapsule(p + Vector3.up * 1.4f, p + Vector3.up * 1.8f, 1.2f)) continue;
                    if (!IsEnclosed(p + Vector3.up * 0.5f)) continue;
                    ZoneId? zone = zones.GetZoneAt(p);
                    if (zone.HasValue) spawnCandidates.Add((p, zone.Value));
                }
            }
            var spawnReport = new List<string>();
            foreach (ZoneId z in new[] { ZoneId.Inner, ZoneId.Middle, ZoneId.Outer })
            {
                List<Vector3> chosen = FarthestPointSample(spawnCandidates.Where(c => c.zone == z).Select(c => c.pos).ToList(), SearchSpawnsPerZone);
                int i = 1;
                foreach (Vector3 p in chosen) CreateSearchSpawn(spawnParent, p, z, i++);
                spawnReport.Add($"{ZoneName(z)} {chosen.Count}");
            }

            EditorSceneManager.MarkSceneDirty(shopParent.gameObject.scene);
            return $"[Dükkân] Toplam {shops.Count} dükkân (İç {counts[ZoneId.Inner]}, Orta {counts[ZoneId.Middle]}, Dış {counts[ZoneId.Outer]}), " +
                   $"{counters} tanesinde tezgâh | Dükkânsız ince blok: {string.Join(", ", thinBlocks)} | " +
                   $"Arama spawn: {string.Join(", ", spawnReport)} | Bedesten başlangıç: {hideStarts}";
        }

        /// <summary>Bloğun en dar kalınlığı: her kenarın normali boyunca genişliğin en küçüğü.</summary>
        static float MinThickness(List<Vector2> poly)
        {
            float best = float.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 e = poly[(i + 1) % poly.Count] - poly[i];
                if (e.sqrMagnitude < 1e-6f) continue;
                Vector2 n = new Vector2(e.y, -e.x).normalized;
                float min = float.MaxValue, max = float.MinValue;
                foreach (Vector2 p in poly)
                {
                    float d = Vector2.Dot(p, n);
                    min = Mathf.Min(min, d);
                    max = Mathf.Max(max, d);
                }
                best = Mathf.Min(best, max - min);
            }
            return best;
        }

        struct ShopSpec
        {
            public Vector3 pos;       // cephe üzerindeki orta nokta (zemin)
            public Quaternion rot;    // ileri = sokağa doğru
            public float width;
            public float counterDepth;
            public ZoneId zone;
        }

        static void AddShopsOnFace(Vector2 a, Vector2 c, ZoneManager zones, List<ShopSpec> shops)
        {
            Vector2 d = c - a;
            float len = d.magnitude;
            if (len < MinFaceLength) return;
            Vector2 dirN = d / len;
            Vector2 n2 = new Vector2(dirN.y, -dirN.x); // CCW çokgende dışa bakan normal
            Vector3 n = new Vector3(n2.x, 0f, n2.y);

            int count = Mathf.Max(1, Mathf.RoundToInt(len / ShopWidth));
            float w = len / count;
            for (int i = 0; i < count; i++)
            {
                Vector2 mid2 = a + dirN * (w * (i + 0.5f));
                Vector3 mid = new Vector3(mid2.x, 0f, mid2.y);
                Vector3 front = mid + n * 1.0f;

                // Bu parça gerçekten bir sokağa mı bakıyor?
                if (!IsOpenGround(front.x, front.z)) continue;
                if (Physics.CheckSphere(front + Vector3.up * 1.2f, 0.4f)) continue;
                if (!IsEnclosed(front + Vector3.up * 0.5f)) continue;

                float freeAhead = 12f;
                if (Physics.Raycast(mid + n * 0.05f + Vector3.up, n, out RaycastHit hit, 12f))
                    freeAhead = hit.distance;

                float depth = freeAhead >= FreeForFullCounter ? CounterFullDepth
                            : freeAhead >= FreeForHalfCounter ? CounterHalfDepth
                            : 0f;

                ZoneId? zone = zones.GetZoneAt(front);
                if (!zone.HasValue) continue;

                shops.Add(new ShopSpec
                {
                    pos = mid,
                    rot = Quaternion.LookRotation(n, Vector3.up),
                    width = w,
                    counterDepth = depth,
                    zone = zone.Value
                });
            }
        }

        static void CreateShop(Transform parent, ShopSpec s, int index, Material shopMat, Material counterMat,
            Material signMat, Material shutterMat)
        {
            GameObject root = new GameObject($"Dukkan_{ZoneName(s.zone)}_{index:000}");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(s.pos, s.rot);

            float frontWidth = Mathf.Max(1f, s.width - 0.3f);
            Cube(root.transform, "Vitrin", new Vector3(0f, ShopfrontHeight * 0.5f, 0.08f),
                new Vector3(frontWidth, ShopfrontHeight, 0.16f), shopMat);
            // tabela: 0,75 m yüksek, vitrinin ~yarısı genişlikte (2,4..4,4 m); alt kenarı vitrinin 10 cm üstünde
            Cube(root.transform, "Tabela", new Vector3(0f, ShopfrontHeight + 0.1f + SignHeight / 2f, 0.22f),
                new Vector3(SignWidth(frontWidth * 0.7f), SignHeight, 0.1f), signMat);

            if (s.counterDepth > 0f)
            {
                float cw = Mathf.Min(CounterMaxWidth, frontWidth - 0.6f);
                if (cw > 0.8f)
                    Cube(root.transform, "Tezgah", new Vector3(0f, 0.5f, 0.16f + s.counterDepth * 0.5f),
                        new Vector3(cw, 1f, s.counterDepth), counterMat);
            }

            GameObject shutter = Cube(root.transform, "Kepenk", new Vector3(0f, ShopfrontHeight * 0.5f + 0.05f, 0.2f),
                new Vector3(frontWidth + 0.1f, ShopfrontHeight + 0.1f, 0.08f), shutterMat);
            shutter.SetActive(false);

            HideSpot spot = root.AddComponent<HideSpot>();
            SerializedObject so = new SerializedObject(spot);
            so.FindProperty("zone").enumValueIndex = (int)s.zone;
            // Bölge dükkânın önündeki sokağa göre burada belirlendi; oyun başında yeniden hesaplanmasın.
            so.FindProperty("autoDetectZone").boolValue = false;
            so.FindProperty("shutterVisual").objectReferenceValue = shutter;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.isStatic = true;
            Undo.RegisterCreatedObjectUndo(root, "Dükkân");
        }

        static GameObject Cube(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        static List<Vector2> Footprint(BlockData b)
        {
            if (b.kind == "rect")
            {
                if (b.center == null || b.size == null) return null;
                float r = b.yaw * Mathf.Deg2Rad;
                Vector2 ax = new Vector2(Mathf.Cos(r), -Mathf.Sin(r)) * (b.size[0] * 0.5f);
                Vector2 az = new Vector2(Mathf.Sin(r), Mathf.Cos(r)) * (b.size[1] * 0.5f);
                Vector2 c = new Vector2(b.center[0], b.center[1]);
                return new List<Vector2> { c - ax - az, c + ax - az, c + ax + az, c - ax + az };
            }

            if (b.points == null) return null;
            var pts = new List<Vector2>();
            for (int i = 0; i + 1 < b.points.Length; i += 2)
            {
                Vector2 p = new Vector2(b.points[i], b.points[i + 1]);
                if (pts.Count == 0 || (pts[pts.Count - 1] - p).sqrMagnitude > 0.0001f) pts.Add(p);
            }
            return pts;
        }

        static float SignedArea(List<Vector2> pts)
        {
            float area = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[(i + 1) % pts.Count];
                area += a.x * b.y - b.x * a.y;
            }
            return area * 0.5f;
        }

        /// <summary>Noktanın üstünde blok/duvar yoksa açık zemindir (zemin quad'ı sayılmaz).</summary>
        static bool IsOpenGround(float x, float z)
        {
            return !Physics.Raycast(new Vector3(x, 30f, z), Vector3.down, 29.6f);
        }

        /// <summary>Çarşı duvarlarının içinde mi: her yöne atılan ışın bir şeye çarpmalı.</summary>
        static bool IsEnclosed(Vector3 p)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (!Physics.Raycast(p, dir, 300f)) return false;
            }
            return true;
        }

        static List<Vector3> FarthestPointSample(List<Vector3> pool, int count)
        {
            var result = new List<Vector3>();
            if (pool.Count == 0 || count <= 0) return result;
            if (pool.Count <= count) return new List<Vector3>(pool);

            Vector3 centroid = Vector3.zero;
            foreach (Vector3 p in pool) centroid += p;
            centroid /= pool.Count;
            Vector3 first = pool.OrderBy(p => (p - centroid).sqrMagnitude).First();
            result.Add(first);

            var minDist = pool.Select(p => (p - first).sqrMagnitude).ToList();
            while (result.Count < count)
            {
                int best = 0;
                for (int i = 1; i < pool.Count; i++)
                    if (minDist[i] > minDist[best]) best = i;
                Vector3 pick = pool[best];
                result.Add(pick);
                for (int i = 0; i < pool.Count; i++)
                    minDist[i] = Mathf.Min(minDist[i], (pool[i] - pick).sqrMagnitude);
            }
            return result;
        }

        static int CreateHideStartSpawns(Transform parent)
        {
            // A takımı bedestenin batı yarısında, B takımı doğu yarısında; birbirini görmemeleri
            // ağ katmanında uygulanacak.
            Vector3[] offsets =
            {
                new Vector3(-6f, 0f, -4f), new Vector3(-6f, 0f, 0f), new Vector3(-6f, 0f, 4f),
                new Vector3(6f, 0f, -4f), new Vector3(6f, 0f, 0f), new Vector3(6f, 0f, 4f)
            };
            int created = 0;
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 p = BedestenCenter + offsets[i];
                if (!IsOpenGround(p.x, p.z))
                {
                    Debug.LogWarning($"[Dükkân] Bedesten başlangıç noktası {p} açık zeminde değil, atlandı.");
                    continue;
                }
                TeamId team = i < 3 ? TeamId.A : TeamId.B;
                GameObject go = new GameObject($"Spawn_Bedesten_{team}{(i % 3) + 1}");
                go.transform.SetParent(parent, false);
                go.transform.position = p;
                go.transform.rotation = Quaternion.LookRotation((BedestenCenter - p).normalized, Vector3.up);
                SpawnPoint sp = go.AddComponent<SpawnPoint>();
                sp.kind = SpawnKind.HideStart;
                sp.zone = ZoneId.Inner;
                sp.team = team;
                Undo.RegisterCreatedObjectUndo(go, "Spawn");
                created++;
            }
            return created;
        }

        static void CreateSearchSpawn(Transform parent, Vector3 pos, ZoneId zone, int index)
        {
            GameObject go = new GameObject($"Spawn_{ZoneName(zone)}_{index:00}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            SpawnPoint sp = go.AddComponent<SpawnPoint>();
            sp.kind = SpawnKind.Search;
            sp.zone = zone;
            Undo.RegisterCreatedObjectUndo(go, "Spawn");
        }

        static string ZoneName(ZoneId zone)
        {
            switch (zone)
            {
                case ZoneId.Inner: return "Ic";
                case ZoneId.Middle: return "Orta";
                default: return "Dis";
            }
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

        static Material GetMaterial(string name, Color color)
        {
            string path = $"Assets/_Project/Materials/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
