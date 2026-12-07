using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace GrandBazaar
{
    /// <summary>
    /// Bir oyuncunun (gerçek oyuncu ya da test botu) ağ kimliği: takım, takım içi sıra, yeniden doğma.
    /// Takımı host atar. Vurulan oyuncu elenmez; host açık bir bölgedeki rastgele doğma noktasını seçer,
    /// oyuncunun kendi makinesi oraya ışınlanır. Saklama fazında rakip takım oyuncuları birbirini görmez.
    /// </summary>
    public class PlayerIdentity : NetworkBehaviour
    {
        public static readonly List<PlayerIdentity> All = new List<PlayerIdentity>();

        /// <summary>Bu makinedeki oyuncu.</summary>
        public static PlayerIdentity Local { get; private set; }
        public static event Action<PlayerIdentity> LocalSpawned;

        [Tooltip("Bot prefabında işaretli: host'a ait, NPC gibi gezen test oyuncusu.")]
        [SerializeField] bool isBot;

        readonly NetworkVariable<TeamId> team = new NetworkVariable<TeamId>(TeamId.A);
        readonly NetworkVariable<int> teamSlot = new NetworkVariable<int>(0);
        readonly NetworkVariable<FixedString32Bytes> playerName = new NetworkVariable<FixedString32Bytes>(default,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Maç istatistikleri (host yazar, herkes okur; Tab puan tablosu)
        readonly NetworkVariable<int> kills = new NetworkVariable<int>();
        readonly NetworkVariable<int> deaths = new NetworkVariable<int>();
        readonly NetworkVariable<int> itemsFound = new NetworkVariable<int>();
        readonly NetworkVariable<int> ping = new NetworkVariable<int>(-1);   // ms; -1: bilinmiyor / bot

        // Ölüm: vurulan oyuncu RespawnDelay sn sonra yeniden doğar (sunucu zamanı; 0 = canlı). Bu sürede görünmez,
        // vurulamaz, yürüyemez/ateş edemez/arayamaz. Tüm makinelerde HUD'daki portrede geri sayım görünür.
        public const float RespawnDelay = 5f;
        readonly NetworkVariable<double> deadUntil = new NetworkVariable<double>(0);

        double ServerTimeNow => NetworkManager != null ? NetworkManager.ServerTime.Time : 0;
        public bool IsDead => deadUntil.Value > 0 && IsSpawned;
        /// <summary>Yeniden doğmaya kalan süre (sn); canlıyken 0.</summary>
        public float RespawnSecondsLeft => IsDead ? Mathf.Max(0f, (float)(deadUntil.Value - ServerTimeNow)) : 0f;

        /// <summary>Bu makinedeki oyuncunun ölüm ekranı yazısı (ör. "Ahmet seni vurdu").</summary>
        public string DeathText { get; private set; } = "";

        /// <summary>Host: oyuncuyu öldü say; RespawnDelay sn sonra açık bir bölgede yeniden doğar.
        /// from: vuranın yeri (beden ters yöne devrilir).</summary>
        public void ServerKill(string text, Vector3 from)
        {
            if (!IsServer || IsDead) return;
            deadUntil.Value = ServerTimeNow + RespawnDelay;
            if (GameManager.Instance != null) GameManager.Instance.ServerGuardsForget(this);
            if (isBot && agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
            Vector3 push = transform.position - from;
            push.y = 0f;
            DeathTextRpc(text);
            DiedRpc(push.normalized);
        }

        [Rpc(SendTo.Owner)]
        void DeathTextRpc(string text) => DeathText = text;   // sadece ölen bilir

        /// <summary>Bedenin yıkılışı herkeste aynı (yerel görüntü).</summary>
        [Rpc(SendTo.ClientsAndHost)]
        void DiedRpc(Vector3 push)
        {
            var body = DeathBody.Spawn(GetComponent<CharacterVisual>(), push, RespawnDelay);
            if (IsLocal && body != null) ThirdPersonCamera.BeginDeath(body);
        }

        void ServerUpdateDeath()
        {
            if (!IsServer || deadUntil.Value <= 0 || ServerTimeNow < deadUntil.Value) return;
            deadUntil.Value = 0;
            if (isBot && agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
            ServerRespawn();
        }

        public int Kills => kills.Value;
        public int Deaths => deaths.Value;
        /// <summary>Maç boyunca kazanılan toplam para (₺).</summary>
        public int MoneyEarned => itemsFound.Value;
        public int Ping => ping.Value;

        public void ServerAddKill() { if (IsServer) kills.Value++; }
        public void ServerAddDeath() { if (IsServer) deaths.Value++; }

        // ------------------------------------------------------------------ Para (takım kasasında) ve cihazlar (sadece sahibi ve host bilir)
        readonly NetworkVariable<int> trackers = new NetworkVariable<int>(0, NetworkVariableReadPermission.Owner);
        readonly NetworkVariable<bool> vest = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Owner);
        readonly NetworkVariable<int> trapCount = new NetworkVariable<int>(0, NetworkVariableReadPermission.Owner);
        readonly NetworkVariable<MissionState> missions = new NetworkVariable<MissionState>(default, NetworkVariableReadPermission.Owner);
        /// <summary>Görevler (sadece sahibi ve host bilir).</summary>
        public MissionState Missions => missions.Value;
        public void ServerSetMissions(MissionState s) { if (IsServer && !isBot) missions.Value = s; }
        /// <summary>Takım kasası (₺).</summary>
        public int Money => GameManager.Instance != null ? GameManager.Instance.TeamMoney(Team) : 0;
        public int Trackers => trackers.Value;
        public bool HasVest => vest.Value;
        /// <summary>Üstündeki tuzaklı keseler.</summary>
        public int Traps => trapCount.Value;

        /// <summary>Host: oyuncu para buldu: takım kasasına girer, kendi katkısı puan tablosunda görünür.</summary>
        public void ServerAddMoney(int amount)
        {
            if (!IsServer) return;
            if (GameManager.Instance != null) GameManager.Instance.ServerAddTeamMoney(Team, amount);
            itemsFound.Value += amount;
        }
        public void ServerAddTracker(int count) { if (IsServer) trackers.Value = Mathf.Max(0, trackers.Value + count); }
        public void ServerAddTrap(int count) { if (IsServer) trapCount.Value = Mathf.Max(0, trapCount.Value + count); }
        public void ServerSetVest(bool on) { if (IsServer) vest.Value = on; }
        public void ServerRenewDisguise() { if (IsServer) disguiseUsed.Value = false; }

        public void ServerResetStats()
        {
            if (!IsServer) return;
            kills.Value = 0; deaths.Value = 0; itemsFound.Value = 0;
            trackers.Value = 0; vest.Value = false; trapCount.Value = 0; missions.Value = default;
            deadUntil.Value = 0;
            disguise.Value = -1; disguiseUsed.Value = false;   // yeni maçta kendi modeli ve yeni hak
            ServerPickBaseModel();                              // her maçta yeni rastgele karakter
        }

        // ------------------------------------------------------------------ Karakter modeli
        // Host her oyuncuya (ve bota) rastgele bir model seçer; herkes aynı değeri görür. Oyuna her girişte ve her yeni maçta
        // yeniden seçilir. Mümkünse başka bir oyuncunun modeli verilmez. -1: henüz seçilmedi (CharacterVisual eski yöntemi kullanır).
        readonly NetworkVariable<int> baseModel = new NetworkVariable<int>(-1);
        public int BaseModel => baseModel.Value;
        public event Action<int> BaseModelChanged;
        void OnBaseModelValueChanged(int previous, int next) => BaseModelChanged?.Invoke(next);
        static readonly System.Random modelRng = new System.Random(Guid.NewGuid().GetHashCode());

        void ServerPickBaseModel()
        {
            if (!IsServer) return;
            var vis = GetComponent<CharacterVisual>();
            int count = vis != null ? vis.ModelCount : 0;
            if (count <= 0) { baseModel.Value = modelRng.Next(0, 1 << 16); return; }
            var used = new System.Collections.Generic.HashSet<int>();
            foreach (PlayerIdentity p in All)
                if (p != null && p != this && p.baseModel.Value >= 0) used.Add(p.baseModel.Value % count);
            var free = new System.Collections.Generic.List<int>();
            for (int i = 0; i < count; i++) if (!used.Contains(i) && i != baseModel.Value) free.Add(i);
            if (free.Count == 0) for (int i = 0; i < count; i++) if (i != baseModel.Value || count == 1) free.Add(i);
            baseModel.Value = free[modelRng.Next(free.Count)];
        }

        float nextPingTime;

        /// <summary>Host: oyuncunun gecikmesini saniyede bir ölçer (host'un kendisi 0, botlar -1).</summary>
        void UpdatePing()
        {
            if (!IsServer || isBot || Time.unscaledTime < nextPingTime) return;
            nextPingTime = Time.unscaledTime + 1f;
            var nm = NetworkManager;
            if (nm == null) return;
            if (OwnerClientId == NetworkManager.ServerClientId) { ping.Value = 0; return; }
            var transport = nm.NetworkConfig.NetworkTransport;
            if (transport != null) ping.Value = (int)transport.GetCurrentRtt(OwnerClientId);
        }

        void LateUpdate() => UpdatePing();

        /// <summary>Bu makinede girilen oyuncu adı (bağlantı ekranı, PlayerPrefs'te saklanır).</summary>
        public static string LocalNameSetting
        {
            get => PlayerPrefs.GetString("gb_name", "");
            set { PlayerPrefs.SetString("gb_name", value ?? ""); PlayerPrefs.Save(); }
        }

        PlayerController controller;
        NavMeshAgent agent;
        Renderer[] renderers;
        readonly System.Collections.Generic.List<Renderer> hiddenRenderers = new System.Collections.Generic.List<Renderer>();
        bool hiddenFromLocal;

        public bool IsBot => isBot;
        public TeamId Team => team.Value;
        public int TeamSlot => teamSlot.Value;

        /// <summary>Görünen ad: girilen ad, yoksa "Oyuncu N" / "Bot N".</summary>
        public string DisplayName
        {
            get
            {
                string n = playerName.Value.ToString();
                if (!string.IsNullOrWhiteSpace(n)) return n;
                return isBot ? $"Bot {NetworkObjectId}" : $"Oyuncu {OwnerClientId + 1}";
            }
        }

        /// <summary>Bu makinedeki oyuncunun karakteri mi?</summary>
        public bool IsLocal => IsSpawned && IsOwner && !isBot;

        /// <summary>Takım değişti (bu makinede).</summary>
        public event Action<TeamId> TeamChanged;
        /// <summary>Oyuncuya gösterilecek bilgi (sadece sahibinde tetiklenir).</summary>
        public event Action<string> Notice;

        // Kılık değiştirme: maç başına bir kez, karakter modeli başka bir modelle değişir (herkes yeni modeli görür).
        readonly NetworkVariable<int> disguise = new NetworkVariable<int>(-1);         // model sırası; -1: kendi modeli
        readonly NetworkVariable<bool> disguiseUsed = new NetworkVariable<bool>(false);
        public int DisguiseModel => disguise.Value;
        public bool DisguiseUsed => disguiseUsed.Value;
        /// <summary>Kılık değişti (tüm makinelerde): yeni model sırası, -1 = kendi modeline dön.</summary>
        public event Action<int> DisguiseChanged;
        void OnDisguiseValueChanged(int previous, int next)
        {
            DisguiseChanged?.Invoke(next);   // CharacterVisual yeni modeli kurar
            if (hiddenFromLocal)
            {
                // gizliyken (saklama fazında rakip / ölü) yeni model de hemen gizlensin, bir kare bile görünmesin
                hiddenRenderers.Clear();
                foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                    if (r != null && r.enabled) { r.enabled = false; hiddenRenderers.Add(r); }
            }
        }

        /// <summary>Bu makinedeki oyuncu şu an kılık değiştirebilir mi?</summary>
        public bool CanDisguise
        {
            get
            {
                var gm = GameManager.Instance;
                bool phase = gm != null && gm.Phase == GamePhase.Search;   // saklama fazında kılık değiştirilemez
                return phase && !disguiseUsed.Value && !IsDead && !LocalMatchFlow.IsChoosingZone;
            }
        }

        /// <summary>Oyuncu: kılık değiştir (G). Şu anki model ve model sayısı istemciden gelir; host farklı bir model seçer.</summary>
        [Rpc(SendTo.Server)]
        public void RequestDisguiseRpc(int currentModel, int modelCount)
        {
            if (!CanDisguise || modelCount < 2) return;
            int pick = UnityEngine.Random.Range(0, modelCount - 1);
            if (pick >= currentModel) pick++;   // şu ankinden farklı
            disguise.Value = pick;
            disguiseUsed.Value = true;
            if (GameManager.Instance != null) GameManager.Instance.ServerGuardsForget(this);
            Telemetry.Event("disguise", this, transform.position, $"model={pick}");
            NotifyOwner("Kılık değiştirdin. Yeni hakkı köşe satıcısından alabilirsin.");
        }

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            agent = GetComponent<NavMeshAgent>();
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            team.OnValueChanged += OnTeamValueChanged;
            disguise.OnValueChanged += OnDisguiseValueChanged;
            baseModel.OnValueChanged += OnBaseModelValueChanged;
            if (IsServer) ServerPickBaseModel();
            if (IsServer && !isBot && GameManager.Instance != null)
            {
                GameManager.Instance.AssignTeam(this);
                GameManager.Instance.ServerResendTeamSpots();   // maç sırasında katılana da takımının tezgâhları
            }
            if (IsLocal)
            {
                string n = LocalNameSetting.Trim();
                if (n.Length > 0) playerName.Value = new FixedString32Bytes(Truncate(n, 20));
                Local = this;
                LocalSpawned?.Invoke(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            team.OnValueChanged -= OnTeamValueChanged;
            disguise.OnValueChanged -= OnDisguiseValueChanged;
            baseModel.OnValueChanged -= OnBaseModelValueChanged;
            if (Local == this) Local = null;
        }

        void OnTeamValueChanged(TeamId previous, TeamId next)
        {
            TeamChanged?.Invoke(next);
            if (IsServer && !isBot && GameManager.Instance != null) GameManager.Instance.ServerResendTeamSpots();   // yeni takımın tezgâhları
        }

        public void ServerSetTeam(TeamId newTeam, int slot)
        {
            if (!IsServer) return;
            team.Value = newTeam;
            teamSlot.Value = slot;
        }

        void Update()
        {
            ServerUpdateDeath();
            // G: kılık değiştir (sadece bu makinenin oyuncusu, imleç oyundayken)
            if (IsLocal && Cursor.lockState == CursorLockMode.Locked && Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame && CanDisguise)
            {
                var vis = GetComponent<CharacterVisual>();
                if (vis != null && vis.ModelCount > 1) RequestDisguiseRpc(vis.ModelIndex, vis.ModelCount);
            }
            // Saklama fazında rakip takım oyuncuları birbirini görmez (sadece görüntü); ölüyken kimse görmez.
            GameManager gm = GameManager.Instance;
            PlayerIdentity local = Local;
            bool hide = (gm != null && gm.Phase == GamePhase.Hide && local != null && local != this && local.Team != Team) || IsDead;
            if (hide == hiddenFromLocal) return;
            hiddenFromLocal = hide;
            // görünmeyen oyuncuya çarpılmasın: bu makinedeki oyuncu ile arasındaki çarpışma kapanır (görününce açılır)
            SetGhostFrom(local, hide);
            if (hide)
            {
                // model sonradan eklenir (CharacterVisual); sadece o an açık olanları gizle ve hatırla,
                // böylece başka bileşenin kapattığı (ör. yer tutucu kapsül) geri açılmaz
                hiddenRenderers.Clear();
                foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                    if (r != null && r.enabled) { r.enabled = false; hiddenRenderers.Add(r); }
            }
            else
            {
                foreach (Renderer r in hiddenRenderers)
                    if (r != null) r.enabled = true;
                hiddenRenderers.Clear();
            }
        }

        PlayerIdentity ghostFrom;   // çarpışmasını kapattığımız yerel oyuncu

        void SetGhostFrom(PlayerIdentity local, bool ghost)
        {
            // önce eski eşleşmeyi geri aç
            if (ghostFrom != null && (!ghost || ghostFrom != local)) IgnoreAll(ghostFrom, false);
            ghostFrom = null;
            if (ghost && local != null && local != this)
            {
                IgnoreAll(local, true);
                ghostFrom = local;
            }
        }

        void IgnoreAll(PlayerIdentity other, bool ignore)
        {
            if (other == null) return;
            var mine = GetComponentsInChildren<Collider>(true);
            var theirs = other.GetComponentsInChildren<Collider>(true);
            foreach (var a in mine)
                foreach (var b in theirs)
                    if (a != null && b != null && !a.isTrigger && !b.isTrigger) Physics.IgnoreCollision(a, b, ignore);
        }

        /// <summary>Host: açık bir bölgede rastgele yeniden doğur.</summary>
        public void ServerRespawn()
        {
            if (!IsServer) return;
            if (!SpawnUtil.TryRandomSearchSpawn(out Vector3 pos, out Quaternion rot)) return;
            if (isBot)
            {
                if (agent != null && agent.enabled) agent.Warp(pos);
                else transform.SetPositionAndRotation(pos, rot);
            }
            else
            {
                TeleportOwnerRpc(pos, rot);
            }
            Revolver gun = GetComponent<Revolver>();
            if (gun != null) gun.ServerOnRespawned();
        }

        /// <summary>Bu makinedeki oyuncu zıpladı: animasyon burada hemen, diğerlerinde ağ olayıyla oynar.</summary>
        public void LocalJump()
        {
            var vis = GetComponent<CharacterVisual>();
            if (vis != null) vis.PlayJump();
            if (IsSpawned) JumpRpc();
        }

        [Rpc(SendTo.NotMe)]
        void JumpRpc()
        {
            if (IsDead) return;
            var vis = GetComponent<CharacterVisual>();
            if (vis != null) vis.PlayJump();
        }

        /// <summary>Host: oyuncuyu verilen noktaya koyar (bot: NavMeshAgent ile).</summary>
        public void ServerTeleport(Vector3 position, Quaternion rotation)
        {
            if (!IsServer) return;
            if (isBot)
            {
                if (agent != null && agent.enabled) agent.Warp(position);
                else transform.SetPositionAndRotation(position, rotation);
            }
            else TeleportOwnerRpc(position, rotation);
        }

        [Rpc(SendTo.Owner)]
        void TeleportOwnerRpc(Vector3 position, Quaternion rotation)
        {
            if (controller != null) controller.Teleport(position, rotation);
        }

        /// <summary>Host: oyuncunun kendi ekranına bilgi gönder.</summary>
        public void NotifyOwner(string text)
        {
            if (IsServer && !isBot) NoticeRpc(text);
        }

        [Rpc(SendTo.Owner)]
        void NoticeRpc(string text) => Notice?.Invoke(text);

        /// <summary>Oyuncu: takım değiştirme isteği (lobide/test için).</summary>
        [Rpc(SendTo.Server)]
        public void RequestTeamSwapRpc()
        {
            if (GameManager.Instance != null) GameManager.Instance.SwapTeam(this);
        }

        static string Truncate(string s, int max) => s.Length <= max ? s : s.Substring(0, max);

        public static PlayerIdentity ForClient(ulong clientId) =>
            All.Find(p => p != null && !p.IsBot && p.OwnerClientId == clientId);
    }

    public static class SpawnUtil
    {
        /// <summary>Kullanılabilir (açık, kapanma uyarısı olmayan) bir bölgedeki rastgele arama doğma noktası.</summary>
        static NavMeshPath outerPath;
        static readonly List<Vector3> outerRefs = new List<Vector3>();

        /// <summary>
        /// Noktadan Dış bölgedeki (hiç kapanmaz) referans noktalarından birine tam NavMesh yolu var mı?
        /// Kepenkler NavMesh'i kestiği için kapanmış bölge / kepenk arkası buradan ayırt edilir.
        /// </summary>
        public static bool ReachesOuter(Vector3 position)
        {
            if (outerPath == null) outerPath = new NavMeshPath();
            if (outerRefs.Count == 0)
            {
                // Dış bölge doğma noktalarından birbirinden uzak 4 tanesi
                var outer = new List<Vector3>();
                foreach (SpawnPoint sp in SpawnPoint.All)
                    if (sp != null && sp.kind == SpawnKind.Search && sp.zone == ZoneId.Outer) outer.Add(sp.transform.position);
                if (outer.Count == 0) return true;
                outerRefs.Add(outer[0]);
                while (outerRefs.Count < Mathf.Min(4, outer.Count))
                {
                    Vector3 best = outer[0]; float bd = -1f;
                    foreach (var c in outer)
                    {
                        float d = float.MaxValue;
                        foreach (var r in outerRefs) d = Mathf.Min(d, (r - c).sqrMagnitude);
                        if (d > bd) { bd = d; best = c; }
                    }
                    outerRefs.Add(best);
                }
            }
            if (!NavMesh.SamplePosition(position, out NavMeshHit from, 2.5f, NavMesh.AllAreas)) return false;
            foreach (var r in outerRefs)
            {
                if (!NavMesh.SamplePosition(r, out NavMeshHit to, 2.5f, NavMesh.AllAreas)) continue;
                if (NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, outerPath) && outerPath.status == NavMeshPathStatus.PathComplete)
                    return true;
            }
            return false;
        }

        public static bool TryRandomSearchSpawn(out Vector3 position, out Quaternion rotation)
        {
            ZoneManager zones = UnityEngine.Object.FindAnyObjectByType<ZoneManager>();
            var options = new List<SpawnPoint>();
            foreach (SpawnPoint sp in SpawnPoint.All)
            {
                if (sp.kind != SpawnKind.Search || (zones != null && !zones.IsUsable(sp.zone))) continue;
                // noktanın gerçek bölgesi de açık olmalı ve Dış bölgeye yürüyerek ulaşılabilmeli (kepenk arkası değil)
                ZoneId? real = zones != null ? zones.GetZoneAt(sp.transform.position) : null;
                if (real.HasValue && !zones.IsUsable(real.Value)) continue;
                if (!ReachesOuter(sp.transform.position)) continue;
                options.Add(sp);
            }
            if (options.Count == 0)   // hiçbiri uymadıysa en azından Dış bölge
                foreach (SpawnPoint sp in SpawnPoint.All)
                    if (sp.kind == SpawnKind.Search && sp.zone == ZoneId.Outer) options.Add(sp);

            position = default;
            rotation = Quaternion.identity;
            if (options.Count == 0) return false;
            Transform t = options[UnityEngine.Random.Range(0, options.Count)].transform;
            position = t.position;
            rotation = t.rotation;
            return true;
        }
    }
}
