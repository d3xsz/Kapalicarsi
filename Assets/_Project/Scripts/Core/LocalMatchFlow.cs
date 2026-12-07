using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GrandBazaar
{
    /// <summary>
    /// Bu makinedeki oyuncuyu maç akışına bağlar (her makinede çalışır, sadece kendi oyuncusunu yönetir):
    /// - Oyuncu doğunca kamera ona bağlanır.
    /// - Lobide ve saklama fazı başında oyuncu Cevahir Bedesteni'ndeki takım başlangıç noktasına gelir. Saklama fazında
    ///   yürünmez: harita açılır, tezgâhlara tıklanarak para saklanır (MapUI.Hide).
    /// - Saklama fazı bitince (arama başında) oyuncu yerinde durur ve doğacağı bölgeyi seçer: 1 İç, 2 Orta, 3 Dış
    ///   (tuş ya da ekrandaki düğme). Süre dolarsa son seçili bölge kullanılır (saklama fazında da 1/2/3 ile önceden seçilebilir).
    /// - Seçilen bölgedeki rastgele bir doğma noktasına gelir. Kapanmış/kapanan bölge seçilemez.
    /// Test kısayolları: F5 sonraki faz (sadece host), F6 takım değiştir.
    /// </summary>
    public class LocalMatchFlow : MonoBehaviour
    {
        [SerializeField] GameManager gameManager;
        [SerializeField] ThirdPersonCamera playerCamera;
        [SerializeField] ZoneId chosenZone = ZoneId.Middle;
        [Tooltip("Arama başında bölge seçimi için süre (sn).")]
        [SerializeField] float chooseSeconds = 10f;

        float chooseUntil;
        static LocalMatchFlow instance;

        /// <summary>Bu makinedeki oyuncu şu an doğacağı bölgeyi seçiyor mu?</summary>
        public static bool IsChoosingZone => instance != null && (instance.choosing || instance.waiting);
        /// <summary>Saklama fazı: imleç serbest, harita ekranı açık, oyuncu yerinde durur.</summary>
        public static bool IsHidingOnMap => GameManager.Instance != null && GameManager.Instance.IsSpawned && GameManager.Instance.Phase == GamePhase.Hide;
        public bool Choosing => choosing;
        /// <summary>Bölge seçildi, diğer oyuncular bekleniyor (herkes aynı anda doğar).</summary>
        public bool Waiting => waiting;
        bool waiting;
        public float ChooseSecondsLeft => Mathf.Max(0f, chooseUntil - Time.time);
        bool choosing;

        PlayerIdentity subscribedIdentity;

        public ZoneId ChosenZone => chosenZone;

        /// <summary>Bu makinedeki oyuncunun karakteri (henüz doğmadıysa null).</summary>
        public PlayerController Player => PlayerIdentity.Local != null ? PlayerIdentity.Local.GetComponent<PlayerController>() : null;

        void Awake()
        {
            instance = this;
            if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
            if (playerCamera == null && Camera.main != null) playerCamera = Camera.main.GetComponent<ThirdPersonCamera>();
            PlayerIdentity.LocalSpawned += OnLocalSpawned;
            if (gameManager != null) gameManager.PhaseChanged += OnPhaseChanged;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            PlayerIdentity.LocalSpawned -= OnLocalSpawned;
            if (gameManager != null) gameManager.PhaseChanged -= OnPhaseChanged;
            if (subscribedIdentity != null) subscribedIdentity.TeamChanged -= OnTeamChanged;
        }

        void OnLocalSpawned(PlayerIdentity me)
        {
            if (playerCamera != null) playerCamera.Target = me.transform;
            if (subscribedIdentity != null) subscribedIdentity.TeamChanged -= OnTeamChanged;
            subscribedIdentity = me;
            me.TeamChanged += OnTeamChanged;

            GamePhase phase = gameManager != null ? gameManager.Phase : GamePhase.Lobby;
            if (phase == GamePhase.Search) BeginZoneChoice();
            else
            {
                MoveToHideStart();
                if (phase == GamePhase.Hide && Player != null) Player.Frozen = true;
            }
        }

        void OnTeamChanged(TeamId team)
        {
            // Lobide ya da saklama fazında takım değişince doğru başlangıç noktasına geç.
            GamePhase phase = gameManager != null ? gameManager.Phase : GamePhase.Lobby;
            if (phase == GamePhase.Lobby || phase == GamePhase.Hide || phase == GamePhase.End) MoveToHideStart();
        }

        void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (gameManager != null && gameManager.Phase == GamePhase.Hide)
            {
                if (kb.digit1Key.wasPressedThisFrame) chosenZone = ZoneId.Inner;
                if (kb.digit2Key.wasPressedThisFrame) chosenZone = ZoneId.Middle;
                if (kb.digit3Key.wasPressedThisFrame) chosenZone = ZoneId.Outer;
            }
            if (waiting)
            {
                if (gameManager == null || gameManager.Phase != GamePhase.Search) EndZoneChoice();
                else if (gameManager.Deployed)
                {
                    // host herkesi yerleştirdi: serbest bırak (ışınlanma host'tan gelir)
                    waiting = false;
                    if (Player != null) Player.Frozen = false;
                    if (playerCamera != null) playerCamera.SnapBehindTarget();
                }
                else if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Rechoose(ZoneId.Inner);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Rechoose(ZoneId.Middle);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Rechoose(ZoneId.Outer);
            }
            if (choosing)
            {
                if (gameManager == null || gameManager.Phase != GamePhase.Search) EndZoneChoice();
                else if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) ChooseZone(ZoneId.Inner);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) ChooseZone(ZoneId.Middle);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) ChooseZone(ZoneId.Outer);
                else if (Time.time >= chooseUntil) ChooseZone(CanChoose(chosenZone) ? chosenZone : FirstUsableZone());
            }

            if (kb.f5Key.wasPressedThisFrame && gameManager != null) gameManager.DebugSkipPhase();   // sadece host'ta etkili
            if (kb.f6Key.wasPressedThisFrame && PlayerIdentity.Local != null) PlayerIdentity.Local.RequestTeamSwapRpc();
        }

        void OnPhaseChanged(GamePhase phase)
        {
            if (PlayerIdentity.Local == null) return;
            if (phase == GamePhase.Hide)
            {
                EndZoneChoice();
                MoveToHideStart();
                if (Player != null) Player.Frozen = true;   // saklama haritadan yapılır
            }
            else if (phase == GamePhase.Search) BeginZoneChoice();
            else EndZoneChoice();
        }

        // ---------- Arama başında bölge seçimi ----------

        void BeginZoneChoice()
        {
            choosing = true;
            bool autotest = System.Environment.CommandLine.Contains("-gbAutotest");
            bool choiceShot = System.Environment.CommandLine.Contains("-gbChoiceShot");
            chooseUntil = Time.time + (choiceShot ? 2f : autotest ? 0.5f : chooseSeconds);
            if (Player != null) Player.Frozen = true;
        }

        void EndZoneChoice()
        {
            choosing = false;
            waiting = false;
            if (Player != null) Player.Frozen = false;
        }

        public bool CanChoose(ZoneId zone)
        {
            ZoneManager zones = gameManager != null ? gameManager.Zones : null;
            return zones == null || zones.IsUsable(zone);
        }

        ZoneId FirstUsableZone()
        {
            foreach (ZoneId z in new[] { ZoneId.Outer, ZoneId.Middle, ZoneId.Inner })
                if (CanChoose(z)) return z;
            return ZoneId.Outer;
        }

        /// <summary>
        /// Bölge seçildi (tuş, düğme ya da süre doldu): host'a bildirilir, oyuncu donmuş bekler.
        /// Herkes seçince host hepsini aynı anda yerleştirir (geç katılan hemen yerleşir).
        /// </summary>
        public bool ChooseZone(ZoneId zone)
        {
            if (waiting) return Rechoose(zone);
            if (!choosing || !CanChoose(zone)) return false;
            chosenZone = zone;
            choosing = false;
            waiting = true;
            if (Player != null) Player.Frozen = true;
            if (gameManager != null) gameManager.ChooseSpawnZone(zone);
            else MoveToSearchSpawn();
            Debug.Log($"[LocalMatchFlow] Doğuş bölgesi seçildi: {zone}");
            return true;
        }

        /// <summary>Beklerken fikrini değiştirmek: yeni bölge host'a gider.</summary>
        bool Rechoose(ZoneId zone)
        {
            if (!waiting || !CanChoose(zone) || zone == chosenZone) return false;
            chosenZone = zone;
            if (gameManager != null) gameManager.ChooseSpawnZone(zone);
            return true;
        }

        void MoveToHideStart()
        {
            PlayerIdentity me = PlayerIdentity.Local;
            if (me == null) return;
            var spots = new List<SpawnPoint>();
            foreach (SpawnPoint sp in SpawnPoint.All)
                if (sp.kind == SpawnKind.HideStart && sp.team == me.Team) spots.Add(sp);
            if (spots.Count == 0)
            {
                Debug.LogWarning("[LocalMatchFlow] Takım için bedesten başlangıç noktası bulunamadı.");
                return;
            }
            spots.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            Place(spots[Mathf.Abs(me.TeamSlot) % spots.Count].transform);
        }

        void MoveToSearchSpawn()
        {
            ZoneManager zones = gameManager != null ? gameManager.Zones : FindAnyObjectByType<ZoneManager>();
            ZoneId zone = chosenZone;
            if (zones != null && !zones.IsUsable(zone)) zone = ZoneId.Outer;

            var options = new List<SpawnPoint>();
            foreach (SpawnPoint sp in SpawnPoint.All)
                if (sp.kind == SpawnKind.Search && sp.zone == zone) options.Add(sp);
            if (options.Count == 0)
            {
                Debug.LogWarning($"[LocalMatchFlow] {zone} bölgede arama doğma noktası yok.");
                return;
            }
            Place(options[Random.Range(0, options.Count)].transform);
        }

        void Place(Transform spawn)
        {
            PlayerController controller = Player;
            if (controller == null) return;
            controller.Teleport(spawn.position, spawn.rotation);
            if (playerCamera != null) playerCamera.SnapBehindTarget();
        }
    }
}
