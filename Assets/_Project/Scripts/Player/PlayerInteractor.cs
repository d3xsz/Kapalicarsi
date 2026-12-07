using UnityEngine;
using UnityEngine.InputSystem;

namespace GrandBazaar
{
    /// <summary>
    /// Arama fazında oyuncunun önündeki tezgâhı (ya da durmuş para arabasını) bulur. Etkileşim süreli: E ile başlar, çubuk
    /// dolar (tezgâh 2,5 sn, araba 4 sn), dolunca istek host'a gider. Sürerken E'ye tekrar basmak ya da uzaklaşmak iptal eder. Sonuç mesajı host'tan gelir. Arayüz: MatchHud.
    /// Sadece bu makinedeki oyuncunun karakterinde çalışır.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] float range = 2.2f;
        [SerializeField] float maxAngle = 70f;
        [SerializeField] float messageSeconds = 3f;
        [Header("Süreler (sn)")]
        [SerializeField] float searchSeconds = 2.5f;
        const float robSeconds = 4f;
        [Tooltip("İşlem sürerken dükkândan bu kadar (m) uzaklaşınca iptal.")]
        [SerializeField] float cancelDistance = 3f;

        PlayerController player;
        InputAction interact;
        float messageUntil;
        bool subscribedToMessages;

        HideSpot activeSpot;
        bool robbing;      // para arabası soyuluyor
        bool cartNear;     // durmuş araba yanında
        float elapsed, duration;

        public HideSpot Current { get; private set; }
        /// <summary>Eski düz metin ipucu (yedek).</summary>
        public string Prompt { get; private set; }
        public string Message { get; private set; }

        /// <summary>Saklama/arama sürüyor mu?</summary>
        public bool InProgress => activeSpot != null || robbing;
        public float Progress01 => InProgress ? Mathf.Clamp01(elapsed / duration) : 0f;
        public float SecondsLeft => InProgress ? Mathf.Max(0f, duration - elapsed) : 0f;
        /// <summary>Sürerken altta yazan metin ("Tezgâh aranıyor...").</summary>
        public string ProgressText { get; private set; }
        /// <summary>Yapılabilecek eylem ("Tezgâhı Ara", "Para Arabasını Soy"), yoksa null.</summary>
        public string ActionLabel { get; private set; }

        void Awake()
        {
            player = GetComponent<PlayerController>();
            interact = player.Actions.FindActionMap("Player", true).FindAction("Interact", true);
        }

        void OnDisable()
        {
            if (subscribedToMessages && GameManager.Instance != null) GameManager.Instance.LocalMessage -= Show;
            subscribedToMessages = false;
            activeSpot = null;
            robbing = false;
        }

        void Update()
        {
            if (!player.IsLocal)
            {
                Current = null;
                Prompt = ActionLabel = null;
                activeSpot = null;
                robbing = false;
                return;
            }
            if (!subscribedToMessages && GameManager.Instance != null)
            {
                GameManager.Instance.LocalMessage += Show;
                subscribedToMessages = true;
            }

            GameManager gmNow = GameManager.Instance;
            bool search = gmNow != null && gmNow.Phase == GamePhase.Search;
            cartNear = search && gmNow.Cart == GameManager.CartPhase.Stopped && CartInRange(GameManager.CartRobRange);
            Current = search && !cartNear ? FindSpot() : null;
            BuildPrompt();
            if (Message != null && Time.time > messageUntil) Message = null;

            bool pressed = interact.WasPressedThisFrame() && Cursor.lockState == CursorLockMode.Locked;
            if (InProgress) TickProgress(pressed);
            else if (pressed) TryStart();
        }

        bool CartInRange(float dist) =>
            MoneyCart.Instance != null && MoneyCart.Instance.TryGetPosition(out Vector3 p) && Vector3.Distance(Flat(transform.position), Flat(p)) <= dist;

        void TryStart()
        {
            if (player.Identity != null && player.Identity.IsDead) return;
            if (cartNear)
            {
                robbing = true;
                Begin(robSeconds, "Para arabası soyuluyor...");
            }
            else if (Current != null)
            {
                activeSpot = Current;
                Begin(searchSeconds, "Tezgâh aranıyor...");
            }
        }

        /// <summary>Test: verilen tezgâhta süreli aramayı başlatır (E'ye basılmış gibi).</summary>
        public void DebugStart(HideSpot spot)
        {
            Current = spot;
            TryStart();
        }

        void Begin(float seconds, string text)
        {
            duration = Mathf.Max(0.1f, seconds);
            elapsed = 0f;
            ProgressText = text;
        }

        void TickProgress(bool pressed)
        {
            GameManager gm = GameManager.Instance;
            if (pressed) { Cancel("İptal edildi."); return; }
            if (gm == null || gm.Phase != GamePhase.Search || (player.Identity != null && player.Identity.IsDead)) { Cancel(null); return; }
            if (robbing)
            {
                if (gm.Cart != GameManager.CartPhase.Stopped) { Cancel("Araba çoktan soyulmuş."); return; }
                if (!CartInRange(GameManager.CartRobRange + 0.8f)) { Cancel("Arabadan uzaklaştın, iptal edildi."); return; }
            }
            else
            {
                if (activeSpot == null || activeSpot.IsClosed) { Cancel("Dükkân kapandı."); return; }
                if (Vector3.Distance(Flat(transform.position), Flat(NpcAgent.StandPoint(activeSpot))) > cancelDistance)
                {
                    Cancel("Tezgâhtan uzaklaştın, iptal edildi.");
                    return;
                }
            }
            elapsed += Time.deltaTime;
            if (elapsed < duration) return;

            HideSpot spot = activeSpot;
            bool rob = robbing;
            activeSpot = null;
            robbing = false;
            if (rob) gm.RequestRobCart();
            else gm.RequestSearch(spot);
        }

        void Cancel(string why)
        {
            activeSpot = null;
            robbing = false;
            if (why != null) Show(why);
        }

        HideSpot FindSpot()
        {
            HideSpot best = null;
            float bestDist = range;
            Vector3 me = Flat(transform.position);
            foreach (HideSpot spot in HideSpot.All)
            {
                if (spot == null || spot.IsClosed || !spot.HasCounter) continue;
                float d = Vector3.Distance(me, Flat(NpcAgent.StandPoint(spot)));
                if (d > bestDist) continue;
                Vector3 toShop = Flat(spot.transform.position) - me;
                if (toShop.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, toShop) > maxAngle) continue;
                best = spot;
                bestDist = d;
            }
            return best;
        }

        void BuildPrompt()
        {
            ActionLabel = cartNear ? "Para Arabasını Soy" : Current != null ? "Tezgâhı Ara" : null;
            Prompt = ActionLabel != null ? $"[E] {ActionLabel}" : null;
        }

        public void Show(string text)
        {
            Message = text;
            messageUntil = Time.time + messageSeconds;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public static string ZoneLabel(ZoneId zone) => GameManager.Label(zone);
    }
}
