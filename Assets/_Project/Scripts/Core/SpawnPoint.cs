using System.Collections.Generic;
using UnityEngine;

namespace GrandBazaar
{
    public enum SpawnKind
    {
        /// <summary>Saklama fazı başlangıcı: Cevahir Bedesteni, takıma göre.</summary>
        HideStart,
        /// <summary>Arama fazı: oyuncu bölgesini seçer, o bölgedeki noktalardan birinde doğar.</summary>
        Search
    }

    /// <summary>Doğma noktası. Arama fazında bölgeye, saklama fazında takıma göre seçilir.</summary>
    public class SpawnPoint : MonoBehaviour
    {
        public static readonly List<SpawnPoint> All = new List<SpawnPoint>();

        public SpawnKind kind = SpawnKind.Search;
        public ZoneId zone = ZoneId.Outer;
        [Tooltip("Sadece HideStart için anlamlı.")]
        public TeamId team = TeamId.A;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void OnDrawGizmos()
        {
            Color c;
            if (kind == SpawnKind.HideStart)
                c = team == TeamId.A ? new Color(0.85f, 0.35f, 0.19f) : new Color(0.09f, 0.37f, 0.65f);
            else
                c = Color.green;
            Gizmos.color = c;
            Vector3 p = transform.position;
            Gizmos.DrawWireSphere(p + Vector3.up, 0.6f);
            Gizmos.DrawLine(p + Vector3.up, p + Vector3.up + transform.forward * 1.5f);
        }
    }
}
