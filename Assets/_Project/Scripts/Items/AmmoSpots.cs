using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Mermi sehpasının durabileceği yerler. Editörde gerçek modellere göre hesaplanır (menü GrandBazaar/World/Mermi Yerlerini Hesapla):
    /// hiçbir şeye değmez, sırtı duvarda, sokaktan görünür. Oyun yalnız bu listeden seçer.
    /// </summary>
    public class AmmoSpots : ScriptableObject
    {
        public Vector3[] points = new Vector3[0];

        static AmmoSpots loaded;
        public static Vector3[] Points
        {
            get
            {
                if (loaded == null) loaded = Resources.Load<AmmoSpots>("Veri/MermiYerleri");
                return loaded != null ? loaded.points : System.Array.Empty<Vector3>();
            }
        }
    }
}
