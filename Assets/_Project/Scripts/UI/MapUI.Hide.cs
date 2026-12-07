using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>
    /// Harita ekleri:
    /// - Tezgâh işaretleri (saklama ve arama fazında), köşe satıcıları, para arabası, vericiyle görünen rakipler.
    /// - Saklama fazı: kimse yürümez; büyük harita açılır, tezgâha tıklayan oraya para saklar (tekrar tıklarsa geri alır).
    ///   Takım arkadaşlarının seçimleri anında görünür. Her bölgede ScoreBoard.StashesPerZone yer.
    /// </summary>
    public partial class MapUI
    {
        const float HideMapShift = 190f;     // saklamada harita sağa kayar, solda yazı sütunu
        const float ClickRadius = 24f;       // tıklama toleransı (1080 referans px)
        static readonly Color EnemyRed = new Color(0.9f, 0.22f, 0.2f);
        static Color ZoneColor(ZoneId z) => z == ZoneId.Inner ? innerColor : z == ZoneId.Middle ? middleColor : outerColor;

        class CounterMark { public HideSpot spot; public RectTransform rt; public Image fill, frame; }
        class Extra
        {
            public readonly List<CounterMark> counters = new List<CounterMark>();
            public readonly List<RectTransform> sellers = new List<RectTransform>();
            public RectTransform cart;
            public Image cartFrame;
            public readonly List<RectTransform> traps = new List<RectTransform>();
            public readonly List<Image> enemies = new List<Image>();
        }

        readonly Dictionary<View, Extra> extras = new Dictionary<View, Extra>();

        bool hideMode;
        RectTransform hidePanel, tip;
        Text hideTime, hideStatus, hideCount, tipText;
        bool startsSoon;   // son 5 sn (herkes sakladıysa hemen buraya iner)
        readonly Image[,] slotMarks = new Image[3, ScoreBoard.StashesPerZone];
        readonly Text[] zoneCounts = new Text[3];
        CounterMark hover;
        float statusUntil;
        GameManager boundGm;

        /// <summary>İkonlu baklava işareti: koyu dolgu, renkli çerçeve.</summary>
        static RectTransform IconMarker(RectTransform parent, string name, string icon, Color color, float size, out Image frame)
        {
            var c = new Vector2(0.5f, 0.5f);
            var rt = UiTheme.Rect(parent, name, c, c, Vector2.zero, new Vector2(size, size));
            UiTheme.Image(rt, "Zemin", UiTheme.UiSprite("Sade/Baklava"), new Color(0.08f, 0.06f, 0.05f, 0.94f), c, c, Vector2.zero, new Vector2(size, size));
            frame = UiTheme.Image(rt, "Cerceve", UiTheme.UiSprite("Sade/BaklavaCerceve"), color, c, c, Vector2.zero, new Vector2(size, size));
            SignIcon.Attach(UiTheme.IconLabel(rt, "Ikon", icon, Mathf.RoundToInt(size * 0.42f), color, c, Vector2.zero), size * 0.95f);
            SignSkin.Of(parent.GetComponentInParent<Canvas>(true)).PlainOnly(rt, "Zemin", "Cerceve");   // tabela tarzında simge çerçevesiz
            rt.gameObject.SetActive(false);
            return rt;
        }

        Extra ExtrasOf(View view)
        {
            if (extras.TryGetValue(view, out var e)) return e;
            e = new Extra();
            extras[view] = e;
            var c = new Vector2(0.5f, 0.5f);
            float size = view.big ? 19f : 13f;
            foreach (HideSpot spot in HideSpot.All)
            {
                if (spot == null || !spot.HasCounter) continue;
                var m = new CounterMark { spot = spot };
                m.rt = UiTheme.Rect(view.markers, "Tezgah", c, c, Vector2.zero, new Vector2(size, size));
                m.fill = UiTheme.Image(m.rt, "Zemin", UiTheme.UiSprite("Sade/Baklava"), Color.white, c, c, Vector2.zero, new Vector2(size, size));
                m.frame = UiTheme.Image(m.rt, "Cerceve", UiTheme.UiSprite("Sade/BaklavaCerceve"), Color.white, c, c, Vector2.zero, new Vector2(size, size));
                e.counters.Add(m);
            }
            foreach (SellerSpot s in SellerSpot.All)
                e.sellers.Add(IconMarker(view.markers, "Satici", UiTheme.Icon.HandCoins, UiTheme.Cream, view.big ? 32f : 24f, out _));
            e.cart = IconMarker(view.markers, "ParaArabasi", UiTheme.Icon.Cart, UiTheme.Gold, view.big ? 38f : 28f, out e.cartFrame);
            return e;
        }

        /// <summary>Tezgâh, satıcı, araba ve (verici açıkken) rakip işaretleri.</summary>
        void UpdateExtras(View view, Rect r, GameManager gm)
        {
            Extra e = ExtrasOf(view);
            bool hide = hideMode && view == full;
            foreach (var m in e.counters)
            {
                bool on = m.spot != null && (zones == null || zones.IsOpen(m.spot.Zone));
                if (m.rt.gameObject.activeSelf != on) m.rt.gameObject.SetActive(on);
                if (!on) continue;
                m.rt.anchoredPosition = WorldToMap(m.spot.transform.position + m.spot.transform.forward * 0.6f, r);
                bool isHover = hide && m == hover;
                bool full2 = hide && gm != null && PlayerIdentity.Local != null && gm.HasPlaced(PlayerIdentity.Local.Team, m.spot.Zone);
                float k = isHover ? 1.7f : hide ? 1.35f : 1f;
                m.rt.localScale = Vector3.one * Mathf.Lerp(m.rt.localScale.x, k, Application.isPlaying ? 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime) : 1f);
                m.fill.color = isHover ? UiTheme.Gold : new Color(0.1f, 0.075f, 0.06f, full2 ? 0.45f : 0.95f);
                m.frame.color = isHover ? UiTheme.Cream : new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, full2 ? 0.4f : 1f);
            }
            if (hide && hover != null) hover.rt.SetAsLastSibling();

            bool search = gm != null && gm.Phase == GamePhase.Search;
            for (int i = 0; i < e.sellers.Count; i++)
            {
                SellerSpot s = i < SellerSpot.All.Count ? SellerSpot.All[i] : null;
                bool on = s != null && (search || hide || !Application.isPlaying);
                e.sellers[i].gameObject.SetActive(on);
                if (on) e.sellers[i].anchoredPosition = WorldToMap(s.transform.position, r);
            }

            Vector3 cp = default;
            bool cartOn = search && MoneyCart.Instance != null && MoneyCart.Instance.TryGetPosition(out cp);
            e.cart.gameObject.SetActive(cartOn);
            if (cartOn)
            {
                e.cart.anchoredPosition = WorldToMap(cp, r);
                bool stopped = gm.Cart == GameManager.CartPhase.Stopped;
                e.cartFrame.color = stopped ? EnemyRed : UiTheme.Gold;
                e.cart.localScale = Vector3.one * (stopped ? 1.1f + 0.15f * Mathf.Sin(Time.time * 6f) : 1f);
                e.cart.SetAsLastSibling();
            }

            // takımın tuzakları (kapanan bölgedekiler çizilmez)
            int t = 0;
            if (search)
                foreach (int id in gm.MyTeamTraps)
                {
                    HideSpot spot = HideSpot.ById(id);
                    if (spot == null || (zones != null && !zones.IsOpen(spot.Zone))) continue;
                    if (e.traps.Count <= t) e.traps.Add(IconMarker(view.markers, "Tuzak", UiTheme.Icon.Bag, EnemyRed, view.big ? 32f : 24f, out _));
                    RectTransform mark = e.traps[t++];
                    mark.gameObject.SetActive(true);
                    mark.anchoredPosition = WorldToMap(spot.transform.position + spot.transform.forward * 0.6f, r)
                        + (gm.IsMyTeamSpot(id) ? new Vector2(0f, view.big ? 30f : 22f) : Vector2.zero);   // para işaretinin üstünde dursun
                }
            for (int i = t; i < e.traps.Count; i++) e.traps[i].gameObject.SetActive(false);

            int n = 0;
            PlayerIdentity me = PlayerIdentity.Local;
            if (search && me != null)
                foreach (PlayerIdentity p in PlayerIdentity.All)
                {
                    if (p == null || p.Team == me.Team || p.IsDead || !gm.IsRevealed(p)) continue;
                    Image dot = Pool(e.enemies, n++, view.markers, mateSprite, EnemyRed, view.big ? 30f : 18f);
                    dot.rectTransform.anchoredPosition = WorldToMap(p.transform.position, r);
                    dot.rectTransform.localScale = Vector3.one * (1f + 0.2f * Mathf.Sin(Time.time * 8f));
                    dot.transform.SetAsLastSibling();
                }
            Hide(e.enemies, n);
        }

        // ================================================================== Saklama ekranı

        void SetHideMode(bool on)
        {
            if (hideMode == on) return;
            hideMode = on;
            if (on && hidePanel == null) BuildHidePanel();
            if (hidePanel != null) hidePanel.gameObject.SetActive(on);
            if (tip != null) tip.gameObject.SetActive(false);
            hover = null;
            SetFullMap(on);
            full.area.anchoredPosition = full.areaHome + new Vector2(on ? HideMapShift : 0f, 0f);
            if (full.legend != null) full.legend.anchoredPosition = full.legendHome + new Vector2(on ? HideMapShift : 0f, 0f);
            if (full.closeKey != null) full.closeKey.gameObject.SetActive(!on);
            if (full.dim != null) full.dim.color = new Color(0.04f, 0.03f, 0.02f, on ? 0.94f : 0.72f);
            if (on)
            {
                hideStatus.text = "";
                statusUntil = 0f;
            }
        }

        void BuildHidePanel()
        {
            var left = new Vector2(0f, 0.5f);
            var c = new Vector2(0.5f, 0.5f);
            hidePanel = UiTheme.Rect(full.root, "SaklamaPaneli", left, left, new Vector2(90f, 0f), new Vector2(480f, 900f));

            Text T(string name, string text, Font f, int size, Color col, float y, float h, TextAnchor a = TextAnchor.MiddleLeft)
            {
                var t = UiTheme.Label(hidePanel, name, text, f, size, col, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, y), new Vector2(480f, h), a);
                var sh = t.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0, 0, 0, 0.7f);
                sh.effectDistance = new Vector2(0, -2f);
                return t;
            }

            T("Baslik", "PARANI SAKLA", UiTheme.TitleBold, 46, UiTheme.Cream, 330f, 60f);
            UiTheme.Image(hidePanel, "Cizgi", UiTheme.UiSprite("Sade/CizgiSol"), new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.8f), left, left, new Vector2(0, 290f), new Vector2(440f, 4f));
            hideTime = T("Sure", "75", UiTheme.Medium, 64, UiTheme.Gold, 232f, 76f);
            var body = T("Aciklama", "Haritada işaretli tezgâhlara tıkla. Her bölgeye takımca 2 para saklayın. Yerini değiştirmek için sakladığın tezgâha tekrar tıkla.",
                UiTheme.Medium, 19, new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.88f), 130f, 100f, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.15f;

            for (int z = 0; z < 3; z++)
            {
                float y = 30f - z * 62f;
                Color zc = ZoneColor((ZoneId)z); zc.a = 0.95f;
                UiTheme.Image(hidePanel, "Renk", UiTheme.UiSprite("Sade/Baklava"), zc, left, c, new Vector2(12f, y), new Vector2(24f, 24f));
                T("Bolge", $"{GameManager.Label((ZoneId)z)} bölge", UiTheme.Semi, 23, UiTheme.Cream, y, 34f).rectTransform.anchoredPosition = new Vector2(40f, y);
                for (int k = 0; k < ScoreBoard.StashesPerZone; k++)
                    slotMarks[z, k] = UiTheme.Image(hidePanel, "Yer", UiTheme.UiSprite("Sade/BaklavaCerceve"), UiTheme.Cream, left, c, new Vector2(240f + k * 46f, y), new Vector2(34f, 34f));
                zoneCounts[z] = T("Sayi", "0/2", UiTheme.Medium, 19, new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.7f), y, 30f);
                zoneCounts[z].rectTransform.anchoredPosition = new Vector2(330f, y);
            }
            hideCount = T("Toplam", "", UiTheme.Semi, 19, UiTheme.Gold, -160f, 30f);
            hideStatus = T("Durum", "", UiTheme.Medium, 19, UiTheme.Cream, -205f, 60f, TextAnchor.UpperLeft);
            hideStatus.horizontalOverflow = HorizontalWrapMode.Wrap;

            // üstüne gelinen tezgâhın adı
            tip = UiTheme.Rect(full.markers, "Ipucu", c, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(280f, 34f));
            UiTheme.Image(tip, "Golge", UiTheme.UiSprite("Sade/Golge"), Color.white, c, c, Vector2.zero, new Vector2(330f, 84f));
            tipText = UiTheme.Label(tip, "Yazi", "", UiTheme.Semi, 18, UiTheme.Cream, c, c, Vector2.zero, new Vector2(320f, 30f), TextAnchor.MiddleCenter);
            tip.gameObject.SetActive(false);
            SkinHide();
        }

        void BindHideMessages(GameManager gm)
        {
            if (gm == boundGm) return;
            if (boundGm != null) boundGm.LocalMessage -= OnHideMessage;
            boundGm = gm;
            if (boundGm != null) boundGm.LocalMessage += OnHideMessage;
        }

        void OnHideMessage(string text)
        {
            if (!hideMode || hideStatus == null) return;
            hideStatus.text = text;
            statusUntil = Time.time + 4f;
            Sfx.Play2D(Sfx.Toplama, 0.5f, text.Contains("saklandı") ? 1f : 0.8f);
        }

        /// <summary>Saklama fazı: yazılar, fareyle üstüne gelme ve tıklama.</summary>
        void UpdateHide(GameManager gm)
        {
            PlayerIdentity me = PlayerIdentity.Local;
            TeamId team = me != null ? me.Team : TeamId.A;
            hideTime.text = Mathf.CeilToInt(gm.TimeRemaining).ToString();
            hideTime.color = gm.TimeRemaining < 10f ? EnemyRed : UiTheme.Gold;
            startsSoon = gm.TimeRemaining <= 5.5f;
            if (statusUntil > 0f && Time.time > statusUntil) { hideStatus.text = ""; statusUntil = 0f; }
            FillSlots(z => gm.PlacedCount(team, z));

            // fare: en yakın tezgâh işareti
            hover = null;
            Mouse mouse = Mouse.current;
            if (mouse == null || NetSession.PauseMenuOpen || !extras.TryGetValue(full, out Extra e)) { tip.gameObject.SetActive(false); return; }
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(full.markers, mouse.position.ReadValue(), null, out Vector2 at))
            {
                float best = ClickRadius;
                foreach (var m in e.counters)
                {
                    if (!m.rt.gameObject.activeSelf) continue;
                    float d = Vector2.Distance(m.rt.anchoredPosition, at);
                    if (d < best) { best = d; hover = m; }
                }
            }
            ShowTip(gm);
            if (hover != null && me != null && mouse.leftButton.wasPressedThisFrame) gm.RequestHide(hover.spot);
        }

        void ShowTip(GameManager gm)
        {
            tip.gameObject.SetActive(hover != null);
            if (hover == null) return;
            bool mine = gm != null && gm.IsMyTeamSpot(hover.spot.Id);
            tipText.text = $"{hover.spot.ShopName}  ·  {GameManager.Label(hover.spot.Zone)}{(mine ? "  ·  geri al" : "")}";
            tip.anchoredPosition = hover.rt.anchoredPosition + new Vector2(0f, 22f);
            tip.SetAsLastSibling();
        }

        void FillSlots(System.Func<ZoneId, int> placed)
        {
            int total = 0;
            for (int z = 0; z < 3; z++)
            {
                int n = placed((ZoneId)z);
                total += n;
                zoneCounts[z].text = $"{n}/{ScoreBoard.StashesPerZone}";
                for (int k = 0; k < ScoreBoard.StashesPerZone; k++)
                {
                    slotMarks[z, k].sprite = UiTheme.UiSprite(k < n ? "Sade/Baklava" : "Sade/BaklavaCerceve");
                    slotMarks[z, k].color = k < n ? UiTheme.Gold : new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.55f);
                }
            }
            hideCount.text = startsSoon ? "Arama başlıyor..." : total >= ScoreBoard.StashesPerTeam ? "Hepsi saklandı. Rakip bekleniyor." : $"Saklanan: {total}/{ScoreBoard.StashesPerTeam}";
        }

        /// <summary>Düzenleyici önizlemesi: saklama ekranını örnek seçimlerle gösterir.</summary>
        public void BuildHidePreview(Camera cam)
        {
            BuildPreview(cam);
            SetHideMode(true);
            UpdateExtras(full, full.markers.rect, null);
            FillSlots(z => z == ZoneId.Inner ? 2 : z == ZoneId.Middle ? 1 : 0);
            var counters = extras[full].counters;
            for (int i = 0; i < 3 && counters.Count > 10; i++)
            {
                full.stash[i].gameObject.SetActive(true);
                full.stash[i].anchoredPosition = counters[i * 3].rt.anchoredPosition;
                full.stash[i].SetAsLastSibling();
            }
            hover = counters[counters.Count / 2];
            UpdateExtras(full, full.markers.rect, null);
            ShowTip(null);
            full.self.enabled = full.halo.enabled = false;
        }
    }
}
