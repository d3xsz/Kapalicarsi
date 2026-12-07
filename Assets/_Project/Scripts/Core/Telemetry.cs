using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Playtest telemetrisi (sadece host kaydeder). Her maç bir CSV dosyasına yazılır:
    /// &lt;oyun klasörü&gt;/Playtest/mac_YYYYMMDD_HHMMSS.csv  (editörde proje klasörü).
    /// Sütunlar: t (maç başından sn), phase, event, pid (ağ nesnesi), client, team, bot, x, z, zone, detail.
    /// Olaylar: match_start, player, hide, hide_fail, hide_auto, phase_search, pos (her saniye),
    /// search, shot, respawn, zone_warning, zone_closed, match_end.
    /// Rapor: Tools/playtest_report.py
    /// </summary>
    public static class Telemetry
    {
        public const string Header = "t,phase,event,pid,client,team,bot,x,z,zone,detail";

        static readonly List<string> rows = new List<string>();
        static float startTime;
        static float nextSample;
        static DateTime startedAt;

        public static bool Recording { get; private set; }
        public static string LastFile { get; private set; }

        public static float Elapsed => Recording ? Time.time - startTime : 0f;

        public static void Begin()
        {
            rows.Clear();
            Recording = true;
            startTime = Time.time;
            nextSample = 0f;
            startedAt = DateTime.Now;
            Event("match_start", null, null, $"players={CountHumans()}");
            foreach (PlayerIdentity p in PlayerIdentity.All)
                if (p != null) Event("player", p, p.transform.position, p.IsBot ? "bot" : "human");
        }

        /// <summary>Her karede çağrılır; saniyede bir tüm oyuncuların konumunu yazar.</summary>
        public static void Tick()
        {
            if (!Recording || Time.time < nextSample) return;
            nextSample = Time.time + 1f;
            foreach (PlayerIdentity p in PlayerIdentity.All)
                if (p != null) Event("pos", p, p.transform.position, null);
        }

        public static void Event(string type, PlayerIdentity who, Vector3? pos, string detail)
        {
            if (!Recording) return;
            var ci = CultureInfo.InvariantCulture;
            GameManager gm = GameManager.Instance;
            string zone = "";
            if (pos.HasValue && gm != null && gm.Zones != null)
            {
                ZoneId? z = gm.Zones.GetZoneAt(pos.Value);
                zone = z.HasValue ? z.Value.ToString() : "";
            }
            var sb = new StringBuilder();
            sb.Append(Elapsed.ToString("0.00", ci)).Append(',');
            sb.Append(gm != null ? gm.Phase.ToString() : "").Append(',');
            sb.Append(type).Append(',');
            if (who != null)
                sb.Append(who.NetworkObjectId).Append(',').Append(who.OwnerClientId).Append(',')
                  .Append(who.Team).Append(',').Append(who.IsBot ? 1 : 0).Append(',');
            else
                sb.Append(",,,,");
            if (pos.HasValue)
                sb.Append(pos.Value.x.ToString("0.00", ci)).Append(',').Append(pos.Value.z.ToString("0.00", ci)).Append(',');
            else
                sb.Append(",,");
            sb.Append(zone).Append(',');
            sb.Append(Clean(detail));
            rows.Add(sb.ToString());
        }

        /// <summary>Maçı kapatır ve dosyayı yazar. Dosya yolunu döndürür (hata olursa null).</summary>
        public static string End(string detail)
        {
            if (!Recording) return null;
            Event("match_end", null, null, detail);
            Recording = false;
            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Playtest"));
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, $"mac_{startedAt:yyyyMMdd_HHmmss}.csv");
                var all = new List<string>(rows.Count + 1) { Header };
                all.AddRange(rows);
                File.WriteAllLines(path, all, new UTF8Encoding(false));
                LastFile = path;
                Debug.Log($"[Telemetry] Maç kaydı yazıldı: {path} ({rows.Count} satır)");
                return path;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Telemetry] Kayıt yazılamadı: " + e.Message);
                return null;
            }
        }

        static int CountHumans()
        {
            int n = 0;
            foreach (PlayerIdentity p in PlayerIdentity.All)
                if (p != null && !p.IsBot) n++;
            return n;
        }

        static string Clean(string s) =>
            string.IsNullOrEmpty(s) ? "" : s.Replace(',', ';').Replace('\n', ' ').Replace('\r', ' ');
    }
}
