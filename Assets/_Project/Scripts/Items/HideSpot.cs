using System.Collections.Generic;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Dükkân. Önünde tezgâhı olanlara (HasCounter) para saklanır ve sadece orada aranır; her takım için bir yer vardır.
    /// Tezgâhsız dükkânlar da açıktır (NPC'ler bakar) ama saklama/arama noktası değildir.
    /// Bölgesi kapanınca kepenk iner ve içindeki paralar kaybolur.
    /// </summary>
    public class HideSpot : MonoBehaviour
    {
        public static readonly List<HideSpot> All = new List<HideSpot>();

        [SerializeField] ZoneId zone = ZoneId.Outer;
        [Tooltip("Açıksa bölge, oyun başında ZoneManager'dan konuma göre bulunur.")]
        [SerializeField] bool autoDetectZone = true;
        [Tooltip("Kapanınca görünecek kepenk nesnesi (isteğe bağlı).")]
        [SerializeField] GameObject shutterVisual;
        [Tooltip("Kalıcı kapalı dükkân: kepenk hep inik, tezgâh yok; saklama noktası sayılmaz (HideSpot.All'a girmez).")]
        [SerializeField] bool permanentlyClosed;
        public bool PermanentlyClosed => permanentlyClosed;
        [Tooltip("Önünde tezgâh var: para sadece tezgâhlı dükkânlara saklanır ve orada aranır.")]
        [SerializeField] bool counter;
        public bool HasCounter => counter && !permanentlyClosed;
        [Tooltip("Tabeladaki esnaf adı (ör. Lokumcu). Editör aracı doldurur; ipucu ve mesajlarda kullanılır.")]
        [SerializeField] string shopName;
        public string ShopName => string.IsNullOrEmpty(shopName) ? "Dükkân" : shopName;

        readonly bool[] hasItem = new bool[2];   // sadece host'ta anlamlı

        public ZoneId Zone => zone;
        public bool IsClosed { get; private set; }

        // Ağ üzerinden dükkânı tanımlamak için sabit kimlik: herkeste aynı sahne olduğu için
        // isme göre sıralanmış listedeki sıra her makinede aynıdır.
        static List<HideSpot> sortedById;
        static int sortedCount = -1;

        public int Id
        {
            get
            {
                EnsureSorted();
                return sortedById.IndexOf(this);
            }
        }

        public static HideSpot ById(int id)
        {
            EnsureSorted();
            return id >= 0 && id < sortedById.Count ? sortedById[id] : null;
        }

        static void EnsureSorted()
        {
            if (sortedById != null && sortedCount == All.Count) return;
            All.RemoveAll(s => s == null);
            sortedById = new List<HideSpot>(All);
            sortedById.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            sortedCount = All.Count;
        }

        // liste değişince sıralama önbelleği atılır: sahne yeniden yüklenip sayı aynı kalınca eski (silinmiş) dükkânlar
        // listede kalıyor, kimlik -1 çıkıyor ve host isteği "Geçersiz istek" diye reddediyordu
        void OnEnable() { if (!permanentlyClosed) { All.Add(this); sortedById = null; } }
        void OnDisable() { All.Remove(this); sortedById = null; }

        void Start()
        {
            if (permanentlyClosed) { IsClosed = true; SetShutter(true, true); return; }
            if (autoDetectZone)
            {
                ZoneManager zones = FindAnyObjectByType<ZoneManager>();
                if (zones != null && zones.GetZoneAt(transform.position) is ZoneId detected)
                    zone = detected;
            }
            SetShutter(false, true);
        }

        public bool HasItemOf(TeamId owner) => hasItem[(int)owner];

        internal void PutItem(TeamId owner) => hasItem[(int)owner] = true;
        internal void TakeItemOf(TeamId owner) => hasItem[(int)owner] = false;

        void ClearItems() => hasItem[0] = hasItem[1] = false;

        void SetShutter(bool down, bool instant)
        {
            if (shutterVisual == null) return;
            var roll = shutterVisual.GetComponent<RollShutter>();
            if (roll != null) roll.Set(down, instant);
            else shutterVisual.SetActive(down);
        }

        /// <summary>Kepengi indirir; içindeki eşyalar iki takım için de kaybolur.</summary>
        public void CloseShop()
        {
            if (IsClosed) return;
            IsClosed = true;
            ClearItems();
            SetShutter(true, false);   // yukarıdan aşağı iner
        }

        public void ResetSpot()
        {
            IsClosed = false;
            ClearItems();
            SetShutter(false, true);
        }

        /// <summary>Sadece kepengi kaldırır, eşyalara dokunmaz.</summary>
        public void Reopen()
        {
            IsClosed = false;
            SetShutter(false, true);
        }
    }
}
