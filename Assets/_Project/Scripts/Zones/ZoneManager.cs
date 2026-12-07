using System;
using System.Collections.Generic;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Üç bölgeyi tanımlar ve çarşı kapanma saatine göre İÇTEN DIŞA kapatır:
    /// önce iç bölge, sonra orta bölge. Dış bölge maç sonuna kadar açık kalır.
    /// Bölgeler blok cephelerine hizalı bölge haritasından okunur (Tools/zone_map_build.py üretir).
    /// Harita yoksa elipsler kullanılır. Dünya XZ düzlemi, 1 birim = 1 m.
    /// </summary>
    public class ZoneManager : MonoBehaviour
    {
        [Header("Bölge haritası (blok cephelerine hizalı)")]
        [Tooltip("Assets/_Project/Data/ZoneMap.bytes. Boşsa elipsler kullanılır.")]
        [SerializeField] TextAsset zoneMap;
        [Serializable]
        public struct ZoneCloseStep
        {
            public ZoneId zone;
            [Tooltip("Arama fazı başladıktan kaç saniye sonra kapanır.")]
            public float closeAt;
            [Tooltip("Kapanmadan kaç saniye önce uyarı verilir.")]
            public float warningLead;
        }

        [Header("Elipsler: blokları bölgelere atamak ve harita yoksa yedek")]
        [Header("İç bölge (elips)")]
        [SerializeField] Vector2 innerCenter = new Vector2(-11.6f, 2.1f);
        [SerializeField] Vector2 innerRadii = new Vector2(53.4f, 43.0f);

        [Header("Orta bölge (elips, iç hariç)")]
        [SerializeField] Vector2 middleCenter = new Vector2(-10.0f, 4.3f);
        [SerializeField] Vector2 middleRadii = new Vector2(71.0f, 57.2f);

        [Header("Dış bölge: harita içinde iç ve orta dışında kalan her yer")]
        [Tooltip("Plan görselinin tamamı (200 × 183 m). Oyun sınırı değil, sadece bölge hesabı için.")]
        [SerializeField] Vector2 mapMin = new Vector2(-100f, -91.5f);
        [SerializeField] Vector2 mapMax = new Vector2(100f, 91.5f);

        [Header("Kapanma takvimi (öneri değerler, playtest'te ayarlanır)")]
        [SerializeField]
        List<ZoneCloseStep> schedule = new List<ZoneCloseStep>
        {
            new ZoneCloseStep { zone = ZoneId.Inner, closeAt = 168.75f, warningLead = 30f },   // çarşı saati 11:30
            new ZoneCloseStep { zone = ZoneId.Middle, closeAt = 337.5f, warningLead = 30f }     // 14:00
        };

        [Header("Gizmo")]
        [SerializeField] float gizmoHeight = 0.2f;

        readonly bool[] closed = new bool[3];
        readonly bool[] warned = new bool[3];
        readonly HashSet<int> warnedSteps = new HashSet<int>();
        float elapsed;
        bool running;

        /// <summary>Bölge kapanmak üzere; ikinci değer kalan saniye.</summary>
        public event Action<ZoneId, float> ZoneWarning;
        public event Action<ZoneId> ZoneClosed;
        /// <summary>Tüm bölgeler yeniden açıldı (yeni maç).</summary>
        public event Action ZonesReset;

        public float Elapsed => elapsed;
        public bool IsRunning => running;

        public bool IsOpen(ZoneId zone) => !closed[(int)zone];

        /// <summary>Açık ve kapanma uyarısı verilmemiş: NPC'ler yeni hedefi sadece buradan seçer.</summary>
        public bool IsUsable(ZoneId zone) => !closed[(int)zone] && !warned[(int)zone];

        /// <summary>Tüm bölgeleri açar, takvimi durdurur (maç başı).</summary>
        public void ResetZones()
        {
            for (int i = 0; i < closed.Length; i++)
            {
                closed[i] = false;
                warned[i] = false;
            }
            warnedSteps.Clear();
            elapsed = 0f;
            running = false;
            ZonesReset?.Invoke();
        }

        /// <summary>Arama fazı başlarken çağrılır. Tüm bölgeleri açar ve takvimi başlatır.</summary>
        public void BeginSchedule()
        {
            ResetZones();
            running = true;
        }

        public void StopSchedule() => running = false;

        /// <summary>İstemcide: host'tan gelen kapanma uyarısını uygular.</summary>
        public void ApplyRemoteWarning(ZoneId zone, float secondsLeft)
        {
            if (closed[(int)zone] || warned[(int)zone]) return;
            warned[(int)zone] = true;
            ZoneWarning?.Invoke(zone, secondsLeft);
        }

        /// <summary>Test yardımcısı: takvimi verilen saniyeye sarar (uyarı/kapanma olayları sırayla tetiklenir).</summary>
        public void DebugSkipTo(float seconds)
        {
            if (!running) BeginSchedule();
            elapsed = Mathf.Max(elapsed, seconds);
        }

        [ContextMenu("Test/İç bölge uyarısına sar")]
        void DebugInnerWarning() => DebugSkipTo(InnerStep().closeAt - InnerStep().warningLead + 0.1f);

        [ContextMenu("Test/İç bölgeyi kapat")]
        void DebugInnerClose() => DebugSkipTo(InnerStep().closeAt + 0.1f);

        ZoneCloseStep InnerStep()
        {
            foreach (ZoneCloseStep s in schedule)
                if (s.zone == ZoneId.Inner) return s;
            return new ZoneCloseStep { zone = ZoneId.Inner, closeAt = 0f, warningLead = 0f };
        }

        void Update()
        {
            if (!running) return;
            elapsed += Time.deltaTime;

            for (int i = 0; i < schedule.Count; i++)
            {
                ZoneCloseStep step = schedule[i];
                if (closed[(int)step.zone]) continue;

                if (!warnedSteps.Contains(i) && elapsed >= step.closeAt - step.warningLead)
                {
                    warnedSteps.Add(i);
                    warned[(int)step.zone] = true;
                    ZoneWarning?.Invoke(step.zone, Mathf.Max(0f, step.closeAt - elapsed));
                }

                if (elapsed >= step.closeAt)
                    Close(step.zone);
            }
        }

        public void Close(ZoneId zone)
        {
            if (closed[(int)zone]) return;
            closed[(int)zone] = true;
            warned[(int)zone] = true;
            Debug.Log($"[ZoneManager] Bölge kapandı: {zone} ({elapsed:0}s)");
            ZoneClosed?.Invoke(zone);
        }

        // Bölge haritası (tembel yüklenir; editör araçları da kullanır)
        // NonSerialized: düzenleyici derlemeden sonra özel alanları da saklıyor, değişen harita dosyası okunmuyordu
        [NonSerialized] byte[] mapCells;
        int mapCols, mapRows;
        float mapOriginX, mapOriginZ, mapCell;
        [NonSerialized] TextAsset loadedMap;

        /// <summary>Düzenleyici: harita dosyası değişince önbelleği atar.</summary>
        public void ReloadMap() { mapCells = null; loadedMap = null; }

        bool EnsureMap()
        {
            if (zoneMap == null) return false;
            if (loadedMap == zoneMap && mapCells != null) return true;
            byte[] bytes = zoneMap.bytes;
            if (bytes == null || bytes.Length < 20) return false;
            mapCols = BitConverter.ToInt32(bytes, 0);
            mapRows = BitConverter.ToInt32(bytes, 4);
            mapOriginX = BitConverter.ToSingle(bytes, 8);
            mapOriginZ = BitConverter.ToSingle(bytes, 12);
            mapCell = BitConverter.ToSingle(bytes, 16);
            if (bytes.Length < 20 + mapCols * mapRows) return false;
            mapCells = new byte[mapCols * mapRows];
            Buffer.BlockCopy(bytes, 20, mapCells, 0, mapCells.Length);
            loadedMap = zoneMap;
            gizmoSegments = null;
            return true;
        }

        public bool HasZoneMap => EnsureMap();

        /// <summary>Harita arayüzü için bölge ızgarası (satır z'ye göre artar). Harita yoksa false.</summary>
        public bool TryGetZoneGrid(out byte[] cells, out int cols, out int rows, out Vector2 origin, out float cellSize)
        {
            if (!EnsureMap())
            {
                cells = null; cols = rows = 0; origin = Vector2.zero; cellSize = 0f;
                return false;
            }
            cells = mapCells;
            cols = mapCols;
            rows = mapRows;
            origin = new Vector2(mapOriginX, mapOriginZ);
            cellSize = mapCell;
            return true;
        }

        /// <summary>Konumun hangi bölgede olduğunu verir; çarşı dışındaysa null.</summary>
        public ZoneId? GetZoneAt(Vector3 worldPosition)
        {
            if (EnsureMap())
            {
                int col = Mathf.FloorToInt((worldPosition.x - mapOriginX) / mapCell);
                int row = Mathf.FloorToInt((worldPosition.z - mapOriginZ) / mapCell);
                if (col < 0 || row < 0 || col >= mapCols || row >= mapRows) return null;
                return (ZoneId)mapCells[row * mapCols + col];
            }

            Vector2 p = new Vector2(worldPosition.x, worldPosition.z);
            if (InEllipse(p, innerCenter, innerRadii)) return ZoneId.Inner;
            if (InEllipse(p, middleCenter, middleRadii)) return ZoneId.Middle;
            if (p.x >= mapMin.x && p.x <= mapMax.x && p.y >= mapMin.y && p.y <= mapMax.y) return ZoneId.Outer;
            return null;
        }

        public bool IsPositionPlayable(Vector3 worldPosition)
        {
            ZoneId? zone = GetZoneAt(worldPosition);
            return zone.HasValue && IsOpen(zone.Value);
        }

        static bool InEllipse(Vector2 p, Vector2 center, Vector2 radii)
        {
            float dx = (p.x - center.x) / radii.x;
            float dy = (p.y - center.y) / radii.y;
            return dx * dx + dy * dy <= 1f;
        }

        // Haritadaki bölge sınırları (hücre kenarları), bir kez hesaplanır.
        List<(Vector3 a, Vector3 b, ZoneId zone)> gizmoSegments;

        void BuildGizmoSegments()
        {
            gizmoSegments = new List<(Vector3, Vector3, ZoneId)>();
            for (int r = 0; r < mapRows; r++)
            {
                for (int c = 0; c < mapCols; c++)
                {
                    byte z = mapCells[r * mapCols + c];
                    if (c + 1 < mapCols)
                    {
                        byte zr = mapCells[r * mapCols + c + 1];
                        if (zr != z)
                        {
                            float x = mapOriginX + (c + 1) * mapCell;
                            gizmoSegments.Add((new Vector3(x, gizmoHeight, mapOriginZ + r * mapCell),
                                new Vector3(x, gizmoHeight, mapOriginZ + (r + 1) * mapCell), (ZoneId)Mathf.Min(z, zr)));
                        }
                    }
                    if (r + 1 < mapRows)
                    {
                        byte zu = mapCells[(r + 1) * mapCols + c];
                        if (zu != z)
                        {
                            float zz = mapOriginZ + (r + 1) * mapCell;
                            gizmoSegments.Add((new Vector3(mapOriginX + c * mapCell, gizmoHeight, zz),
                                new Vector3(mapOriginX + (c + 1) * mapCell, gizmoHeight, zz), (ZoneId)Mathf.Min(z, zu)));
                        }
                    }
                }
            }
        }

        void OnDrawGizmos()
        {
            if (EnsureMap())
            {
                if (gizmoSegments == null) BuildGizmoSegments();
                foreach (var s in gizmoSegments)
                {
                    Gizmos.color = ZoneColor(s.zone);
                    Gizmos.DrawLine(s.a, s.b);
                }
                return;
            }

            DrawEllipse(innerCenter, innerRadii, ZoneColor(ZoneId.Inner));
            DrawEllipse(middleCenter, middleRadii, ZoneColor(ZoneId.Middle));

            // Dış bölge = haritanın geri kalanı; çerçeve sadece plan sınırını gösterir.
            Gizmos.color = ZoneColor(ZoneId.Outer);
            Vector3 a = new Vector3(mapMin.x, gizmoHeight, mapMin.y);
            Vector3 b = new Vector3(mapMax.x, gizmoHeight, mapMin.y);
            Vector3 c = new Vector3(mapMax.x, gizmoHeight, mapMax.y);
            Vector3 d = new Vector3(mapMin.x, gizmoHeight, mapMax.y);
            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(b, c);
            Gizmos.DrawLine(c, d);
            Gizmos.DrawLine(d, a);
        }

        Color ZoneColor(ZoneId zone)
        {
            if (Application.isPlaying && closed[(int)zone]) return Color.gray;
            switch (zone)
            {
                case ZoneId.Inner: return new Color(0.09f, 0.37f, 0.65f);
                case ZoneId.Middle: return new Color(0.87f, 0.47f, 0.04f);
                default: return new Color(0.5f, 0f, 0.13f);
            }
        }

        void DrawEllipse(Vector2 center, Vector2 radii, Color color)
        {
            const int segments = 64;
            Gizmos.color = color;
            Vector3 prev = EllipsePoint(center, radii, 0f);
            for (int i = 1; i <= segments; i++)
            {
                Vector3 next = EllipsePoint(center, radii, i * Mathf.PI * 2f / segments);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }

        Vector3 EllipsePoint(Vector2 center, Vector2 radii, float angle)
        {
            return new Vector3(center.x + Mathf.Cos(angle) * radii.x, gizmoHeight, center.y + Mathf.Sin(angle) * radii.y);
        }
    }
}
