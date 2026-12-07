using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>Köşe satıcılarının sattıkları (sıra = satın alma tuşu).</summary>
    public enum GadgetId { Tracker, Vest, Disguise, Ammo, Trap }

    /// <summary>
    /// GameManager ekleri: para ekonomisi (hepsi host yetkili).
    /// - Köşe satıcıları: bulunan parayla cihaz alınır. Verici, kullanılınca rakiplerin yerini takıma kısa süre gösterir.
    /// - Para arabası: sabit rotada iki güvenlikle gezer. Güvenlikler vurulunca olduğu yerde durur, soyan parayı alır.
    /// </summary>
    public partial class GameManager
    {
        // ================================================================== Fiyatlar (öneri, playtest'te ayarlanır)

        /// <summary>Tezgâhta bulunan bir para kesesi (₺).</summary>
        public const int StashMoney = 100;
        /// <summary>Para arabası soygunu (₺).</summary>
        public const int CartMoney = 300;
        /// <summary>Vericinin rakipleri gösterme süresi (sn).</summary>
        public const float TrackerSeconds = 5f;
        public const int AmmoPackSize = 4;

        public static int Price(GadgetId g)
        {
            switch (g)
            {
                case GadgetId.Tracker: return 100;
                case GadgetId.Vest: return 150;
                case GadgetId.Disguise: return 100;
                case GadgetId.Trap: return 100;
                default: return 50;
            }
        }

        public static string GadgetName(GadgetId g)
        {
            switch (g)
            {
                case GadgetId.Tracker: return "Verici";
                case GadgetId.Vest: return "Çelik yelek";
                case GadgetId.Disguise: return "Yeni kılık";
                case GadgetId.Trap: return "Tuzaklı kese";
                default: return "Mermi";
            }
        }

        public static string GadgetInfo(GadgetId g)
        {
            switch (g)
            {
                case GadgetId.Tracker: return $"Q ile aç: rakiplerin yeri {TrackerSeconds:0} sn takımına görünür";
                case GadgetId.Vest: return "Seni vuran ilk kurşunu durdurur";
                case GadgetId.Disguise: return "Kılık değiştirme hakkın (G) yenilenir";
                case GadgetId.Trap: return $"T ile tezgâha bırak: arayan rakip {TrapSeconds:0} sn görünür";
                default: return $"+{AmmoPackSize} mermi";
            }
        }

        // ================================================================== Takım kasası
        // Para takımındır: kim bulursa bulsun kasaya girer, takımdan herkes satıcıda harcayabilir.

        readonly NetworkVariable<int> moneyA = new NetworkVariable<int>(0);
        readonly NetworkVariable<int> moneyB = new NetworkVariable<int>(0);

        public int TeamMoney(TeamId team) => (team == TeamId.A ? moneyA : moneyB).Value;

        public void ServerAddTeamMoney(TeamId team, int amount)
        {
            if (!IsServer) return;
            var v = team == TeamId.A ? moneyA : moneyB;
            v.Value = Mathf.Max(0, v.Value + amount);
        }

        void ServerResetMoney() { moneyA.Value = 0; moneyB.Value = 0; }

        // ================================================================== Satın alma

        /// <summary>Bu makinedeki oyuncu: satıcıdan alır.</summary>
        public void RequestBuy(int sellerId, GadgetId gadget)
        {
            if (IsSpawned) RequestBuyRpc(sellerId, (int)gadget);
        }

        /// <summary>Bu makinede: satın alma sonucu (başarılı mı, mesaj).</summary>
        public event Action<bool, string> BuyResult;

        [Rpc(SendTo.SpecifiedInParams)]
        void BuyResultRpc(bool ok, string text, RpcParams rpcParams = default) => BuyResult?.Invoke(ok, text);

        [Rpc(SendTo.Server)]
        void RequestBuyRpc(int sellerId, int gadgetIndex, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            bool ok = ServerTryBuy(PlayerIdentity.ForClient(sender), SellerSpot.ById(sellerId), gadgetIndex, out string msg);
            if (msg != null) BuyResultRpc(ok, msg, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        bool ServerTryBuy(PlayerIdentity p, SellerSpot seller, int gadgetIndex, out string msg)
        {
            msg = null;
            if (p == null || seller == null || p.IsDead || Phase != GamePhase.Search || !deployed.Value) return false;
            if (!Enum.IsDefined(typeof(GadgetId), gadgetIndex)) return false;
            if (FlatDistance(p.transform.position, seller.transform.position) > SellerSpot.TalkRange + 1.5f) { msg = "Satıcıdan uzaklaştın."; return false; }
            var g = (GadgetId)gadgetIndex;
            int price = Price(g);
            if (TeamMoney(p.Team) < price) { msg = $"Kasa yetmiyor: {price} ₺ lazım."; return false; }
            Revolver gun = p.GetComponent<Revolver>();
            if (g == GadgetId.Vest && p.HasVest) { msg = "Üstünde zaten yelek var."; return false; }
            if (g == GadgetId.Disguise && !p.DisguiseUsed) { msg = "Kılık hakkın duruyor, önce onu kullan (G)."; return false; }
            if (g == GadgetId.Ammo && (gun == null || gun.ServerAddAmmo(AmmoPackSize) <= 0)) { msg = "Mermin dolu."; return false; }
            if (g == GadgetId.Tracker) p.ServerAddTracker(1);
            else if (g == GadgetId.Vest) p.ServerSetVest(true);
            else if (g == GadgetId.Disguise) p.ServerRenewDisguise();
            else if (g == GadgetId.Trap) p.ServerAddTrap(1);
            ServerAddTeamMoney(p.Team, -price);
            ServerTeamNotice(p, $"{p.DisplayName} {GadgetName(g).ToLower(Tr)} aldı. Kasa: {TeamMoney(p.Team)} ₺");
            msg = $"{GadgetName(g)} alındı.";
            Telemetry.Event("buy", p, seller.transform.position, $"gadget={g};price={price};left={TeamMoney(p.Team)}");
            return true;
        }

        /// <summary>Host: takım arkadaşlarına küçük bildirim (kendisi hariç).</summary>
        static void ServerTeamNotice(PlayerIdentity from, string text)
        {
            foreach (PlayerIdentity q in PlayerIdentity.All)
                if (q != null && q != from && !q.IsBot && q.IsSpawned && q.Team == from.Team) q.NotifyOwner(text);
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // ================================================================== Verici: rakiplerin yeri

        float revealUntil;
        /// <summary>Bu makinedeki oyuncunun takımı şu an rakiplerin yerini görüyor mu?</summary>
        public bool RevealActive => IsSpawned && Phase == GamePhase.Search && Time.time < revealUntil;
        public float RevealSecondsLeft => RevealActive ? revealUntil - Time.time : 0f;

        /// <summary>Bu makinedeki oyuncu: vericiyi kullanır.</summary>
        public void RequestTracker()
        {
            if (IsSpawned) RequestTrackerRpc();
        }

        [Rpc(SendTo.Server)]
        void RequestTrackerRpc(RpcParams rpcParams = default)
        {
            PlayerIdentity p = PlayerIdentity.ForClient(rpcParams.Receive.SenderClientId);
            if (p == null || p.IsDead || Phase != GamePhase.Search || !deployed.Value || p.Trackers <= 0) return;
            p.ServerAddTracker(-1);
            var ids = new List<ulong>();
            foreach (PlayerIdentity q in PlayerIdentity.All)
                if (q != null && !q.IsBot && q.IsSpawned && q.Team == p.Team && !ids.Contains(q.OwnerClientId)) ids.Add(q.OwnerClientId);
            RevealRpc(TrackerSeconds, RpcTarget.Group(ids, RpcTargetUse.Temp));
            ServerTeamEvent(p.Team, EventGood, "Verici açıldı", $"Rakiplerin yeri {TrackerSeconds:0} sn görünüyor.");
            ServerTeamEvent(p.Team.Other(), EventBad, "Yeriniz açığa çıktı!", $"Rakip verici kullandı: {TrackerSeconds:0} sn görünüyorsunuz.");
            Telemetry.Event("tracker", p, p.transform.position, "");
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void RevealRpc(float seconds, RpcParams rpcParams = default) => revealUntil = Time.time + seconds;

        // ================================================================== Para arabası

        public enum CartPhase : byte { None, Moving, Stopped, Robbed }

        const float CartFirstDelay = 30f;      // yerleşmeden sonra ilk araba
        const float CartRespawnDelay = 70f;    // soyulduktan sonra yenisi
        const float CartRobbedStay = 12f;      // boş arabanın yerde kalma süresi
        public const float CartSpeed = 1.15f;  // m/sn (yürüyüş temposu)
        public const float CartRobRange = 2.6f;

        // Konum ağdan akmaz: rota herkeste aynı, yer = başlangıç + hız × geçen sunucu süresi.
        readonly NetworkVariable<CartPhase> cartPhase = new NetworkVariable<CartPhase>(CartPhase.None);
        readonly NetworkVariable<float> cartDistance = new NetworkVariable<float>(0f);
        readonly NetworkVariable<double> cartSince = new NetworkVariable<double>(0);
        double cartNextAt = -1;

        public CartPhase Cart => IsSpawned ? cartPhase.Value : CartPhase.None;
        /// <summary>Arabanın rota üzerindeki yeri (m).</summary>
        public float CartDistanceNow => Cart == CartPhase.Moving && !cartHalted.Value
            ? cartDistance.Value + CartSpeed * Mathf.Max(0f, (float)(NetworkManager.ServerTime.Time - cartSince.Value))
            : cartDistance.Value;

        void ServerResetCart()
        {
            cartPhase.Value = CartPhase.None;
            ServerResetGuards(0);
            cartNextAt = -1;
        }

        void ServerTickCart()
        {
            MoneyCart cart = MoneyCart.Instance;
            if (cart == null || !cart.HasRoute || Phase != GamePhase.Search || !deployed.Value) return;
            double now = NetworkManager.ServerTime.Time;
            if (cartPhase.Value == CartPhase.None)
            {
                if (cartNextAt < 0) cartNextAt = now + CartFirstDelay;
                if (now >= cartNextAt) ServerStartCart(UnityEngine.Random.Range(0f, cart.RouteLength));
            }
            else if (cartPhase.Value == CartPhase.Moving) ServerTickGuards(cart);
            else if (cartPhase.Value == CartPhase.Robbed && now >= cartNextAt)
            {
                cartPhase.Value = CartPhase.None;
                cartNextAt = now + CartRespawnDelay;
            }
        }

        /// <summary>Host: arabayı rotanın verilen yerinden (m) yola çıkarır.</summary>
        public void ServerStartCart(float distance)
        {
            if (!IsServer) return;
            cartDistance.Value = distance;
            cartSince.Value = NetworkManager.ServerTime.Time;
            ServerResetGuards(GuardMaxHp);
            cartPhase.Value = CartPhase.Moving;
            ServerCartNews("Para arabası yola çıktı", "Haritada işaretli. Güvenlikler silah görürse ateş eder.");
            Telemetry.Event("cart_start", null, null, $"dist={distance:0}");
        }

        void ServerCartNews(string title, string sub)
        {
            foreach (TeamId t in new[] { TeamId.A, TeamId.B }) ServerTeamEvent(t, EventInfo, title, sub);
        }

        /// <summary>Host: arabanın bir güvenliği vuruldu. Vuruş geçerliyse true.</summary>
        public bool ServerShootGuard(int index, PlayerIdentity shooter)
        {
            if (!IsServer || cartPhase.Value != CartPhase.Moving || index < 0 || index > 1 || !CartGuardAlive(index)) return false;
            SetGuardHp(index, CartGuardHp(index) - 1);
            Telemetry.Event("cart_guard", shooter, shooter != null ? shooter.transform.position : (Vector3?)null, $"guard={index};hp={CartGuardHp(index)}");
            if (!CartGuardAlive(index) && MoneyCart.Instance != null)
            {
                MoneyCart.Instance.GuardPose(index, CartDistanceNow, out Vector3 at, out Quaternion look);
                Vector3 push = shooter != null ? at - shooter.transform.position : look * Vector3.back;
                push.y = 0f;
                GuardFellRpc(index, push.normalized);
            }
            if (guardHp.Value != 0) { ServerProvokeGuards(shooter); return true; }
            cartDistance.Value = CartDistanceNow;   // olduğu yerde kalır
            ServerResetGuards(0);
            cartPhase.Value = CartPhase.Stopped;
            ServerCartNews("Para arabası durdu", "Güvenliksiz kaldı: ilk soyan parayı alır.");
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void GuardFellRpc(int index, Vector3 push)
        {
            if (MoneyCart.Instance != null) MoneyCart.Instance.DropGuard(index, push);
        }

        /// <summary>Bu makinedeki oyuncu: durmuş arabayı soyar.</summary>
        public void RequestRobCart()
        {
            if (IsSpawned) RequestRobCartRpc();
        }

        [Rpc(SendTo.Server)]
        void RequestRobCartRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            PlayerIdentity p = PlayerIdentity.ForClient(sender);
            if (p == null || p.IsDead || Phase != GamePhase.Search || MoneyCart.Instance == null) return;
            if (cartPhase.Value != CartPhase.Stopped) { SendMessageTo(sender, "Araba çoktan soyulmuş."); return; }
            if (FlatDistance(p.transform.position, MoneyCart.Instance.Evaluate(cartDistance.Value)) > CartRobRange + 1.5f) return;
            cartPhase.Value = CartPhase.Robbed;
            cartNextAt = NetworkManager.ServerTime.Time + CartRobbedStay;
            p.ServerAddMoney(CartMoney);
            ServerMissionEvent(p, MissionId.Cart);
            SendMessageTo(sender, $"Para arabasını soydun! Kasaya +{CartMoney} ₺");
            ServerTeamEvent(p.Team, EventGood, $"{p.DisplayName} para arabasını soydu!", $"Kasaya +{CartMoney} ₺", sender);
            ServerTeamEvent(p.Team.Other(), EventBad, "Para arabası soyuldu!", "Rakip parayı aldı.");
            Telemetry.Event("cart_robbed", p, p.transform.position, $"money={CartMoney}");
        }
    }
}
