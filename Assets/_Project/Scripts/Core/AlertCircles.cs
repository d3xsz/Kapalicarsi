using System;
using System.Collections.Generic;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Yanlış vuruşta haritada yanan kırmızı daireler. İki takım da görür.
    /// Dairenin merkezi atış noktasından rastgele kaydırılır, tam konumu vermez.
    /// Harita arayüzü (M6) bu listeyi çizer.
    /// </summary>
    public static class AlertCircles
    {
        public struct Circle
        {
            public Vector3 center;
            public float radius;
            public float expiresAt;
            public ZoneId? zone;
        }

        // Öneri değerler
        public static float Radius = 15f;
        public static float Duration = 8f;
        // Merkez, atış noktasından en fazla bu oran × yarıçap kadar kayar.
        public static float MaxOffsetRatio = 0.6f;

        static readonly List<Circle> circles = new List<Circle>();

        public static event Action<Circle> Added;

        public static IReadOnlyList<Circle> Active
        {
            get
            {
                circles.RemoveAll(c => Time.time > c.expiresAt);
                return circles;
            }
        }

        public static Circle Add(Vector3 shotPosition, ZoneManager zones)
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle * Radius * MaxOffsetRatio;
            Vector3 center = shotPosition + new Vector3(offset.x, 0f, offset.y);
            var circle = new Circle
            {
                center = center,
                radius = Radius,
                expiresAt = Time.time + Duration,
                zone = zones != null ? zones.GetZoneAt(shotPosition) : null
            };
            circles.Add(circle);
            Added?.Invoke(circle);
            return circle;
        }

        /// <summary>İstemcide: host'un hesapladığı daireyi aynen ekler (merkez zaten kaydırılmış).</summary>
        public static void AddExact(Vector3 center, float radius, float duration, ZoneId? zone)
        {
            var circle = new Circle { center = center, radius = radius, expiresAt = Time.time + duration, zone = zone };
            circles.Add(circle);
        }

        public static void Clear() => circles.Clear();
    }
}
