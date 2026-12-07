using UnityEngine;

namespace GrandBazaar
{
    /// <summary>Bir takımın saklayacağı nesne türü (ör. A takımı: saat, B takımı: çanta).</summary>
    [CreateAssetMenu(menuName = "GrandBazaar/Item Data", fileName = "ItemData")]
    public class ItemData : ScriptableObject
    {
        public string displayName = "Saat";
        public TeamId ownerTeam = TeamId.A;
        public GameObject visualPrefab;
        public Sprite icon;
    }
}
