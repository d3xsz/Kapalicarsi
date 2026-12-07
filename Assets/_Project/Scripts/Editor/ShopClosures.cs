using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GrandBazaar.EditorTools
{
    /// <summary>
    /// Dükkân sayısını ve açık/kapalı dağılımını ayarlar:
    /// toplam <see cref="TotalShops"/> dükkân kalır (fazlası en dar olanlardan silinir),
    /// <see cref="OpenShops"/> tanesi açık (vitrin, iç oda, tezgâh; saklama noktası),
    /// kalanların kepengi kalıcı olarak iniktir (tabela kalır, tezgâh kapatılır, saklama noktası sayılmaz).
    /// Açıklar bölgelere dükkân sayısıyla orantılı dağıtılır ve çarşıya yayılır (birbirinden en uzak seçim).
    /// Sonra dükkân süslemeleri, boşalan duvarlar ve NavMesh yeniden kurulur. Tekrar çalıştırmak güvenlidir.
    /// </summary>
    public static class ShopClosures
    {
        public const int TotalShops = 370;
        public const int OpenShops = 150;

        [MenuItem("GrandBazaar/World/Dükkânları Aç-Kapat (370, 150 açık)")]
        public static void Apply()
        {
            var parent = GameObject.Find("HideSpots");
            if (parent == null) { Debug.LogError("[Dükkân] HideSpots yok."); return; }

            var spots = new List<HideSpot>();
            foreach (Transform t in parent.transform)
            {
                var hs = t.GetComponent<HideSpot>();
                if (hs != null && t.gameObject.activeSelf) spots.Add(hs);
            }
            spots.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            // 1) fazlalık: en dar vitrinliler silinir
            int removed = 0;
            if (spots.Count > TotalShops)
            {
                var byWidth = new List<HideSpot>(spots);
                byWidth.Sort((a, b) => Width(a).CompareTo(Width(b)));
                for (int i = 0; i < spots.Count - TotalShops; i++)
                {
                    Undo.DestroyObjectImmediate(byWidth[i].gameObject);
                    removed++;
                }
                spots.RemoveAll(s => s == null);
            }

            // 2) hepsini aç (önceki kapalılar tezgâhını geri alır)
            foreach (var s in spots) SetClosed(s, false);

            // 3) bölge kotaları (en büyük kalan yöntemi)
            var zones = new[] { ZoneId.Inner, ZoneId.Middle, ZoneId.Outer };
            var count = new Dictionary<ZoneId, int>();
            foreach (var z in zones) count[z] = 0;
            foreach (var s in spots) count[s.Zone]++;
            var quota = new Dictionary<ZoneId, int>();
            int given = 0;
            var rem = new List<(ZoneId z, float r)>();
            foreach (var z in zones)
            {
                float exact = OpenShops * count[z] / (float)spots.Count;
                quota[z] = Mathf.FloorToInt(exact);
                given += quota[z];
                rem.Add((z, exact - quota[z]));
            }
            rem.Sort((a, b) => b.r.CompareTo(a.r));
            for (int i = 0; given < OpenShops && i < rem.Count; i++, given++) quota[rem[i].z]++;

            // 4) açıkları seç: tezgâhlı dükkânlar önce, birbirinden en uzak olanlar (çarşıya yayılsın)
            var open = new List<HideSpot>();
            var picked = new HashSet<HideSpot>();
            var taken = new Dictionary<ZoneId, int>();
            foreach (var z in zones) taken[z] = 0;
            for (int pass = 0; pass < 2 && open.Count < OpenShops; pass++)
            {
                bool needCounter = pass == 0;
                while (open.Count < OpenShops)
                {
                    HideSpot best = null; float bestD = -1f;
                    foreach (var s in spots)
                    {
                        if (picked.Contains(s) || taken[s.Zone] >= quota[s.Zone]) continue;
                        if (needCounter && !HasCounter(s)) continue;
                        float d = float.MaxValue;
                        foreach (var o in open) d = Mathf.Min(d, (o.transform.position - s.transform.position).sqrMagnitude);
                        if (open.Count == 0) d = -s.transform.position.sqrMagnitude;   // ilk: merkeze en yakın (deterministik)
                        if (d > bestD || best == null) { bestD = d; best = s; }
                    }
                    if (best == null) break;
                    open.Add(best); picked.Add(best); taken[best.Zone]++;
                }
            }

            // 5) kalanlar kapalı
            int closed = 0;
            foreach (var s in spots)
                if (!picked.Contains(s)) { SetClosed(s, true); closed++; }

            EditorSceneManager.MarkSceneDirty(parent.scene);
            Debug.Log($"[Dükkân] toplam {spots.Count} (silinen {removed}), açık {open.Count} " +
                      $"(İç {taken[ZoneId.Inner]}/{count[ZoneId.Inner]}, Orta {taken[ZoneId.Middle]}/{count[ZoneId.Middle]}, Dış {taken[ZoneId.Outer]}/{count[ZoneId.Outer]}), kapalı {closed}");

            // 6) süslemeler, boşalan duvarlar, NavMesh
            PlaytestTools.WriteShopNames();   // ipucu ve mesajlar için esnaf adları
            WorldBuilder.RefreshShopDecor();
            if (removed > 0) EditorApplication.ExecuteMenuItem("GrandBazaar/World/Dükkânsız Duvarları Süsle");
            Debug.Log(NavSetup.Bake());
        }

        static float Width(HideSpot s)
        {
            var v = s.transform.Find("Vitrin");
            return v != null ? v.localScale.x : 0f;
        }

        static bool HasCounter(HideSpot s)
        {
            var t = s.transform.Find("Tezgah");
            return t != null && (t.gameObject.activeSelf || s.PermanentlyClosed);
        }

        static void SetClosed(HideSpot s, bool closed)
        {
            var so = new SerializedObject(s);
            var prop = so.FindProperty("permanentlyClosed");
            bool was = prop.boolValue;
            prop.boolValue = closed;
            so.ApplyModifiedProperties();

            var tez = s.transform.Find("Tezgah");
            if (tez != null)
            {
                if (closed && tez.gameObject.activeSelf) { Undo.RecordObject(tez.gameObject, "Dükkân"); tez.gameObject.SetActive(false); }
                else if (!closed && was && !tez.gameObject.activeSelf) { Undo.RecordObject(tez.gameObject, "Dükkân"); tez.gameObject.SetActive(true); }
            }
            var kep = s.transform.Find("Kepenk");
            if (kep != null && kep.gameObject.activeSelf != closed)
            {
                Undo.RecordObject(kep.gameObject, "Dükkân");
                kep.gameObject.SetActive(closed);   // kapalıda tam boy inik (RollShutter oyunda da inik tutar)
            }
        }
    }
}
