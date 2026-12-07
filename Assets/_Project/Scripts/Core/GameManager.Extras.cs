using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// GameManager ekleri (playtest sonrası):
    /// - Takım bildirimleri: para bulundu, takım arkadaşı rakibi vurdu / vuruldu, dilenci ipucu (sadece o takıma).
    /// - Mermi kutuları: arama fazında sokaklara dağılır; üstünden geçen oyuncu mermi alır, kutu bir süre sonra başka yerde çıkar.
    /// - Dilenci ipuçları: dilenciyle konuşan oyuncunun takımına, rakibin parasının saklandığı dükkân türü söylenir.
    /// </summary>
    public partial class GameManager
    {
        // ================================================================== Toplu doğuş (arama başı)
        // Saklama bitince herkes bölgesini seçer; seçen bekler. Herkes seçince (ya da süre dolunca) host tüm oyuncuları
        // aynı anda farklı doğma noktalarına koyar, NPC ve botlar da o anda doğar: kimse diğerinin yanında "ışınlanmaz".

        [Header("Toplu doğuş")]
        [Tooltip("Arama başında bölge seçimi için en uzun bekleme (sn); dolunca seçmeyenler son seçtikleri/açık bir bölgede doğar.")]
        [SerializeField] float deployMaxSeconds = 20f;

        readonly NetworkVariable<bool> deployed = new NetworkVariable<bool>(false);
        readonly NetworkVariable<int> deployChosen = new NetworkVariable<int>(0);
        readonly NetworkVariable<int> deployTotal = new NetworkVariable<int>(0);
        readonly NetworkVariable<double> deployEndsAt = new NetworkVariable<double>(0);
        readonly Dictionary<ulong, ZoneId> deployChoice = new Dictionary<ulong, ZoneId>();

        /// <summary>Arama fazında herkes yerleştirildi mi (öncesinde bölge seçimi / bekleme).</summary>
        public bool Deployed => deployed.Value;
        public int DeployChosen => deployChosen.Value;
        public int DeployTotal => deployTotal.Value;
        public float DeploySecondsLeft => IsSpawned ? Mathf.Max(0f, (float)(deployEndsAt.Value - NetworkManager.ServerTime.Time)) : 0f;

        void ServerBeginDeploy()
        {
            deployChoice.Clear();
            deployed.Value = false;
            deployEndsAt.Value = NetworkManager.ServerTime.Time + deployMaxSeconds;
            ServerUpdateDeployCounts();
        }

        void ServerResetDeploy()
        {
            deployChoice.Clear();
            deployed.Value = false;
            deployChosen.Value = 0;
            deployTotal.Value = 0;
        }

        void ServerUpdateDeployCounts()
        {
            int total = 0, chosen = 0;
            foreach (PlayerIdentity p in PlayerIdentity.All)
            {
                if (p == null || p.IsBot || !p.IsSpawned) continue;
                total++;
                if (deployChoice.ContainsKey(p.OwnerClientId)) chosen++;
            }
            deployTotal.Value = total;
            deployChosen.Value = chosen;
            if (!deployed.Value && Phase == GamePhase.Search && total > 0 && chosen >= total) ServerDeploy();
        }

        void ServerTickDeploy()
        {
            if (Phase != GamePhase.Search || deployed.Value) return;
            if (NetworkManager.ServerTime.Time >= deployEndsAt.Value) ServerDeploy();
            else if (Time.frameCount % 30 == 0) ServerUpdateDeployCounts();   // ayrılan oyuncu sayıdan düşsün
        }

        /// <summary>Bu makinedeki oyuncu: doğacağı bölgeyi bildirir.</summary>
        public void ChooseSpawnZone(ZoneId zone)
        {
            if (IsSpawned) ChooseSpawnZoneRpc(zone);
        }

        [Rpc(SendTo.Server)]
        void ChooseSpawnZoneRpc(ZoneId zone, RpcParams rpcParams = default)
        {
            if (Phase != GamePhase.Search) return;
            ulong sender = rpcParams.Receive.SenderClientId;
            if (zoneManager != null && !zoneManager.IsUsable(zone)) zone = FirstUsable();
            deployChoice[sender] = zone;
            if (deployed.Value)
            {
                // geç katılan / sonradan seçen: hemen yerleştir
                PlayerIdentity p = PlayerIdentity.ForClient(sender);
                if (p != null) ServerPlace(p, zone, new HashSet<SpawnPoint>());
                return;
            }
            ServerUpdateDeployCounts();
        }

        ZoneId FirstUsable()
        {
            foreach (ZoneId z in new[] { ZoneId.Outer, ZoneId.Middle, ZoneId.Inner })
                if (zoneManager == null || zoneManager.IsUsable(z)) return z;
            return ZoneId.Outer;
        }

        void ServerDeploy()
        {
            if (deployed.Value) return;
            deployed.Value = true;
            SetPhase(GamePhase.Search, searchDuration);   // çarşı saati 09:00'dan şimdi başlar: bölge seçimi süreye dahil değil
            var used = new HashSet<SpawnPoint>();
            foreach (PlayerIdentity p in new List<PlayerIdentity>(PlayerIdentity.All))
            {
                if (p == null || p.IsBot || !p.IsSpawned) continue;
                ZoneId zone = deployChoice.TryGetValue(p.OwnerClientId, out ZoneId z) ? z : FirstUsable();
                ServerPlace(p, zone, used);
            }
            // NPC'ler ve botlar da şimdi doğar; bölge takvimi şimdi başlar
            if (NpcSpawner.Instance != null) NpcSpawner.Instance.SpawnForDeploy();
            if (zoneManager != null) zoneManager.BeginSchedule();
            Telemetry.Event("deploy", null, null, $"chosen={deployChosen.Value};total={deployTotal.Value}");
        }

        /// <summary>Oyuncuyu bölgedeki, başka oyuncuya verilmemiş rastgele bir arama doğma noktasına koyar.</summary>
        void ServerPlace(PlayerIdentity p, ZoneId zone, HashSet<SpawnPoint> used)
        {
            if (zoneManager != null && !zoneManager.IsUsable(zone)) zone = FirstUsable();
            var options = new List<SpawnPoint>();
            foreach (SpawnPoint sp in SpawnPoint.All)
                if (sp != null && sp.kind == SpawnKind.Search && sp.zone == zone && !used.Contains(sp)) options.Add(sp);
            if (options.Count == 0)
                foreach (SpawnPoint sp in SpawnPoint.All)
                    if (sp != null && sp.kind == SpawnKind.Search && sp.zone == zone) options.Add(sp);
            if (options.Count == 0) { p.ServerRespawn(); return; }
            SpawnPoint pick = options[UnityEngine.Random.Range(0, options.Count)];
            used.Add(pick);
            p.ServerTeleport(pick.transform.position, pick.transform.rotation);
        }

        // ================================================================== Takım bildirimleri

        public const int EventGood = 0, EventBad = 1, EventHint = 2, EventInfo = 3;

        /// <summary>Bu makinede: takım bildirimi geldi (tür, başlık, alt satır ya da null).</summary>
        public event Action<int, string, string> TeamEvent;

        /// <summary>Host: bir takımın (gerçek) oyuncularına bildirim. except: bu istemci hariç.</summary>
        public void ServerTeamEvent(TeamId team, int kind, string title, string sub, ulong except = ulong.MaxValue)
        {
            if (!IsServer || !IsSpawned) return;
            var ids = new List<ulong>();
            foreach (PlayerIdentity p in PlayerIdentity.All)
                if (p != null && !p.IsBot && p.IsSpawned && p.Team == team && p.OwnerClientId != except && !ids.Contains(p.OwnerClientId))
                    ids.Add(p.OwnerClientId);
            if (ids.Count == 0) return;
            TeamEventRpc(kind, title ?? "", sub ?? "", RpcTarget.Group(ids, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void TeamEventRpc(int kind, string title, string sub, RpcParams rpcParams = default) =>
            TeamEvent?.Invoke(kind, title, string.IsNullOrEmpty(sub) ? null : sub);

        // ================================================================== Mermi kutuları

        [Header("Mermi kutuları")]
        [SerializeField] int ammoCrateCount = 16;
        [SerializeField] int ammoPerCrate = 3;
        [SerializeField] float ammoRespawnSeconds = 35f;
        [SerializeField] float ammoPickupDistance = 2.2f;

        // sahnede 0 kaydedilmişse varsayılan (eski sahne verisinde bu alanlar 0 kalmıştı ve hiç sandık çıkmıyordu)
        int CrateCount => ammoCrateCount > 0 ? Mathf.Min(ammoCrateCount, 8) : 8;
        int PerCrate => ammoPerCrate > 0 ? ammoPerCrate : 3;
        float RespawnSeconds => ammoRespawnSeconds > 0f ? ammoRespawnSeconds : 35f;
        float PickupDistance => ammoPickupDistance > 0f ? ammoPickupDistance : 2.2f;
        float HintCooldown => hintCooldown > 0f ? hintCooldown : 25f;

        readonly List<Vector3> ammoPos = new List<Vector3>();
        readonly List<bool> ammoActive = new List<bool>();
        readonly List<float> ammoRespawnAt = new List<float>();   // sadece host

        public IReadOnlyList<Vector3> AmmoPositions => ammoPos;
        public IReadOnlyList<bool> AmmoActive => ammoActive;
        /// <summary>Bu makinede: kutu listesi ya da bir kutunun durumu değişti.</summary>
        public event Action AmmoChanged;

        void ServerSpawnAmmo()
        {
            ammoPos.Clear(); ammoActive.Clear(); ammoRespawnAt.Clear();
            for (int i = 0; i < CrateCount; i++)
            {
                if (!TryAmmoSpot(out Vector3 p)) continue;
                ammoPos.Add(p); ammoActive.Add(true); ammoRespawnAt.Add(0f);
            }
            AmmoSetRpc(ammoPos.ToArray());
        }

        /// <summary>Hazır yerlerden (AmmoSpots) biri: açık bölgede, diğer sehpalara 20 m'den yakın değil, o an üstünde kimse ya da bir şey yok.</summary>
        bool TryAmmoSpot(out Vector3 p)
        {
            p = default;
            var spots = AmmoSpots.Points;
            if (zoneManager == null) return false;
            for (int attempt = 0; attempt < 300 && spots.Length > 0; attempt++)
            {
                // önce bölge, sonra yer: dış bölgenin yeri çok, yoksa neredeyse hepsi orada çıkar
                var zone = (ZoneId)UnityEngine.Random.Range(0, 3);
                if (!zoneManager.IsUsable(zone)) continue;
                int i = UnityEngine.Random.Range(0, spots.Length), n = 0;
                while (n < spots.Length && zoneManager.GetZoneAt(spots[i]) != zone) { i = (i + 1) % spots.Length; n++; }
                if (n == spots.Length) continue;
                Vector3 s = spots[i];
                bool near = false;
                for (int k = 0; k < ammoPos.Count && !near; k++)
                    if (ammoActive.Count > k && ammoActive[k] && (ammoPos[k] - s).sqrMagnitude < 20f * 20f) near = true;
                if (near || Physics.CheckCapsule(s + Vector3.up * 0.5f, s + Vector3.up * 1.4f, 0.35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                p = s;
                return true;
            }
            return false;
        }

        static bool IsCharacter(Collider c) => c.GetComponentInParent<PlayerIdentity>() != null || c.GetComponentInParent<NpcAgent>() != null;

        /// <summary>Zemin yüksekliği (karakterler hariç).</summary>
        public static bool Ground(Vector3 p, out float y)
        {
            y = p.y;
            var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 1.5f, p.z), Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; bool ok = false;
            foreach (var h in hits)
            {
                if (h.normal.y < 0.7f || IsCharacter(h.collider)) continue;
                if (h.distance < best) { best = h.distance; y = h.point.y; ok = true; }
            }
            return ok;
        }

        void ServerClearAmmo()
        {
            ammoPos.Clear(); ammoActive.Clear(); ammoRespawnAt.Clear();
            if (IsSpawned) AmmoClearRpc();
        }

        /// <summary>Host: kapanan bölgedeki kutular kalkar.</summary>
        void ServerAmmoZoneClosed(ZoneId zone)
        {
            for (int i = 0; i < ammoPos.Count; i++)
            {
                if (!ammoActive[i] || zoneManager == null || zoneManager.GetZoneAt(ammoPos[i]) != zone) continue;
                ammoActive[i] = false;
                ammoRespawnAt[i] = Time.time + RespawnSeconds;
                AmmoStateRpc(i, false, ammoPos[i]);
            }
        }

        void ServerTickAmmo()
        {
            if (Phase != GamePhase.Search) return;
            for (int i = 0; i < ammoPos.Count; i++)
            {
                if (ammoActive[i] || Time.time < ammoRespawnAt[i]) continue;
                if (!TryAmmoSpot(out Vector3 p)) { ammoRespawnAt[i] = Time.time + 5f; continue; }
                ammoPos[i] = p;
                ammoActive[i] = true;
                AmmoStateRpc(i, true, p);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AmmoSetRpc(Vector3[] positions)
        {
            if (IsServer) { AmmoChanged?.Invoke(); return; }
            ammoPos.Clear(); ammoActive.Clear();
            foreach (var p in positions) { ammoPos.Add(p); ammoActive.Add(true); }
            AmmoChanged?.Invoke();
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AmmoStateRpc(int index, bool active, Vector3 position)
        {
            if (!IsServer)
            {
                while (ammoPos.Count <= index) { ammoPos.Add(position); ammoActive.Add(false); }
                ammoPos[index] = position;
                ammoActive[index] = active;
            }
            AmmoChanged?.Invoke();
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AmmoClearRpc()
        {
            if (!IsServer) { ammoPos.Clear(); ammoActive.Clear(); }
            AmmoChanged?.Invoke();
        }

        /// <summary>Bu makinedeki oyuncu: kutuyu almak ister.</summary>
        public void RequestAmmo(int index)
        {
            if (IsSpawned) RequestAmmoRpc(index);
        }

        [Rpc(SendTo.Server)]
        void RequestAmmoRpc(int index, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            PlayerIdentity player = PlayerIdentity.ForClient(sender);
            if (player == null || player.IsDead || Phase != GamePhase.Search) return;
            if (index < 0 || index >= ammoPos.Count || !ammoActive[index]) return;
            Vector3 a = player.transform.position, b = ammoPos[index];
            a.y = b.y = 0f;
            if (Vector3.Distance(a, b) > PickupDistance + 1f) return;
            Revolver gun = player.GetComponent<Revolver>();
            if (gun == null) return;
            int added = gun.ServerAddAmmo(PerCrate);
            if (added <= 0) { player.NotifyOwner("Mermin dolu."); return; }
            ammoActive[index] = false;
            ammoRespawnAt[index] = Time.time + RespawnSeconds;
            AmmoStateRpc(index, false, ammoPos[index]);
            AmmoPickedRpc(added, RpcTarget.Single(sender, RpcTargetUse.Temp));
            Telemetry.Event("ammo_pickup", player, ammoPos[index], $"added={added}");
        }

        /// <summary>Bu makinede: oyuncu mermi aldı (adet).</summary>
        public event Action<int> AmmoPicked;

        [Rpc(SendTo.SpecifiedInParams)]
        void AmmoPickedRpc(int added, RpcParams rpcParams = default) => AmmoPicked?.Invoke(added);

        // ================================================================== Dilenci ipuçları

        [Header("Dilenci ipuçları")]
        [SerializeField] float hintCooldown = 25f;
        readonly HashSet<(ulong, int)> hintsGiven = new HashSet<(ulong, int)>();
        readonly Dictionary<ulong, float> hintNext = new Dictionary<ulong, float>();

        void ServerResetHints()
        {
            hintsGiven.Clear();
            hintNext.Clear();
        }

        /// <summary>Bu makinedeki oyuncu: dilenciden ipucu ister.</summary>
        public void RequestHint(int beggarId)
        {
            if (IsSpawned) RequestHintRpc(beggarId);
        }

        [Rpc(SendTo.Server)]
        void RequestHintRpc(int beggarId, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            PlayerIdentity player = PlayerIdentity.ForClient(sender);
            BeggarSpot beggar = BeggarSpot.ById(beggarId);
            if (player == null || beggar == null || player.IsDead) return;
            if (Phase != GamePhase.Search) { SendMessageTo(sender, "Dilenci: \"Önce sakla evlat, sonra konuşuruz.\""); return; }
            Vector3 a = player.transform.position, b = beggar.transform.position;
            a.y = b.y = 0f;
            if (Vector3.Distance(a, b) > 3.5f) return;
            if (hintsGiven.Contains((sender, beggarId)))
            {
                SendMessageTo(sender, "Dilenci: \"Bildiğimi söyledim, başka dilenciye sor.\"");
                return;
            }
            if (hintNext.TryGetValue(sender, out float next) && Time.time < next)
            {
                SendMessageTo(sender, $"Dilenci: \"Biraz bekle evlat...\" ({Mathf.CeilToInt(next - Time.time)} sn)");
                return;
            }

            TeamId enemy = player.Team.Other();
            var options = new List<HideSpot>();
            foreach (ZoneId z in new[] { ZoneId.Inner, ZoneId.Middle, ZoneId.Outer })
                if (zoneManager == null || zoneManager.IsOpen(z))
                    foreach (HideSpot s in Items.Placed(enemy, z)) if (s != null) options.Add(s);
            hintsGiven.Add((sender, beggarId));
            hintNext[sender] = Time.time + HintCooldown;
            if (options.Count == 0)
            {
                SendMessageTo(sender, "Dilenci: \"Açık tezgâhlarda saklanan para görmedim evlat.\"");
                return;
            }
            HideSpot spot = options[UnityEngine.Random.Range(0, options.Count)];
            string line = BeggarLine("para kesesi", spot.ShopName);
            // konuşan oyuncuya dilencinin sözü, takımına da aynı ipucu
            ServerTeamEvent(player.Team, EventHint, "Dilenci", line);
            Telemetry.Event("hint", player, beggar.transform.position, $"beggar={beggarId};shop={spot.name};type={spot.ShopName}");
        }

        static readonly System.Globalization.CultureInfo Tr = new System.Globalization.CultureInfo("tr-TR");

        /// <summary>
        /// Dilencinin sözü: rakibin parası ve saklandığı dükkân türü, sokak ağzıyla. Örn. (Lokumcu):
        /// "Elinde para kesesi olan birini gördüm evlat, lokumcuya girdi. Lokumculara iyi bakın."
        /// </summary>
        public static string BeggarLine(string item, string shopName)
        {
            string it = string.IsNullOrEmpty(item) ? "bir şey" : item.ToLower(Tr);
            string to = ShopDative(shopName);          // lokumcuya
            string around = HintPhrase(shopName);      // lokumcuların önünde
            string[] lines =
            {
                $"\"Elinde {it} olan birini gördüm evlat, {to} girdi. Oralara iyi bakın.\"",
                $"\"Az önce koltuğunun altında {it} saklayan biri {to} doğru gitti... Bir sadaka versen fena olmazdı.\"",
                $"\"Gözüm iyi görmez ama birinin elinde {it} parlıyordu. {Capital(around)} dolanıp durdu.\"",
                $"\"Bir {it} gördüm, vallahi gördüm! Biri onu {to} bırakıp gitti.\"",
            };
            return lines[UnityEngine.Random.Range(0, lines.Length)];
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0], Tr) + s.Substring(1);

        /// <summary>Yönelme hâli: "Lokumcu" -> "lokumcuya".</summary>
        public static string ShopDative(string shopName)
        {
            switch (shopName)
            {
                case "Kuyumcu": return "kuyumcuya";
                case "Sarraf": return "sarrafa";
                case "Gümüşçü": return "gümüşçüye";
                case "Saraciye": return "saraciye dükkânına";
                case "Manifaturacı": return "manifaturacıya";
                case "Tuhafiyeci": return "tuhafiyeciye";
                case "Aktar": return "aktara";
                case "Lokumcu": return "lokumcuya";
                case "Antikacı": return "antikacıya";
                case "Seramikçi": return "seramikçiye";
                case "Bakırcı": return "bakırcıya";
                case "Tesbihçi": return "tesbihçiye";
                case "Kebapçı": return "kebapçıya";
                default: return "bir dükkâna";
            }
        }

        /// <summary>Dükkân türü için yer: "Lokumcu" -> "lokumcuların önünde".</summary>
        public static string HintPhrase(string shopName)
        {
            switch (shopName)
            {
                case "Kuyumcu": return "kuyumcuların önünde";
                case "Sarraf": return "sarrafların önünde";
                case "Gümüşçü": return "gümüşçülerin önünde";
                case "Saraciye": return "saraciye dükkânlarının önünde";
                case "Manifaturacı": return "manifaturacıların önünde";
                case "Tuhafiyeci": return "tuhafiyecilerin önünde";
                case "Aktar": return "aktarların önünde";
                case "Lokumcu": return "lokumcuların önünde";
                case "Antikacı": return "antikacıların önünde";
                case "Seramikçi": return "seramikçilerin önünde";
                case "Bakırcı": return "bakırcıların önünde";
                case "Tesbihçi": return "tesbihçilerin önünde";
                case "Kebapçı": return "kebapçının önünde";   // tek dükkân: Gel Gör Kebap
                default: return "dükkânların önünde";
            }
        }
    }
}
