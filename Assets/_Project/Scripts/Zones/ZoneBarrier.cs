using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Bölge sınırındaki bir sokak ağzını kapatan kepenk. Bağlı olduğu bölge kapanınca iner:
    /// görünür olur, çarpışır ve NavMesh'i keser (NavMeshObstacle, carve). Yeni maçta kalkar.
    /// "Kepenk" altındaki nesneler başta kapalıdır; NavMesh onlarsız pişirilir.
    /// </summary>
    public class ZoneBarrier : MonoBehaviour
    {
        [Tooltip("Bu bölge kapanınca kepenk iner (iç sınır: Inner, orta sınır: Middle).")]
        [SerializeField] ZoneId zone = ZoneId.Inner;
        [SerializeField] GameObject shutter;

        ZoneManager zones;

        public ZoneId Zone => zone;

        void Start()
        {
            zones = FindAnyObjectByType<ZoneManager>();
            if (zones != null)
            {
                zones.ZoneClosed += OnZoneClosed;
                zones.ZonesReset += OnZonesReset;
            }
            SetDown(zones != null && !zones.IsOpen(zone), true);
        }

        void OnDestroy()
        {
            if (zones == null) return;
            zones.ZoneClosed -= OnZoneClosed;
            zones.ZonesReset -= OnZonesReset;
        }

        void OnZoneClosed(ZoneId closed)
        {
            if (closed == zone) SetDown(true, false);   // yukarıdan aşağı iner
        }

        void OnZonesReset() => SetDown(false, true);

        public void SetDown(bool down, bool instant = false)
        {
            if (shutter == null) return;
            if (shutter.GetComponentInChildren<RollShutter>(true) != null)
            {
                shutter.SetActive(true);
                RollShutter.SetAll(shutter.transform, down, instant);
            }
            else shutter.SetActive(down);
        }
    }
}
