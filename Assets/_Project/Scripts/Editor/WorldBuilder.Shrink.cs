using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Haritayı küçültür (Tools/map_cut.py -> Data/MapCut.json). Kalan çarşının görünümüne dokunmaz, sadece çıkarır:
    /// 1) kesim çizgisinin dışındaki dükkân, blok, lamba, pencere ve mesh üçgenleri silinir,
    /// 2) kesilen sokak ağızları tonoza kadar taş duvarla kapanır (süslemesi diğer dükkânsız duvarlarla aynı),
    /// 3) kalan dükkânların hepsi açılır; tezgâh sadece haritada işaretli yerlerde kalır (saklama/arama noktaları),
    /// 4) bölgeler, kapılar, NavMesh, doğma noktaları, dilenciler yeniden kurulur.
    /// Geri almak için projenin kesim öncesi yedeği gerekir.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string CutJsonPath = "Assets/_Project/Data/MapCut.json";
        const string CutMeshPath = "Assets/_Project/Art/Generated/Kesim_Meshes.asset";
        const string CutWallName = "Kesim_Duvar";

        [Serializable] class CutWall { public float[] a, b; }
        [Serializable]
        class CutData
        {
            public CutWall[] walls; public float[] counters; public string[] keepBlocks;
            public int cols, rows; public float originX, originZ, cell; public string mask;
            [NonSerialized] public byte[] m;
            int At(float x, float z)
            {
                int c = Mathf.FloorToInt((x - originX) / cell), r = Mathf.FloorToInt((z - originZ) / cell);
                return c < 0 || r < 0 || c >= cols || r >= rows ? 0 : m[r * cols + c];
            }
            public bool Play(Vector3 p) => (At(p.x, p.z) & 1) != 0;
            public bool Visible(Vector3 p) => (At(p.x, p.z) & 2) != 0;
        }

        static CutData LoadCut()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(CutJsonPath);
            if (json == null) throw new Exception(CutJsonPath + " yok. Önce Tools/map_cut.py çalıştır.");
            var d = JsonUtility.FromJson<CutData>(json.text);
            d.m = Convert.FromBase64String(d.mask);
            return d;
        }

        [MenuItem("GrandBazaar/World/Haritayı Küçült/1 Kes ve Duvarları Ör")]
        public static void ShrinkCut()
        {
            var d = LoadCut();
            var world = GameObject.Find(RootName).transform;
            var blocks = GameObject.Find("Bazaar_Blocks").transform;
            var sb = new System.Text.StringBuilder("[Kesim] ");

            // --- dükkânlar
            int gone = 0, left = 0;
            var spots = GameObject.Find("HideSpots").transform;
            for (int i = spots.childCount - 1; i >= 0; i--)
            {
                var s = spots.GetChild(i);
                if (s.gameObject.activeSelf && d.Play(s.position + s.forward * 1.0f)) { left++; continue; }
                Object.DestroyImmediate(s.gameObject); gone++;
            }
            sb.Append($"dükkân {left} kaldı, {gone} silindi; ");

            // --- bloklar ve dış duvarlar
            var keep = new HashSet<string>(d.keepBlocks);
            gone = 0;
            for (int i = blocks.childCount - 1; i >= 0; i--)
            {
                var b = blocks.GetChild(i);
                if (b.name == CutWallName) { Object.DestroyImmediate(b.gameObject); continue; }
                if (b.name.Contains("Duvar"))
                {
                    for (int k = b.childCount - 1; k >= 0; k--)
                    {
                        var w = b.GetChild(k);
                        bool near = false;
                        float L = w.lossyScale.x;
                        for (float t = -L / 2; t <= L / 2 && !near; t += 0.5f) near = d.Visible(w.position + w.right * t);
                        if (!near) { Object.DestroyImmediate(w.gameObject); gone++; }
                    }
                    if (b.childCount == 0) Object.DestroyImmediate(b.gameObject);
                }
                else if (!keep.Contains(b.name)) { Object.DestroyImmediate(b.gameObject); gone++; }
            }
            sb.Append($"blok/duvar {gone} silindi; ");

            // --- tek tek nesneler (lamba, pencere, aplik, eşya)
            gone = 0;
            foreach (var n in new[] { "TavanPencereleri", "Lambalar" })
            {
                var p = world.Find(n);
                for (int i = p.childCount - 1; i >= 0; i--)
                    if (!d.Visible(p.GetChild(i).position)) { Object.DestroyImmediate(p.GetChild(i).gameObject); gone++; }
            }
            sb.Append($"lamba/pencere {gone} silindi; ");

            // --- Sandal Bedesteni ve birleşik mesh'ler
            var halls = world.Find("Bedestenler");
            for (int i = halls.childCount - 1; i >= 0; i--)
            {
                bool any = false;
                foreach (var r in halls.GetChild(i).GetComponentsInChildren<Renderer>()) if (d.Visible(r.bounds.center)) { any = true; break; }
                if (halls.GetChild(i).name == "Bedesten_1" || !any) Object.DestroyImmediate(halls.GetChild(i).gameObject);
            }
            var meshes = new List<Mesh>();
            int triGone = 0, objGone = 0;
            foreach (var n in new[] { "Tonozlar", "Kemerler", "Bordurler", "Kornisler", "Catilar", "Susler", "CatiKapaklari" })
            {
                var p = world.Find(n);
                if (p == null) continue;
                foreach (var mf in p.GetComponentsInChildren<MeshFilter>(true))
                    if (!TrimMesh(mf, d, meshes, ref triGone)) { Object.DestroyImmediate(mf.gameObject); objGone++; }
            }
            sb.Append($"{objGone} mesh ve {triGone} üçgen atıldı; ");

            // --- kesim duvarları
            Physics.SyncTransforms();
            var parent = new GameObject(CutWallName).transform;
            parent.SetParent(blocks, false);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_DuvarSiva.mat");
            int wi = 0;
            foreach (var w in d.walls)
            {
                Vector3 a = new Vector3(w.a[0], 0, w.a[1]), b = new Vector3(w.b[0], 0, w.b[1]);
                BuildCutWall(parent, $"{CutWallName}_{wi++:00}", a, b, mat, meshes);
            }
            sb.Append($"{wi} kesim duvarı örüldü.");
            SaveMeshes(meshes, CutMeshPath);
            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            Debug.Log(sb.ToString());
        }

        /// <summary>Ağırlık merkezi görünür alanın dışında kalan üçgenleri atar; hiç üçgen kalmazsa false.</summary>
        static bool TrimMesh(MeshFilter mf, CutData d, List<Mesh> meshes, ref int dropped)
        {
            var src = mf.sharedMesh;
            if (src == null) return true;
            var tr = mf.transform;
            var v = src.vertices; var nr = src.normals; var tg = src.tangents; var uv = src.uv; var col = src.colors32;
            var map = new int[v.Length];
            for (int i = 0; i < map.Length; i++) map[i] = -1;
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nt = new List<Vector4>(); var nu = new List<Vector2>(); var nc = new List<Color32>();
            var subs = new List<List<int>>();
            int all = 0, kept = 0;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s);
                var o = new List<int>();
                for (int i = 0; i < t.Length; i += 3)
                {
                    all++;
                    if (!d.Visible(tr.TransformPoint((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f))) continue;
                    kept++;
                    for (int k = 0; k < 3; k++)
                    {
                        int j = t[i + k];
                        if (map[j] < 0)
                        {
                            map[j] = nv.Count;
                            nv.Add(v[j]);
                            if (nr.Length == v.Length) nn.Add(nr[j]);
                            if (tg.Length == v.Length) nt.Add(tg[j]);
                            if (uv.Length == v.Length) nu.Add(uv[j]);
                            if (col.Length == v.Length) nc.Add(col[j]);
                        }
                        o.Add(map[j]);
                    }
                }
                subs.Add(o);
            }
            if (kept == 0) { dropped += all; return false; }
            if (kept == all) return true;
            dropped += all - kept;
            var m = new Mesh { name = src.name, indexFormat = nv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(nv);
            if (nn.Count > 0) m.SetNormals(nn);
            if (nt.Count > 0) m.SetTangents(nt);
            if (nu.Count > 0) m.SetUVs(0, nu);
            if (nc.Count > 0) m.SetColors(nc);
            m.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
            m.RecalculateBounds();
            meshes.Add(m);
            mf.sharedMesh = m;
            var mc = mf.GetComponent<MeshCollider>();
            if (mc != null) mc.sharedMesh = m;
            return true;
        }

        /// <summary>Sokak ağzını kapatan duvar: 5 m'ye kadar düz gövde (blok cephesiyle aynı sıva), üstü tonoza uyan alınlık.</summary>
        static void BuildCutWall(Transform parent, string name, Vector3 a, Vector3 b, Material mat, List<Mesh> meshes)
        {
            const float T = 0.8f, H = 5f, Over = 0.5f;
            Vector3 dir = (b - a).normalized;
            a -= dir * Over; b += dir * Over;
            float L = Vector3.Distance(a, b);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation((a + b) / 2f, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up));

            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, float u0, float u1)
            {
                int k = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                uv.Add(new Vector2(u0, p0.y / 5f)); uv.Add(new Vector2(u1, p1.y / 5f)); uv.Add(new Vector2(u1, p2.y / 5f)); uv.Add(new Vector2(u0, p3.y / 5f));
                if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) >= 0) t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                else t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
            }
            foreach (float f in new[] { -1f, 1f })
                Face(new Vector3(-L / 2, 0, f * T / 2), new Vector3(L / 2, 0, f * T / 2), new Vector3(L / 2, H, f * T / 2), new Vector3(-L / 2, H, f * T / 2), Vector3.forward * f, 0, L / 4f);
            var body = MakeMesh(name, v, uv, t);
            meshes.Add(body);
            go.AddComponent<MeshFilter>().sharedMesh = body;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, H / 2, 0); bc.size = new Vector3(L, H, T);
            go.isStatic = true;

            // alınlık: 5 m'den tonoza (çarpıştırıcıya ışın; iki yüzün de en yükseği)
            v = new List<Vector3>(); uv = new List<Vector2>(); t = new List<int>();
            int seg = Mathf.CeilToInt(L / 0.25f);
            foreach (float f in new[] { -1f, 1f })
            {
                var top = new float[seg + 1];
                for (int i = 0; i <= seg; i++)
                {
                    float x = -L / 2 + L * i / seg;
                    Vector3 w = go.transform.TransformPoint(new Vector3(x, 3f, f * T / 2));
                    top[i] = H;
                    foreach (var h in Physics.RaycastAll(w, Vector3.up, 14f))
                        if (h.collider is MeshCollider && h.collider.name.StartsWith("Tonoz")) top[i] = Mathf.Max(top[i], h.point.y + 0.15f);
                }
                for (int i = 0; i < seg; i++)
                {
                    float x0 = -L / 2 + L * i / seg, x1 = -L / 2 + L * (i + 1) / seg;
                    if (top[i] <= H && top[i + 1] <= H) continue;
                    Face(new Vector3(x0, H, f * T / 2), new Vector3(x1, H, f * T / 2), new Vector3(x1, top[i + 1], f * T / 2), new Vector3(x0, top[i], f * T / 2),
                         Vector3.forward * f, (x0 + L / 2) / 4f, (x1 + L / 2) / 4f);
                }
            }
            if (t.Count == 0) { Debug.LogWarning($"[Kesim] {name}: tonoz bulunamadı."); return; }
            var ty = MakeMesh(name + "_Alinlik", v, uv, t);
            meshes.Add(ty);
            var g2 = new GameObject("Alinlik");
            g2.transform.SetParent(go.transform, false);
            g2.AddComponent<MeshFilter>().sharedMesh = ty;
            g2.AddComponent<MeshRenderer>().sharedMaterial = mat;
            g2.AddComponent<MeshCollider>().sharedMesh = ty;
            g2.isStatic = true;
        }

        // ------------------------------------------------------------------ dükkânlar, kapılar, NavMesh

        [MenuItem("GrandBazaar/World/Haritayı Küçült/2 Dükkân, Kapı, NavMesh")]
        public static void ShrinkSetup()
        {
            var d = LoadCut();
            var zones = Object.FindAnyObjectByType<ZoneManager>();
            var counterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_Tezgah.mat");
            var spots = new List<HideSpot>(Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude));
            spots.Sort((x, y) => string.CompareOrdinal(x.name, y.name));

            // kapılar önce: yeni kapı yerindeki dükkânlar kısalır / kalkar
            Debug.Log(ZoneBarrierPlacer.Place());
            spots.RemoveAll(s => !s.gameObject.activeSelf);

            // işaretli tezgâhlar: en yakın dükkân cephesi (cephe genişliği hesaba katılır)
            var chosen = new HashSet<HideSpot>();
            int made = 0;
            for (int i = 0; i + 1 < d.counters.Length; i += 2)
            {
                var p = new Vector3(d.counters[i], 0, d.counters[i + 1]);
                HideSpot best = null; float bd = 1e9f;
                foreach (var s in spots)
                {
                    if (chosen.Contains(s)) continue;
                    var vit = s.transform.Find("Vitrin");
                    if (vit == null || !vit.gameObject.activeSelf) continue;
                    Vector3 l = s.transform.InverseTransformPoint(p);
                    float dx = Mathf.Max(0, Mathf.Abs(l.x - vit.localPosition.x) - vit.localScale.x / 2f);
                    float dist = Mathf.Sqrt(dx * dx + l.z * l.z) + (s.transform.Find("Tezgah") == null ? 1.2f : 0f);
                    if (dist < bd) { bd = dist; best = s; }
                }
                if (best == null || bd > 6f) { Debug.LogWarning($"[Kesim] tezgâh işareti ({p.x:0},{p.z:0}) için dükkân yok ({bd:0.0} m)."); continue; }
                chosen.Add(best);
                if (best.transform.Find("Tezgah") == null)
                {
                    // dar sokak: ince tezgâh
                    var vit = best.transform.Find("Vitrin");
                    var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    c.name = "Tezgah";
                    c.transform.SetParent(best.transform, false);
                    c.transform.localPosition = new Vector3(vit.localPosition.x, 0.5f, 0.16f + 0.3f);
                    c.transform.localScale = new Vector3(Mathf.Clamp(vit.localScale.x - 0.8f, 1f, 3.2f), 1f, 0.6f);
                    c.GetComponent<Renderer>().sharedMaterial = counterMat;
                    c.isStatic = true;
                    made++;
                }
            }
            foreach (var s in spots)
            {
                bool counter = chosen.Contains(s);
                var t = s.transform;
                var so = new SerializedObject(s);
                so.FindProperty("permanentlyClosed").boolValue = false;
                so.FindProperty("counter").boolValue = counter;
                so.FindProperty("autoDetectZone").boolValue = false;
                so.ApplyModifiedProperties();
                var tez = t.Find("Tezgah"); if (tez != null) tez.gameObject.SetActive(counter);
                var kep = t.Find("Kepenk"); if (kep != null) kep.gameObject.SetActive(false);
            }
            Debug.Log($"[Kesim] {chosen.Count} tezgâh (yeni ince tezgâh {made}).");

            PlaytestTools.WriteShopNames();
            Debug.Log(NavSetup.Bake());
            RefreshShopDecor();
            DecorateBareWallsMenu();
            Debug.Log(NavSetup.Bake());   // duvar dibi eşyaları da dikkate alınsın
            ShrinkZones();
            EditorSceneManager.MarkSceneDirty(zones.gameObject.scene);
        }

        [MenuItem("GrandBazaar/World/Haritayı Küçült/3 Bölge, Doğma Noktası, Dilenci")]
        public static void ShrinkZones()
        {
            var d = LoadCut();
            var zones = Object.FindAnyObjectByType<ZoneManager>();
            zones.ReloadMap();
            var cnt = new int[3]; var ccnt = new int[3];
            foreach (var s in Object.FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude))
            {
                var so = new SerializedObject(s);
                ZoneId z = zones.GetZoneAt(s.transform.position + s.transform.forward * 1.0f) ?? ZoneId.Outer;
                so.FindProperty("zone").enumValueIndex = (int)z;
                so.ApplyModifiedProperties();
                cnt[(int)z]++; if (s.HasCounter) ccnt[(int)z]++;
            }
            Debug.Log($"[Kesim] açık dükkân İç {cnt[0]}, Orta {cnt[1]}, Dış {cnt[2]}; tezgâh İç {ccnt[0]}, Orta {ccnt[1]}, Dış {ccnt[2]}.");
            PlaceSearchSpawns(d, zones);
            PlaytestTools.PlaceBeggars();
            EditorSceneManager.MarkSceneDirty(zones.gameObject.scene);
        }

        static void PlaceSearchSpawns(CutData d, ZoneManager zones)
        {
            const int PerZone = 10;
            var parent = GameObject.Find("SpawnPoints").transform;
            for (int i = parent.childCount - 1; i >= 0; i--)
                if (parent.GetChild(i).GetComponent<SpawnPoint>().kind == SpawnKind.Search) Object.DestroyImmediate(parent.GetChild(i).gameObject);
            Physics.SyncTransforms();
            var pools = new[] { new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
            for (float x = -98f; x < 98f; x += 1.5f)
            for (float z = -90f; z < 90f; z += 1.5f)
            {
                var p = new Vector3(x, 0, z);
                if (!d.Play(p) || !NavMesh.SamplePosition(p, out var h, 0.4f, NavMesh.AllAreas)) continue;
                if (Physics.CheckCapsule(p + Vector3.up * 1.2f, p + Vector3.up * 1.8f, 1.0f)) continue;
                var zn = zones.GetZoneAt(p);
                if (zn.HasValue) pools[(int)zn.Value].Add(new Vector3(x, 0, z));
            }
            string[] names = { "Ic", "Orta", "Dis" };
            for (int zi = 0; zi < 3; zi++)
            {
                var pool = pools[zi]; var got = new List<Vector3>();
                for (int k = 0; k < PerZone && pool.Count > 0; k++)
                {
                    int bi = 0; float bd = -1;
                    for (int i = 0; i < pool.Count; i++)
                    {
                        float m = got.Count == 0 ? pool[i].x + 1000f : float.MaxValue;
                        foreach (var g in got) m = Mathf.Min(m, (g - pool[i]).sqrMagnitude);
                        if (m > bd) { bd = m; bi = i; }
                    }
                    var p = pool[bi]; got.Add(p); pool.RemoveAt(bi);
                    var go = new GameObject($"Spawn_{names[zi]}_{k + 1:00}");
                    go.transform.SetParent(parent, false);
                    // en açık yöne baksın
                    Vector3 dir = Vector3.forward; float far = -1;
                    for (int a = 0; a < 16; a++)
                    {
                        var dd = Quaternion.Euler(0, a * 22.5f, 0) * Vector3.forward;
                        float l = Physics.Raycast(p + Vector3.up * 1.5f, dd, out var hh, 60f) ? hh.distance : 60f;
                        if (l > far) { far = l; dir = dd; }
                    }
                    go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(dir));
                    var sp = go.AddComponent<SpawnPoint>();
                    sp.kind = SpawnKind.Search; sp.zone = (ZoneId)zi;
                }
                Debug.Log($"[Kesim] {names[zi]}: {got.Count} doğma noktası ({pool.Count} aday).");
            }
        }
    }
}
