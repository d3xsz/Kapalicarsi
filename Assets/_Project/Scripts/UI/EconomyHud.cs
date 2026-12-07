using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>
    /// Para ve cihaz arayüzü (arama fazı), aynı sade dil:
    /// - Sağ altta para, verici (Q) ve yelek satırları.
    /// - Köşe satıcısının yanında "E · Satıcıyla konuş"; E ile liste açılır, 1-4 ile alınır.
    /// - Para arabasının üstünde ekran işareti (mesafe), verici açıkken rakiplerin üstünde kırmızı işaret.
    /// </summary>
    public partial class EconomyHud : MonoBehaviour
    {
        static readonly Color Cream = UiTheme.Cream, Gold = UiTheme.Gold;
        static readonly Color Red = new Color(0.9f, 0.22f, 0.2f);
        const string S = "Sade/";
        const int GadgetCount = 5;

        Canvas canvas;
        bool built;

        class Line { public RectTransform root; public Text text, icon; public Image frame; }
        Line moneyLine, trackerLine, vestLine, trapLine;
        int shownMoney = -1;
        float moneyPulseUntil;

        RectTransform prompt;
        RectTransform shop;
        Text shopMoney, shopMessage;
        readonly Text[] rowName = new Text[GadgetCount], rowInfo = new Text[GadgetCount], rowPrice = new Text[GadgetCount], rowIcon = new Text[GadgetCount], rowKey = new Text[GadgetCount];
        readonly Image[] rowFrame = new Image[GadgetCount];
        SellerSpot openSeller;
        /// <summary>Satıcı paneli açık: ortadaki altyazı (dilenci ipucu) kapanana kadar bekler.</summary>
        public static bool ShopOpen { get; private set; }
        float messageUntil;

        class WorldMark { public RectTransform root; public Image frame; public Text icon, dist; }
        WorldMark cartMark;
        readonly List<WorldMark> enemyMarks = new List<WorldMark>();
        RectTransform revealRoot;
        Text revealText;
        GameManager bound;

        static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        static Sprite Sp(string n) => UiTheme.UiSprite(S + n);

        static Image Img(Transform parent, string name, string sprite, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var i = UiTheme.Image(parent, name, sprite != null ? Sp(sprite) : UiTheme.FillSprite, color, anchor, Mid, pos, size);
            i.raycastTarget = false;
            return i;
        }

        static Text Txt(Transform parent, string name, string text, Font font, int size, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, TextAnchor align)
        {
            var t = UiTheme.Label(parent, name, text, font, size, color, anchor, pivot, pos, box, align);
            t.raycastTarget = false;
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.8f);
            sh.effectDistance = new Vector2(0f, -Mathf.Max(1.5f, size * 0.07f));
            return t;
        }

        static string Spaced(string s) => string.Join(" ", s.ToCharArray());

        void Start() { if (!built) Build(); }

        void OnDestroy() { Bind(null); ShopOpen = false; }   // odadan ayrılınca sahne yeniden yüklenir

        void Bind(GameManager gm)
        {
            if (gm == bound) return;
            if (bound != null) bound.BuyResult -= OnBuyResult;
            bound = gm;
            if (bound != null) bound.BuyResult += OnBuyResult;
        }

        // ------------------------------------------------------------------ Kurulum

        void Build()
        {
            built = true;
            canvas = UiTheme.MakeCanvas(transform, "EkonomiArayuzu", 4);

            moneyLine = MakeLine("Para", UiTheme.Icon.Banknote, 24);
            trackerLine = MakeLine("Verici", "Q", 13);
            trapLine = MakeLine("Tuzak", "T", 13);
            vestLine = MakeLine("Yelek", UiTheme.Icon.Shield, 13);

            // satıcı ipucu (dilenci ipucuyla aynı yerde ve biçimde)
            var bottom = new Vector2(0.5f, 0f);
            prompt = UiTheme.Rect(canvas.transform, "SaticiIpucu", bottom, bottom, new Vector2(0, 190), new Vector2(460, 60));
            Img(prompt, "Golge", "Golge", new Color(1, 1, 1, 0.75f), Mid, Vector2.zero, new Vector2(460, 90));
            Img(prompt, "TusZemin", "Baklava", new Color(0.08f, 0.06f, 0.05f, 0.7f), Mid, new Vector2(-145, 0), new Vector2(46, 46));
            Img(prompt, "TusCerceve", "BaklavaCerceve", Cream, Mid, new Vector2(-145, 0), new Vector2(46, 46));
            Txt(prompt, "E", "E", UiTheme.Semi, 18, Cream, Mid, Mid, new Vector2(-145, 1), new Vector2(30, 30), TextAnchor.MiddleCenter);
            Txt(prompt, "Yazi", "Satıcıyla konuş", UiTheme.Semi, 22, Cream, Mid, Mid, new Vector2(50, 0), new Vector2(320, 34), TextAnchor.MiddleLeft);
            prompt.gameObject.SetActive(false);

            BuildShop();

            cartMark = MakeWorldMark("ArabaIsareti", UiTheme.Icon.Cart, Gold, 34);

            var top = new Vector2(0.5f, 1f);
            revealRoot = UiTheme.Rect(canvas.transform, "VericiAcik", top, top, new Vector2(0, -150), new Vector2(500, 34));
            Img(revealRoot, "Golge", "Golge", new Color(1, 1, 1, 0.85f), Mid, Vector2.zero, new Vector2(460, 70));
            revealText = Txt(revealRoot, "Yazi", "", UiTheme.Bold, 19, Red, Mid, Mid, Vector2.zero, new Vector2(500, 30), TextAnchor.MiddleCenter);
            revealRoot.gameObject.SetActive(false);
            SkinSigns();
        }

        Line MakeLine(string name, string icon, int size)
        {
            var corner = new Vector2(1f, 0f);
            var right = new Vector2(1f, 0.5f);
            var l = new Line();
            l.root = UiTheme.Rect(canvas.transform, name, corner, corner, new Vector2(-22, 172), new Vector2(320, 40));
            Img(l.root, "Golge", "Golge", new Color(1, 1, 1, 0.7f), right, new Vector2(-135, 0), new Vector2(330, 70));
            Img(l.root, "Zemin", "Baklava", new Color(0.08f, 0.06f, 0.05f, 0.75f), right, new Vector2(-18, 0), new Vector2(34, 34));
            l.frame = Img(l.root, "Cerceve", "BaklavaCerceve", Gold, right, new Vector2(-18, 0), new Vector2(34, 34));
            l.icon = Txt(l.root, "Ikon", icon, icon.Length == 1 && icon[0] < 128 ? UiTheme.Semi : UiTheme.Icons, 14, Cream, right, Mid, new Vector2(-18, 1), new Vector2(26, 26), TextAnchor.MiddleCenter);
            l.text = Txt(l.root, "Yazi", "", UiTheme.Semi, size, Cream, right, right, new Vector2(-44, 0), new Vector2(260, 34), TextAnchor.MiddleRight);
            return l;
        }

        static readonly string[] RowIcons = { UiTheme.Icon.Radar, UiTheme.Icon.Shield, UiTheme.Icon.Mask, UiTheme.Icon.Crosshair, UiTheme.Icon.Bag };

        void BuildShop()
        {
            var left = new Vector2(0f, 0.5f);
            var right = new Vector2(1f, 0.5f);
            const float W = 660f, RowH = 66f, H = 150f + GadgetCount * RowH;
            var bottom = new Vector2(0.5f, 0f);
            shop = UiTheme.Rect(canvas.transform, "SaticiPaneli", bottom, bottom, new Vector2(0, 170), new Vector2(W, H));
            Img(shop, "Golge", "Golge", Color.white, Mid, Vector2.zero, new Vector2(W + 420, H + 260));
            Img(shop, "Golge2", "Golge", Color.white, Mid, Vector2.zero, new Vector2(W + 260, H + 160));
            // iki yanda da koyuluk: fiyatlar parlak vitrinin önünde de okunsun
            foreach (float x in new[] { -W * 0.36f, W * 0.36f })
                for (int k = 0; k < 2; k++) Img(shop, "GolgeYan", "Golge", Color.white, Mid, new Vector2(x, 0), new Vector2(620, H + 220));
            Txt(shop, "Baslik", Spaced("KÖŞE SATICISI"), UiTheme.Bold, 18, Gold, left, left, new Vector2(8, H / 2 - 22), new Vector2(400, 28), TextAnchor.MiddleLeft);
            shopMoney = Txt(shop, "Para", "0 ₺", UiTheme.Semi, 24, Cream, right, right, new Vector2(-8, H / 2 - 22), new Vector2(240, 32), TextAnchor.MiddleRight);
            Img(shop, "Cizgi", "Cizgi", new Color(Cream.r, Cream.g, Cream.b, 0.8f), Mid, new Vector2(0, H / 2 - 46), new Vector2(W, 3));
            Img(shop, "Baklava", "Baklava", Gold, Mid, new Vector2(0, H / 2 - 46), new Vector2(12, 12));
            for (int i = 0; i < GadgetCount; i++)
            {
                var g = (GadgetId)i;
                float y = H / 2 - 84 - i * RowH;
                Img(shop, "TusZemin", "Baklava", new Color(0.08f, 0.06f, 0.05f, 0.85f), left, new Vector2(28, y), new Vector2(42, 42));
                rowFrame[i] = Img(shop, "TusCerceve", "BaklavaCerceve", Cream, left, new Vector2(28, y), new Vector2(42, 42));
                rowKey[i] = Txt(shop, "Tus", (i + 1).ToString(), UiTheme.Semi, 17, Cream, left, Mid, new Vector2(28, y + 1), new Vector2(30, 30), TextAnchor.MiddleCenter);
                rowIcon[i] = Txt(shop, "Ikon", RowIcons[i], UiTheme.Icons, 24, Gold, left, Mid, new Vector2(82, y), new Vector2(34, 34), TextAnchor.MiddleCenter);
                rowName[i] = Txt(shop, "Ad", GameManager.GadgetName(g), UiTheme.Semi, 22, Cream, left, left, new Vector2(112, y + 12), new Vector2(380, 30), TextAnchor.MiddleLeft);
                rowInfo[i] = Txt(shop, "Aciklama", GameManager.GadgetInfo(g), UiTheme.Medium, 15, new Color(Cream.r, Cream.g, Cream.b, 0.75f), left, left, new Vector2(112, y - 14), new Vector2(440, 22), TextAnchor.MiddleLeft);
                rowPrice[i] = Txt(shop, "Fiyat", $"{GameManager.Price(g)} ₺", UiTheme.Semi, 22, Gold, right, right, new Vector2(-8, y), new Vector2(120, 30), TextAnchor.MiddleRight);
            }
            shopMessage = Txt(shop, "Mesaj", "", UiTheme.Semi, 18, Cream, left, left, new Vector2(8, -H / 2 + 22), new Vector2(480, 28), TextAnchor.MiddleLeft);
            Txt(shop, "Kapat", "E  Kapat", UiTheme.Medium, 16, new Color(Cream.r, Cream.g, Cream.b, 0.75f), right, right, new Vector2(-8, -H / 2 + 22), new Vector2(160, 26), TextAnchor.MiddleRight);
            shop.gameObject.SetActive(false);
        }

        WorldMark MakeWorldMark(string name, string icon, Color color, float size)
        {
            var m = new WorldMark();
            m.root = UiTheme.Rect(canvas.transform, name, Vector2.zero, Mid, Vector2.zero, new Vector2(80, 70));
            m.root.SetAsFirstSibling();
            Img(m.root, "Golge", "Golge", new Color(1, 1, 1, 0.6f), Mid, new Vector2(0, 4), new Vector2(size * 3f, size * 2.7f));
            Img(m.root, "Zemin", "Baklava", new Color(0.08f, 0.06f, 0.05f, 0.85f), Mid, new Vector2(0, 10), new Vector2(size, size));
            m.frame = Img(m.root, "Cerceve", "BaklavaCerceve", color, Mid, new Vector2(0, 10), new Vector2(size, size));
            m.icon = Txt(m.root, "Ikon", icon, UiTheme.Icons, Mathf.RoundToInt(size * 0.42f), color, Mid, Mid, new Vector2(0, 10), new Vector2(size, size), TextAnchor.MiddleCenter);
            m.dist = Txt(m.root, "Mesafe", "", UiTheme.Semi, 13, Cream, Mid, Mid, new Vector2(0, -size * 0.5f), new Vector2(90, 20), TextAnchor.MiddleCenter);
            m.root.gameObject.SetActive(false);
            return m;
        }

        // ------------------------------------------------------------------ Güncelleme

        void Update()
        {
            if (!built || !Application.isPlaying) return;
            GameManager gm = GameManager.Instance;
            Bind(gm);
            PlayerIdentity me = PlayerIdentity.Local;
            bool on = gm != null && me != null && gm.Phase == GamePhase.Search && !LocalMatchFlow.IsChoosingZone;
            if (canvas.enabled != on) canvas.enabled = on;
            if (!on) { CloseShop(); shownMoney = -1; return; }

            UpdateTrapSpot(gm, me);
            UpdateLines(me);
            UpdateSeller(gm, me);
            UpdateMarks(gm, me);

            var kb = Keyboard.current;
            if (kb != null && kb.qKey.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked && me.Trackers > 0 && !me.IsDead && !gm.RevealActive)
                gm.RequestTracker();
            if (kb != null && kb.tKey.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked && trapSpot != null)
                gm.RequestTrap(trapSpot);
        }

        // Tuzak kurulabilecek, öndeki tezgâh (yoksa null)
        HideSpot trapSpot;
        PlayerInteractor interactor;

        void UpdateTrapSpot(GameManager gm, PlayerIdentity me)
        {
            trapSpot = null;
            if (me.Traps <= 0 || me.IsDead) return;
            if (interactor == null || interactor.gameObject != me.gameObject) interactor = me.GetComponent<PlayerInteractor>();
            HideSpot s = interactor != null && !interactor.InProgress ? interactor.Current : null;
            if (s != null && !gm.IsMyTeamTrap(s.Id)) trapSpot = s;
        }

        void UpdateLines(PlayerIdentity me)
        {
            if (shownMoney != me.Money)
            {
                if (shownMoney >= 0) moneyPulseUntil = Time.time + 0.6f;
                shownMoney = me.Money;
            }
            float y = 172f;
            Place(vestLine, me.HasVest, ref y, Spaced("ÇELİK YELEK"));
            Place(trackerLine, me.Trackers > 0, ref y, Spaced(me.Trackers > 1 ? $"VERİCİYİ AÇ  ×{me.Trackers}" : "VERİCİYİ AÇ"));
            Place(trapLine, me.Traps > 0, ref y, Spaced((trapSpot != null ? "TUZAĞI BURAYA KUR" : "TUZAKLI KESE") + (me.Traps > 1 ? $"  ×{me.Traps}" : "")));
            trapLine.text.color = trapLine.icon.color = trapSpot != null ? Gold : Cream;
            Place(moneyLine, true, ref y, MoneyText(me.Money));
            float pulse = Mathf.Clamp01((moneyPulseUntil - Time.time) / 0.6f);
            moneyLine.text.color = Color.Lerp(Cream, Gold, pulse);
            moneyLine.root.localScale = Vector3.one * (1f + 0.12f * pulse);
        }

        static string MoneyText(int money) => $"<size=15>TAKIM KASASI</size>  {money} ₺";

        static void Place(Line l, bool on, ref float y, string text)
        {
            if (l.root.gameObject.activeSelf != on) l.root.gameObject.SetActive(on);
            if (!on) return;
            l.text.text = text;
            l.root.anchoredPosition = new Vector2(-22, y);
            y += 42f;
        }

        // ------------------------------------------------------------------ Satıcı

        void UpdateSeller(GameManager gm, PlayerIdentity me)
        {
            SellerSpot near = me.IsDead ? null : SellerSpot.NearestTo(me.transform.position, SellerSpot.TalkRange);
            if (openSeller != null && near != openSeller) CloseShop();
            bool showPrompt = near != null && openSeller == null;
            if (prompt.gameObject.activeSelf != showPrompt) prompt.gameObject.SetActive(showPrompt);
            var kb = Keyboard.current;
            if (near == null || kb == null || Cursor.lockState != CursorLockMode.Locked) return;

            if (kb.eKey.wasPressedThisFrame)
            {
                if (openSeller != null) CloseShop();
                else
                {
                    openSeller = near;
                    ShopOpen = true;
                    shop.gameObject.SetActive(true);
                    shopMessage.text = "";
                }
                return;
            }
            if (openSeller == null) return;
            RefreshShop(me);
            for (int i = 0; i < GadgetCount; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) gm.RequestBuy(openSeller.Id, (GadgetId)i);
            if (messageUntil > 0f && Time.time > messageUntil) { shopMessage.text = ""; messageUntil = 0f; }
        }

        void CloseShop()
        {
            openSeller = null;
            ShopOpen = false;
            if (shop != null && shop.gameObject.activeSelf) shop.gameObject.SetActive(false);
        }

        void RefreshShop(PlayerIdentity me) => FillShop(me.Money);

        void FillShop(int money)
        {
            shopMoney.text = MoneyText(money);
            for (int i = 0; i < GadgetCount; i++)
            {
                bool can = money >= GameManager.Price((GadgetId)i);
                float a = can ? 1f : 0.4f;
                rowName[i].color = rowKey[i].color = rowFrame[i].color = new Color(Cream.r, Cream.g, Cream.b, a);
                rowIcon[i].color = rowPrice[i].color = new Color(Gold.r, Gold.g, Gold.b, a);
                rowInfo[i].color = new Color(Cream.r, Cream.g, Cream.b, can ? 0.75f : 0.35f);
            }
        }

        void OnBuyResult(bool ok, string text)
        {
            shopMessage.text = text;
            shopMessage.color = ok ? Gold : Red;
            messageUntil = Time.time + 3f;
            if (ok) Sfx.Play2D(Sfx.Toplama, 0.8f); else Sfx.Play2D(Sfx.BosTetik, 0.7f);
        }

        // ------------------------------------------------------------------ Dünya işaretleri

        void UpdateMarks(GameManager gm, PlayerIdentity me)
        {
            Vector3 cp = default;
            bool cart = gm.Cart != GameManager.CartPhase.Robbed && MoneyCart.Instance != null && MoneyCart.Instance.TryGetPosition(out cp);
            PlaceMark(cartMark, cart, cp + Vector3.up * 2.3f, me, 90f);
            if (cart)
            {
                bool stopped = gm.Cart == GameManager.CartPhase.Stopped;
                cartMark.frame.color = cartMark.icon.color = stopped ? Red : Gold;
            }

            int n = 0;
            bool all = gm.RevealActive;
            float trapLeft = 0f;
            foreach (PlayerIdentity p in PlayerIdentity.All)
            {
                if (p == null || p.Team == me.Team || p.IsDead || !gm.IsRevealed(p)) continue;
                trapLeft = Mathf.Max(trapLeft, gm.TrapSecondsLeft(p));
                if (enemyMarks.Count <= n) enemyMarks.Add(MakeWorldMark("RakipIsareti", UiTheme.Icon.Crosshair, Red, 30));
                PlaceMark(enemyMarks[n++], true, p.transform.position + Vector3.up * 2.2f, me, 120f);
            }
            for (int i = n; i < enemyMarks.Count; i++) enemyMarks[i].root.gameObject.SetActive(false);
            bool reveal = all || trapLeft > 0f;
            if (revealRoot.gameObject.activeSelf != reveal) revealRoot.gameObject.SetActive(reveal);
            if (reveal) revealText.text = all ? $"RAKİPLER GÖRÜNÜYOR  ·  {Mathf.CeilToInt(gm.RevealSecondsLeft)}" : $"TUZAĞA DÜŞEN RAKİP  ·  {Mathf.CeilToInt(trapLeft)}";
        }

        void PlaceMark(WorldMark m, bool on, Vector3 world, PlayerIdentity me, float fadeEnd)
        {
            Camera cam = Camera.main;
            Vector3 sp = default;
            if (on && cam != null)
            {
                sp = cam.WorldToScreenPoint(world);
                on = sp.z > 0.3f;
            }
            else on = false;
            if (m.root.gameObject.activeSelf != on) m.root.gameObject.SetActive(on);
            if (!on) return;
            var canvasRt = (RectTransform)canvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out Vector2 local);
            m.root.anchoredPosition = local + canvasRt.rect.size * 0.5f;
            float dist = Vector3.Distance(me.transform.position, world);
            m.dist.text = $"{dist:0} m";
            m.root.localScale = Vector3.one * Mathf.Lerp(1f, 0.75f, Mathf.InverseLerp(15f, fadeEnd, dist));
        }

        /// <summary>Düzenleyici önizlemesi: satıcı paneli açık, örnek değerlerle.</summary>
        public void BuildPreview(Camera cam)
        {
            if (!built) Build();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.02f;
            float y = 172f;
            Place(vestLine, true, ref y, Spaced("ÇELİK YELEK"));
            Place(trackerLine, true, ref y, Spaced("VERİCİYİ AÇ"));
            Place(trapLine, true, ref y, Spaced("TUZAKLI KESE"));
            Place(moneyLine, true, ref y, MoneyText(120));
            shop.gameObject.SetActive(true);
            FillShop(120);
            shopMessage.text = "Verici alındı.";
            shopMessage.color = Gold;
        }
    }
}
