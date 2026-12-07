using System.Collections.Generic;

namespace GrandBazaar
{
    /// <summary>
    /// Saklama kurallarını tutar (host): her takım her bölgede en fazla ScoreBoard.StashesPerZone tezgâha para saklar.
    /// Aynı tezgâhı iki takım da kullanabilir; bir takım aynı tezgâha iki kez saklayamaz.
    /// </summary>
    public sealed class ItemRegistry
    {
        readonly Dictionary<(TeamId team, ZoneId zone), List<HideSpot>> placed = new Dictionary<(TeamId, ZoneId), List<HideSpot>>();
        static readonly List<HideSpot> none = new List<HideSpot>();

        /// <summary>Takımın bu bölgede (hâlâ duran) paralarının tezgâhları.</summary>
        public IReadOnlyList<HideSpot> Placed(TeamId team, ZoneId zone) =>
            placed.TryGetValue((team, zone), out var list) ? list : none;

        public int PlacedCount(TeamId team, ZoneId zone) => Placed(team, zone).Count;

        public int PlacedCount(TeamId team) =>
            PlacedCount(team, ZoneId.Inner) + PlacedCount(team, ZoneId.Middle) + PlacedCount(team, ZoneId.Outer);

        public bool IsFull(TeamId team, ZoneId zone) => PlacedCount(team, zone) >= ScoreBoard.StashesPerZone;

        public bool CanPlace(TeamId team, HideSpot spot) =>
            spot != null && spot.HasCounter && !spot.IsClosed && !spot.HasItemOf(team) && !IsFull(team, spot.Zone);

        public bool TryPlace(TeamId team, HideSpot spot)
        {
            if (!CanPlace(team, spot)) return false;
            spot.PutItem(team);
            if (!placed.TryGetValue((team, spot.Zone), out var list)) placed[(team, spot.Zone)] = list = new List<HideSpot>();
            list.Add(spot);
            return true;
        }

        /// <summary>Takım kendi sakladığını geri alır (saklama fazında fikir değiştirme).</summary>
        public bool TryTakeBack(TeamId team, HideSpot spot) => Remove(team, spot);

        /// <summary>Arayan takım, rakibin bu tezgâhtaki parasını bulmaya çalışır.</summary>
        public bool TrySearch(TeamId searcher, HideSpot spot) =>
            spot != null && !spot.IsClosed && Remove(searcher.Other(), spot);

        bool Remove(TeamId owner, HideSpot spot)
        {
            if (spot == null || !spot.HasItemOf(owner)) return false;
            spot.TakeItemOf(owner);
            if (placed.TryGetValue((owner, spot.Zone), out var list)) list.Remove(spot);
            return true;
        }

        /// <summary>Bölge kapandığında o bölgedeki iki takımın parası da kaybolur.</summary>
        public void LoseItemsInZone(ZoneId zone)
        {
            placed.Remove((TeamId.A, zone));
            placed.Remove((TeamId.B, zone));
        }

        public void Clear() => placed.Clear();
    }
}
