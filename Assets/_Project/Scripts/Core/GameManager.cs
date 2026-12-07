using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GrandBazaar
{
    /// <summary>
    /// Maç akışı: Lobby, Saklama, Arama, Bitiş. Ağ üzerinde HOST YETKİLİDİR:
    /// kurallar, süre, puan ve paralar host'ta tutulur; faz/süre/puan/saklanan-bölge bilgisi
    /// herkese ağ değişkenleriyle senkronize edilir. Oyuncular saklama/arama isteğini host'a gönderir.
    /// Bölge uyarı/kapanma olayları ve kırmızı daireler host'tan istemcilere yayınlanır.
    /// </summary>
    public partial class GameManager : NetworkBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Süreler (öneri, playtest'te ayarlanır)")]
        [Tooltip("Saklama (haritada seçim). Çarşı saatine dahil değil; herkes saklayınca 5 sn geri sayıp biter.")]
        [SerializeField] float hideDuration = 45f;
        [Tooltip("Arama: herkes çarşıya yerleştiği andan sayılır, çarşı saati 09:00-17:00 (9 dk; 1 saat = 67,5 sn).")]
        [SerializeField] float searchDuration = 540f;

        [Header("Bağlantılar")]
        [SerializeField] ZoneManager zoneManager;

        [Header("Kurallar")]
        [Tooltip("Host, dükkânla oyuncu arasındaki mesafeyi bundan büyükse isteği reddeder.")]
        [SerializeField] float maxInteractDistance = 4f;

        [Header("Test")]
        [Tooltip("Bütün paralar saklanınca saklama fazı bu kadar saniye sonra biter (fikir değiştirmek için pay).")]
        [SerializeField] float hideDoneSeconds = 5f;
        float HideDoneSeconds => hideDoneSeconds > 0f ? hideDoneSeconds : 5f;

        // --- Senkronize durum (host yazar, herkes okur) ---
        readonly NetworkVariable<GamePhase> phase = new NetworkVariable<GamePhase>(GamePhase.Lobby);
        readonly NetworkVariable<double> phaseEndsAt = new NetworkVariable<double>(0);
        readonly NetworkVariable<int> pointsA = new NetworkVariable<int>();
        readonly NetworkVariable<int> pointsB = new NetworkVariable<int>();
        readonly NetworkVariable<int> foundA = new NetworkVariable<int>();
        readonly NetworkVariable<int> foundB = new NetworkVariable<int>();
        readonly NetworkVariable<int> hitsA = new NetworkVariable<int>();
        readonly NetworkVariable<int> hitsB = new NetworkVariable<int>();
        readonly NetworkVariable<byte> placedA = new NetworkVariable<byte>();
        readonly NetworkVariable<byte> placedB = new NetworkVariable<byte>();

        /// <summary>Sadece host'ta anlamlı (gerçek puan tablosu ve saklanan eşyalar).</summary>
        public ScoreBoard Score { get; } = new ScoreBoard();
        public ItemRegistry Items { get; } = new ItemRegistry();

        public GamePhase Phase => phase.Value;
        public float HideDuration => hideDuration;
        public float SearchDuration => searchDuration;

        public float TimeRemaining
        {
            get
            {
                if (!IsSpawned) return 0f;
                return Mathf.Max(0f, (float)(phaseEndsAt.Value - NetworkManager.ServerTime.Time));
            }
        }

        public int Points(TeamId team) => team == TeamId.A ? pointsA.Value : pointsB.Value;
        public int ItemsFound(TeamId team) => team == TeamId.A ? foundA.Value : foundB.Value;
        public int CorrectHits(TeamId team) => team == TeamId.A ? hitsA.Value : hitsB.Value;

        /// <summary>Takımın bu bölgede duran para sayısı (0..StashesPerZone). Herkes okuyabilir.</summary>
        public int PlacedCount(TeamId team, ZoneId zone)
        {
            byte packed = team == TeamId.A ? placedA.Value : placedB.Value;   // bölge başına 2 bit
            return (packed >> ((int)zone * 2)) & 3;
        }

        /// <summary>Takım bu bölgedeki bütün saklama haklarını kullandı mı?</summary>
        public bool HasPlaced(TeamId team, ZoneId zone) => PlacedCount(team, zone) >= ScoreBoard.StashesPerZone;

        public ZoneManager Zones => zoneManager;

        public event Action<GamePhase> PhaseChanged;
        /// <summary>Kazanan takım; beraberlikte null.</summary>
        public event Action<TeamId?> MatchEnded;
        /// <summary>Bu makinedeki oyuncuya host'tan gelen mesaj (saklama/arama sonucu vb.).</summary>
        public event Action<string> LocalMessage;

        // ------------------------------------------------------------------ Takım arkadaşının sakladığı tezgâhlar
        // Host her değişiklikte (saklama, bulunma, bölge kapanması, yeni maç) her takımın para tezgâhlarını SADECE o takımın
        // oyuncularına gönderir (rakip bilmez). Sıra: bölge * StashesPerZone + yer; -1 = boş.
        readonly int[] myTeamSpots = NewSpotArray();
        static int[] NewSpotArray()
        {
            var a = new int[ScoreBoard.StashesPerTeam];
            for (int i = 0; i < a.Length; i++) a[i] = -1;
            return a;
        }
        /// <summary>Bu makinedeki oyuncunun takımı bu tezgâha para sakladı mı?</summary>
        public bool IsMyTeamSpot(int spotId) => spotId >= 0 && Array.IndexOf(myTeamSpots, spotId) >= 0;
        public IReadOnlyList<int> MyTeamSpots => myTeamSpots;
        public event Action TeamSpotsChanged;

        void ServerSyncTeamSpots()
        {
            if (!IsServer || !IsSpawned) return;
            foreach (TeamId t in new[] { TeamId.A, TeamId.B })
            {
                int[] spots = NewSpotArray();
                for (int z = 0; z < 3; z++)
                {
                    var list = Items.Placed(t, (ZoneId)z);
                    for (int k = 0; k < list.Count && k < ScoreBoard.StashesPerZone; k++)
                        if (list[k] != null) spots[z * ScoreBoard.StashesPerZone + k] = list[k].Id;
                }
                var ids = new List<ulong>();
                foreach (PlayerIdentity p in PlayerIdentity.All)
                    if (p != null && !p.IsBot && p.IsSpawned && p.Team == t && !ids.Contains(p.OwnerClientId)) ids.Add(p.OwnerClientId);
                if (ids.Count > 0) TeamSpotsRpc(spots, RpcTarget.Group(ids, RpcTargetUse.Temp));
            }
        }

        /// <summary>Host: oyuncu katıldı ya da takımı değişti; tezgâh bilgisini yeniden gönder.</summary>
        public void ServerResendTeamSpots() { ServerSyncTeamSpots(); ServerSyncTraps(); }

        [Rpc(SendTo.SpecifiedInParams)]
        void TeamSpotsRpc(int[] spots, RpcParams rpcParams = default)
        {
            for (int i = 0; i < myTeamSpots.Length; i++) myTeamSpots[i] = spots != null && i < spots.Length ? spots[i] : -1;
            TeamSpotsChanged?.Invoke();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[GameManager] Sahnede birden fazla GameManager var, fazlası kapatıldı.");
                enabled = false;
                return;
            }
            Instance = this;
            if (zoneManager == null) zoneManager = FindAnyObjectByType<ZoneManager>();
        }

        public override void OnNetworkSpawn()
        {
            phase.OnValueChanged += OnPhaseValueChanged;
            if (GetComponent<AmmoCrates>() == null) gameObject.AddComponent<AmmoCrates>();   // mermi kutularının görüntüsü (her makinede)
            if (GetComponent<RevealGlow>() == null) gameObject.AddComponent<RevealGlow>();   // verici açıkken duvar arkasından parlama
            if (zoneManager != null)
            {
                zoneManager.ZoneClosed += OnZoneClosedLocal;
                zoneManager.ZonesReset += OnZonesResetLocal;
            }
            if (IsServer)
            {
                if (zoneManager != null)
                {
                    zoneManager.ZoneWarning += ServerZoneWarning;
                    zoneManager.ZoneClosed += ServerZoneClosed;
                    zoneManager.ZonesReset += ServerZonesReset;
                }
                AlertCircles.Added += ServerCircleAdded;
            }
        }

        public override void OnNetworkDespawn()
        {
            phase.OnValueChanged -= OnPhaseValueChanged;
            if (zoneManager != null)
            {
                zoneManager.ZoneClosed -= OnZoneClosedLocal;
                zoneManager.ZonesReset -= OnZonesResetLocal;
                zoneManager.ZoneWarning -= ServerZoneWarning;
                zoneManager.ZoneClosed -= ServerZoneClosed;
                zoneManager.ZonesReset -= ServerZonesReset;
            }
            AlertCircles.Added -= ServerCircleAdded;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        void OnPhaseValueChanged(GamePhase previous, GamePhase next)
        {
            Debug.Log($"[GameManager] Faz: {next}");
            PhaseChanged?.Invoke(next);
        }

        void Update()
        {
            if (!IsServer || !IsSpawned) return;
            if (Phase != GamePhase.Hide && Phase != GamePhase.Search) return;
            Telemetry.Tick();
            ServerTickAmmo();
            ServerTickDeploy();
            ServerTickCart();
            ServerTickMissions();
            if (NetworkManager.ServerTime.Time < phaseEndsAt.Value) return;

            if (Phase == GamePhase.Hide) BeginSearch();
            else EndMatch();
        }

        // ------------------------------------------------------------------ Host: maç akışı

        public void StartMatch()
        {
            if (!IsServer) return;
            Score.Reset();
            ServerClearAmmo();
            ServerResetHints();
            ServerResetDeploy();
            ServerResetCart();
            ServerResetMoney();
            ServerResetTraps();
            ServerResetMissions();
            foreach (PlayerIdentity p in PlayerIdentity.All) if (p != null) p.ServerResetStats();
            Items.Clear();
            foreach (HideSpot spot in HideSpot.All) spot.ResetSpot();
            AlertCircles.Clear();
            ClearCirclesRpc();
            if (zoneManager != null) zoneManager.ResetZones();
            SyncState();
            SetPhase(GamePhase.Hide, hideDuration);
            Telemetry.Begin();
        }

        /// <summary>Test yardımcısı (sadece host): bir sonraki faza geçer.</summary>
        public void DebugSkipPhase()
        {
            if (!IsServer) return;
            switch (Phase)
            {
                case GamePhase.Hide: BeginSearch(); break;
                case GamePhase.Search: EndMatch(); break;
                default: StartMatch(); break;
            }
        }

        void BeginSearch()
        {
            // saklanmayan paralar rastgele tezgâhlara konur (ceza yok; botlar da böyle saklar)
            foreach (TeamId team in new[] { TeamId.A, TeamId.B })
            {
                int auto = AutoHideMissing(team);
                if (auto == 0 || !HasHumans(team)) continue;
                foreach (PlayerIdentity p in PlayerIdentity.All)
                    if (p != null && !p.IsBot && p.Team == team)
                        SendMessageTo(p.OwnerClientId, $"Süre bitti: {auto} para rastgele tezgâhlara saklandı (haritada işaretli).");
            }
            SyncState();
            SetPhase(GamePhase.Search, searchDuration);
            ServerBeginDeploy();   // önce herkes bölgesini seçer; NPC, bot ve bölge takvimi yerleştirmede başlar
            ServerSpawnAmmo();
            Telemetry.Event("phase_search", null, null, $"placedA={Items.PlacedCount(TeamId.A)};placedB={Items.PlacedCount(TeamId.B)}");
        }

        bool HasHumans(TeamId team)
        {
            foreach (PlayerIdentity p in PlayerIdentity.All)
                if (p != null && !p.IsBot && p.Team == team) return true;
            return false;
        }

        /// <summary>Eksik paraları rastgele tezgâhlara koyar; kaç tane konduğunu döndürür.</summary>
        int AutoHideMissing(TeamId team)
        {
            int n = 0;
            foreach (ZoneId zone in new[] { ZoneId.Inner, ZoneId.Middle, ZoneId.Outer })
                while (!Items.IsFull(team, zone))
                {
                    var options = HideSpot.All.FindAll(s => s != null && s.Zone == zone && Items.CanPlace(team, s));
                    if (options.Count == 0) break;
                    HideSpot spot = options[UnityEngine.Random.Range(0, options.Count)];
                    if (!Items.TryPlace(team, spot)) break;
                    n++;
                    Telemetry.Event("hide_auto", null, NpcAgent.StandPoint(spot), $"team={team};spot={spot.name}");
                }
            return n;
        }

        void EndMatch()
        {
            if (zoneManager != null) zoneManager.StopSchedule();
            ServerClearAmmo();
            ServerResetCart();
            SetPhase(GamePhase.End, 0f);
            TeamId? winner = Score.Winner();
            Debug.Log($"[GameManager] Maç bitti. Kazanan: {(winner.HasValue ? winner.Value.ToString() : "berabere")}  " +
                      $"A={Score.Points(TeamId.A)}  B={Score.Points(TeamId.B)}");
            MatchEndedRpc(winner.HasValue ? (int)winner.Value : -1);
            Telemetry.End($"winner={(winner.HasValue ? winner.Value.ToString() : "draw")};A={Score.Points(TeamId.A)};B={Score.Points(TeamId.B)};" +
                          $"foundA={Score.ItemsFound(TeamId.A)};foundB={Score.ItemsFound(TeamId.B)};hitsA={Score.CorrectHits(TeamId.A)};hitsB={Score.CorrectHits(TeamId.B)}");
        }

        void SetPhase(GamePhase next, float duration)
        {
            phaseEndsAt.Value = NetworkManager.ServerTime.Time + duration;
            phase.Value = next;
        }

        // ------------------------------------------------------------------ Host: kurallar

        /// <summary>Host: saklama fazında bir takım tezgâha para saklar.</summary>
        public bool TryHide(TeamId team, HideSpot spot)
        {
            if (!IsServer || Phase != GamePhase.Hide) return false;
            bool ok = Items.TryPlace(team, spot);
            if (ok)
            {
                SyncState();
                ServerCheckHideDone();
            }
            return ok;
        }

        /// <summary>Gerçek oyuncusu olan takımların hepsi bütün parasını sakladıysa fazın kalanı kısalır.</summary>
        void ServerCheckHideDone()
        {
            bool any = false;
            foreach (TeamId t in new[] { TeamId.A, TeamId.B })
            {
                if (!HasHumans(t)) continue;
                any = true;
                if (Items.PlacedCount(t) < ScoreBoard.StashesPerTeam) return;
            }
            if (!any) return;
            double end = NetworkManager.ServerTime.Time + HideDoneSeconds;
            if (phaseEndsAt.Value > end) phaseEndsAt.Value = end;
        }

        /// <summary>Host: arama fazında bir takım tezgâhta rakibin parasını arar.</summary>
        public bool TrySearch(TeamId searcher, HideSpot spot)
        {
            if (!IsServer || Phase != GamePhase.Search) return false;
            if (!Items.TrySearch(searcher, spot)) return false;

            Score.AddItemFound(searcher);
            SyncState();
            Debug.Log($"[GameManager] Takım {searcher} para buldu ({spot.Zone}).");
            return true;
        }

        /// <summary>Host: yanlış kişiyi (NPC) vuran takım puan kaybeder.</summary>
        public void ReportWrongHit(TeamId shooterTeam)
        {
            if (!IsServer || Phase != GamePhase.Search) return;
            Score.AddWrongHit(shooterTeam);
            SyncState();
        }

        /// <summary>Host: rakibi vuran takım puan alır.</summary>
        public void ReportCorrectHit(TeamId shooterTeam)
        {
            if (!IsServer || Phase != GamePhase.Search) return;
            Score.AddCorrectHit(shooterTeam);
            SyncState();
        }

        void SyncState()
        {
            pointsA.Value = Score.Points(TeamId.A);
            pointsB.Value = Score.Points(TeamId.B);
            foundA.Value = Score.ItemsFound(TeamId.A);
            foundB.Value = Score.ItemsFound(TeamId.B);
            hitsA.Value = Score.CorrectHits(TeamId.A);
            hitsB.Value = Score.CorrectHits(TeamId.B);
            placedA.Value = PlacedMask(TeamId.A);
            placedB.Value = PlacedMask(TeamId.B);
            ServerSyncTeamSpots();
        }

        byte PlacedMask(TeamId team)
        {
            int mask = 0;
            for (int z = 0; z < 3; z++) mask |= Mathf.Min(3, Items.PlacedCount(team, (ZoneId)z)) << (z * 2);
            return (byte)mask;
        }

        /// <summary>Host: yeni oyuncuyu kişi sayısı az olan takıma atar.</summary>
        public void AssignTeam(PlayerIdentity player)
        {
            if (!IsServer) return;
            int a = 0, b = 0;
            foreach (PlayerIdentity p in PlayerIdentity.All)
            {
                if (p == null || p == player || p.IsBot) continue;
                if (p.Team == TeamId.A) a++; else b++;
            }
            TeamId team = a <= b ? TeamId.A : TeamId.B;
            player.ServerSetTeam(team, team == TeamId.A ? a : b);
        }

        /// <summary>Host: oyuncunun takımını değiştirir (lobide/test için).</summary>
        public void SwapTeam(PlayerIdentity player)
        {
            if (!IsServer) return;
            TeamId team = player.Team.Other();
            int slot = 0;
            foreach (PlayerIdentity p in PlayerIdentity.All)
                if (p != null && p != player && !p.IsBot && p.Team == team) slot++;
            player.ServerSetTeam(team, slot);
        }

        // ------------------------------------------------------------------ İstemci istekleri

        /// <summary>Bu makinedeki oyuncu (haritadan): tezgâha para saklar; kendi sakladıkları yere tıklarsa geri alır.</summary>
        public void RequestHide(HideSpot spot)
        {
            if (spot != null && IsSpawned) RequestHideRpc(spot.Id);
        }

        /// <summary>Bu makinedeki oyuncu: dükkânı arama isteği gönderir.</summary>
        public void RequestSearch(HideSpot spot)
        {
            if (spot != null && IsSpawned) RequestSearchRpc(spot.Id);
        }

        [Rpc(SendTo.Server)]
        void RequestHideRpc(int spotId, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            PlayerIdentity player = PlayerIdentity.ForClient(sender);
            HideSpot spot = HideSpot.ById(spotId);
            string msg, result;
            if (player == null) { msg = "Geçersiz istek (oyuncu bulunamadı)."; result = "invalid_player"; }
            else if (spot == null) { msg = $"Geçersiz istek (dükkân #{spotId} bulunamadı)."; result = "invalid_spot"; }
            else if (Phase != GamePhase.Hide) { msg = "Saklama bitti."; result = "wrong_phase"; }
            else if (!spot.HasCounter) { msg = "Burada tezgâh yok."; result = "no_counter"; }
            else if (spot.HasItemOf(player.Team))
            {
                Items.TryTakeBack(player.Team, spot);
                SyncState();
                msg = $"{Label(spot.Zone)} bölgedeki para geri alındı."; result = "takeback";
            }
            else if (HasPlaced(player.Team, spot.Zone)) { msg = $"{Label(spot.Zone)} bölge dolu. Değiştirmek için sakladığın bir yere tıkla."; result = "zone_taken"; }
            else if (TryHide(player.Team, spot)) { msg = $"{Label(spot.Zone)} bölgeye para saklandı ({spot.ShopName})."; result = "ok"; }
            else { msg = "Buraya saklanamadı."; result = "rejected"; }
            if (player != null && spot != null)
                Telemetry.Event(result == "ok" ? "hide" : "hide_fail", player, NpcAgent.StandPoint(spot), $"spot={spot.name};result={result}");
            SendMessageTo(sender, msg);
        }

        [Rpc(SendTo.Server)]
        void RequestSearchRpc(int spotId, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            PlayerIdentity player = PlayerIdentity.ForClient(sender);
            HideSpot spot = HideSpot.ById(spotId);
            string msg, result;
            if (player == null) { msg = "Geçersiz istek (oyuncu bulunamadı)."; result = "invalid_player"; }
            else if (spot == null) { msg = $"Geçersiz istek (dükkân #{spotId} bulunamadı)."; result = "invalid_spot"; }
            else if (player.IsDead) { msg = "Vuruldun, yeniden doğmayı bekle."; result = "dead"; }
            else if (Phase != GamePhase.Search) { msg = "Şu an arama fazı değil."; result = "wrong_phase"; }
            else if (!spot.HasCounter) { msg = "Burada aranacak tezgâh yok."; result = "no_counter"; }
            else if (!InRange(player, spot)) { msg = "Tezgâha çok uzaksın."; result = "too_far"; }
            else if (TrySearch(player.Team, spot))
            {
                Telemetry.Event("search", player, NpcAgent.StandPoint(spot), $"spot={spot.name};result=found");
                player.ServerAddMoney(StashMoney);
                ServerMissionEvent(player, MissionId.Explorer);
                msg = $"Rakibin parasını buldun! Kasaya +{StashMoney} ₺"; result = "found";
                ServerTeamEvent(player.Team, EventGood, $"{player.DisplayName} para buldu!", $"{Label(spot.Zone)} bölge · {spot.ShopName}", sender);
                ServerTeamEvent(player.Team.Other(), EventBad, "Paranız bulundu!",
                    $"Rakip {Label(spot.Zone)} bölgedeki paranızı buldu ({spot.ShopName}).");
            }
            else { msg = "Bu tezgâhta bir şey yok."; result = "empty"; }
            if ((result == "found" || result == "empty") && ServerSpringTrap(player, spot))
                msg = (result == "found" ? $"+{StashMoney} ₺, ama tuzaklıydı!" : "Tuzaklı kese!") + $" Yerin {TrapSeconds:0} sn rakibe görünüyor.";
            if (player != null && spot != null && result != "found")
                Telemetry.Event("search", player, NpcAgent.StandPoint(spot), $"spot={spot.name};result={result}");
            SendMessageTo(sender, msg);
        }

        bool InRange(PlayerIdentity player, HideSpot spot)
        {
            Vector3 a = player.transform.position;
            Vector3 b = NpcAgent.StandPoint(spot);
            a.y = b.y = 0f;
            return Vector3.Distance(a, b) <= maxInteractDistance;
        }

        public void SendMessageTo(ulong clientId, string text) =>
            MessageRpc(text, RpcTarget.Single(clientId, RpcTargetUse.Temp));

        [Rpc(SendTo.SpecifiedInParams)]
        void MessageRpc(string text, RpcParams rpcParams = default) => LocalMessage?.Invoke(text);

        [Rpc(SendTo.ClientsAndHost)]
        void MatchEndedRpc(int winner) => MatchEnded?.Invoke(winner < 0 ? (TeamId?)null : (TeamId)winner);

        // ------------------------------------------------------------------ Bölge ve daire yayını

        void ServerZoneWarning(ZoneId zone, float secondsLeft)
        {
            Telemetry.Event("zone_warning", null, null, $"zone={zone};secondsLeft={secondsLeft:0}");
            ZoneWarningRpc(zone, secondsLeft);
        }

        [Rpc(SendTo.NotServer)]
        void ZoneWarningRpc(ZoneId zone, float secondsLeft) => zoneManager.ApplyRemoteWarning(zone, secondsLeft);

        void ServerZoneClosed(ZoneId zone)
        {
            ZoneClosedRpc(zone);
            Telemetry.Event("zone_closed", null, null,
                $"zone={zone};lostA={Items.PlacedCount(TeamId.A, zone)};lostB={Items.PlacedCount(TeamId.B, zone)}");
            // Kepenk indiğinde kapanan bölgede kalan oyuncu açık bir bölgede yeniden doğar: kepenkler inip NavMesh kesildikten
            // sonra (aşağıda). Hemen ışınlamak, kepenk hattının iç tarafındaki (henüz kesilmemiş) bir noktaya düşürebiliyordu.
            // Bölge haritasının sınırı ile kepenklerin indiği sokak ağızları birebir örtüşmez: harita "açık bölge" dese de
            // kepengin iç tarafında kalan oyuncu kilitli kalıyordu (özellikle İç bölge). Kepenkler inip NavMesh kesildikten
            // sonra açık bölgeye yürüyerek ulaşamayan herkes ışınlanır.
            StartCoroutine(ServerRescueLocked(zone));
            ServerAmmoZoneClosed(zone);
        }

        System.Collections.IEnumerator ServerRescueLocked(ZoneId zone)
        {
            yield return new WaitForSeconds(3.5f);   // kepenk inişi ~2,4 sn + NavMesh kesme
            if (Phase != GamePhase.Search) yield break;
            foreach (PlayerIdentity p in new List<PlayerIdentity>(PlayerIdentity.All))
            {
                if (p == null || p.IsDead) continue;
                ZoneId? at = zoneManager != null ? zoneManager.GetZoneAt(p.transform.position) : null;
                bool inClosed = at.HasValue && !zoneManager.IsOpen(at.Value);
                if (!inClosed && CanReachOpenZone(p.transform.position)) continue;
                Telemetry.Event("respawn", p, p.transform.position, "reason=locked_in");
                p.ServerRespawn();
                p.NotifyOwner("Kepenklerin arkasında kaldın: açık bir bölgede yeniden doğdun.");
            }
        }

        static NavMeshPath rescuePath;   // NavMeshPath alan başlatıcısında oluşturulamaz

        /// <summary>
        /// Konumdan Dış bölgeye (hiç kapanmaz) yürüyerek ulaşılabiliyor mu? Kepenklerin NavMesh'i kestiği hâliyle:
        /// ulaşılamıyorsa oyuncu kapanmış bir bölgede/kepenk arkasında kalmıştır. (Eskiden en yakın "açık" doğma noktasına
        /// bakılıyordu; o nokta da kepengin iç tarafındaysa kilitli oyuncu "kurtulmuş" sayılıyordu.)
        /// </summary>
        bool CanReachOpenZone(Vector3 position) => SpawnUtil.ReachesOuter(position);

        [Rpc(SendTo.NotServer)]
        void ZoneClosedRpc(ZoneId zone) => zoneManager.Close(zone);

        void ServerZonesReset() => ZonesResetRpc();

        [Rpc(SendTo.NotServer)]
        void ZonesResetRpc() => zoneManager.ResetZones();

        void ServerCircleAdded(AlertCircles.Circle c) =>
            AlertCircleRpc(c.center, c.radius, AlertCircles.Duration, c.zone.HasValue ? (int)c.zone.Value : -1);

        [Rpc(SendTo.NotServer)]
        void AlertCircleRpc(Vector3 center, float radius, float duration, int zone) =>
            AlertCircles.AddExact(center, radius, duration, zone < 0 ? (ZoneId?)null : (ZoneId)zone);

        [Rpc(SendTo.NotServer)]
        void ClearCirclesRpc() => AlertCircles.Clear();

        // ------------------------------------------------------------------ Herkeste (görsel)

        void OnZoneClosedLocal(ZoneId zone)
        {
            foreach (HideSpot spot in HideSpot.All)
                if (spot.Zone == zone) spot.CloseShop();
            if (IsServer)
            {
                Items.LoseItemsInZone(zone);
                SyncState();
            }
        }

        void OnZonesResetLocal()
        {
            // Sadece kepenkler kalkar; saklanan eşyalar maç başında (StartMatch) temizlenir.
            foreach (HideSpot spot in HideSpot.All) spot.Reopen();
        }

        public static string Label(ZoneId zone)
        {
            switch (zone)
            {
                case ZoneId.Inner: return "İç";
                case ZoneId.Middle: return "Orta";
                default: return "Dış";
            }
        }
    }
}
