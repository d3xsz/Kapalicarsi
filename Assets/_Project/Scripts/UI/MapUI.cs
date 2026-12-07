using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>
    /// Oyun içi harita. Sağ üstte hep açık mini harita, M ile büyük harita.
    /// Gösterir: çarşı planı, bölge durumu (açık / kapanıyor / kapalı), kendi konum ve yön,
    /// takım arkadaşları, kırmızı daireler (yanlış atış; iki takım da görür). Rakipler gösterilmez.
    /// Arayüz kodla kurulur; sahnede sadece bu bileşen gerekir.
    /// </summary>
    public partial class MapUI : MonoBehaviour
    {
        [SerializeField] Texture2D planTexture;
        [SerializeField] ZoneManager zones;
        [SerializeField] LocalMatchFlow flow;

        [Header("Plan görselinin kapsadığı dünya alanı (m)")]
        [SerializeField] Vector2 mapMin = new Vector2(-100f, -91.5f);
        [SerializeField] Vector2 mapMax = new Vector2(100f, 91.5f);

        // Çarşı küçüldü: plan görseli aynı dünya alanını kapsar ama haritada sadece kalan kısım gösterilir (dünya, m).
        static readonly Vector2 viewMin = new Vector2(-97f, -79f), viewMax = new Vector2(60f, 62f);
        Rect ViewUv => new Rect((viewMin.x - mapMin.x) / (mapMax.x - mapMin.x), (viewMin.y - mapMin.y) / (mapMax.y - mapMin.y),
                                (viewMax.x - viewMin.x) / (mapMax.x - mapMin.x), (viewMax.y - viewMin.y) / (mapMax.y - mapMin.y));

        [Header("Boyutlar (1920×1080 referans)")]
        [SerializeField] Vector2 miniSize = new Vector2(330f, 302f);
        // büyük harita: çerçevesiz, ekranın ortasında; yükseklik 940 (1080 referans), en plana göre
        const float FullHeight = 940f;

        // Bölge renkleri (sepya harita üstünde belirgin, birbirinden ayrık): 1 iç turkuaz-mavi, 2 orta turuncu, 3 dış kırmızı.
        // Kodda sabit (sahnedeki eski serileştirilmiş soluk değerler ezilmesin).
        static readonly Color innerColor = new Color(0.10f, 0.55f, 0.80f, 0.45f);
        static readonly Color middleColor = new Color(0.98f, 0.56f, 0.06f, 0.42f);
        static readonly Color outerColor = new Color(0.80f, 0.10f, 0.20f, 0.38f);
        static readonly Color warnColor = new Color(0.9f, 0.2f, 0.15f, 0.35f);   // üstünde yanıp sönen kırmızı tarama
        static readonly Color closedColor = new Color(0.06f, 0.06f, 0.07f, 0.78f);
        [SerializeField] Color circleColor = new Color(0.72f, 0.12f, 0.17f, 0.6f);   // UiTheme.Warn tonu
        Color selfColor => UiTheme.Gold;   // tasarımdaki altın ok
        Color mateColor => UiTheme.Mate;

        class View
        {
            public RectTransform root;
            public RawImage zoneImage;
            public RawImage warnImage;   // kapanan / kapanmak üzere olan bölge: taramalı, yanıp söner
            public RectTransform markers;
            public RectTransform area;
            public bool follow;          // mini harita: oyuncu ortada, harita kayar
            public Image self;
            public Image halo;
            public readonly List<Image> mates = new List<Image>();
            public readonly List<Text> mateNames = new List<Text>();
            public float mateSize, nameSize;
            public readonly List<Image> circles = new List<Image>();
            public readonly RectTransform[] stash = new RectTransform[ScoreBoard.StashesPerTeam];   // takımın para sakladığı tezgâhlar
            public bool big;
            public Image dim;
            public RectTransform legend, closeKey;
            public Vector2 areaHome, legendHome;
        }

        View mini;
        View full;
        bool fullOpen;
        Texture2D zoneTexture, warnTexture;
        Sprite discSprite;
        Sprite dotSprite;
        Sprite arrowSprite;
        Sprite haloSprite;
        Sprite mateSprite;
        Font font;

        public bool IsFullMapOpen => fullOpen;
        public Canvas Canvas { get; private set; }

        // yuvarlak mini harita: sade dil (ince krem halka, yarı saydam harita, kenara doğru kararma, altın N baklavası)
        const float MiniFrame = 270f;          // kök boyutu
        const float MiniRadius = 118f;         // harita dairesi
        const float MiniViewMeters = 60f;      // dairenin çapında görünen dünya genişliği (oyuncuya yakın)
        Texture2D sepiaPlan;
        Color[] planRaw;          // plan görselinin ham pikselleri (çarşı dışını bulmak için)
        int planW, planH;
        bool[] outsideCells;      // bölge ızgarasında çarşı sınırının dışında kalan hücreler (boyanmaz)

        /// <summary>Düzenleyici önizlemesi: haritayı kurup kameraya çizilecek şekilde ayarlar.</summary>
        public void BuildPreview(Camera cam)
        {
            if (mini == null || Canvas == null) Start();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = cam;
            Canvas.planeDistance = cam.nearClipPlane + 0.01f;
            Canvas.enabled = true;
            mini.self.enabled = true;
            mini.self.rectTransform.anchoredPosition = new Vector2(30f, -10f);
            mini.self.rectTransform.localEulerAngles = new Vector3(0, 0, -25f);
            mini.halo.rectTransform.anchoredPosition = mini.self.rectTransform.anchoredPosition;
            mini.area.anchoredPosition = -mini.self.rectTransform.anchoredPosition;
        }

        /// <summary>Düzenleyici önizlemesi: büyük haritayı açık gösterir.</summary>
        public void BuildFullPreview(Camera cam)
        {
            BuildPreview(cam);
            SetFullMap(true);
            full.self.enabled = full.halo.enabled = true;
            full.self.rectTransform.anchoredPosition = new Vector2(60f, -40f);
            full.halo.rectTransform.anchoredPosition = full.self.rectTransform.anchoredPosition;
        }

        void Start()
        {
            if (zones == null) zones = FindAnyObjectByType<ZoneManager>();
            if (flow == null) flow = FindAnyObjectByType<LocalMatchFlow>();

            discSprite = MakeDisc(128, 0.08f);
            sepiaPlan = MakeSepia(planTexture, out planRaw, out planW, out planH);
            dotSprite = MakeDisc(32, 0.3f);
            arrowSprite = MakeArrow(96);
            haloSprite = MakeHalo(128);
            mateSprite = MakeOutlinedDot(64);
            font = UiTheme.Semi;

            BuildCanvas();
            mini = BuildView("MiniHarita", miniSize, new Vector2(1f, 1f), new Vector2(-16f, -16f));
            float fw = FullHeight * (viewMax.x - viewMin.x) / (viewMax.y - viewMin.y);
            full = BuildView("BuyukHarita", new Vector2(fw, FullHeight), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f));
            mini.mateSize = 15f; mini.nameSize = 12f;
            full.mateSize = 28f; full.nameSize = 22f;
            full.root.gameObject.SetActive(false);

            RebuildZoneTexture();
            if (zones != null)
            {
                zones.ZoneWarning += OnZoneWarning;
                zones.ZoneClosed += OnZoneClosed;
                zones.ZonesReset += RebuildZoneTexture;
            }
        }

        void OnDestroy()
        {
            BindHideMessages(null);
            if (zones == null) return;
            zones.ZoneWarning -= OnZoneWarning;
            zones.ZoneClosed -= OnZoneClosed;
            zones.ZonesReset -= RebuildZoneTexture;
        }

        void OnZoneWarning(ZoneId zone, float secondsLeft) => RebuildZoneTexture();
        void OnZoneClosed(ZoneId zone) => RebuildZoneTexture();

        void Update()
        {
            if (mini == null) return;
            GameManager gm = GameManager.Instance;
            bool inMatch = gm != null && (gm.Phase == GamePhase.Hide || gm.Phase == GamePhase.Search);
            if (Canvas.enabled != inMatch) Canvas.enabled = inMatch;
            if (!inMatch) return;

            Keyboard kb = Keyboard.current;
            BindHideMessages(gm);
            SetHideMode(gm.Phase == GamePhase.Hide);   // saklama fazı: harita tam ekran, tıklayarak saklanır
            if (!hideMode && kb != null && kb.mKey.wasPressedThisFrame) SetFullMap(!fullOpen);
            // kapanmak üzere olan bölge yanıp söner (kapalı bölge sabit koyu kalır: tarama dokuda)
            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 3.2f));
            foreach (var v in new[] { mini, full })
                if (v != null && v.warnImage != null) v.warnImage.color = new Color(1f, 1f, 1f, pulse);
            UpdateView(fullOpen ? full : mini);
            if (hideMode) UpdateHide(gm);
        }

        public void SetFullMap(bool open)
        {
            fullOpen = open;
            full.root.gameObject.SetActive(open);
            mini.root.gameObject.SetActive(!open);
        }

        // ---------- Kurulum ----------

        void BuildCanvas()
        {
            GameObject go = new GameObject("HaritaCanvas", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            Canvas = go.GetComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 5;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        View BuildView(string name, Vector2 size, Vector2 anchor, Vector2 offset)
        {
            var view = new View();

            // tema: koyu kahve panel, altın kenar, köşe süsleri; harita alanı lacivert zeminli
            bool big = size.x > 600f;
            RectTransform area;
            if (big)
            {
                // büyük harita: çerçeve yok; ekran karartılır, harita doğrudan önde (en büyük boyda)
                view.root = UiTheme.Rect(Canvas.transform, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                UiTheme.Stretch(view.root, 0);
                var dim = UiTheme.Image(view.root, "Karartma", null, new Color(0.04f, 0.03f, 0.02f, 0.72f),
                                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                UiTheme.Stretch(dim.rectTransform, 0);
                view.dim = dim;
                area = UiTheme.Rect(view.root, "Alan", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), offset, size);
            }
            else
            {
                // mini harita: harita daire maskesiyle kırpılır (yarı saydam), oyuncu hep ortada durur ve harita altında kayar.
                view.root = UiTheme.Rect(Canvas.transform, name, anchor, anchor, new Vector2(-12f, -12f), new Vector2(MiniFrame, MiniFrame));
                UiTheme.Image(view.root, "Golge", UiTheme.UiSprite("Sade/Golge"), new Color(1, 1, 1, 0.8f),
                              new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MiniRadius * 2.5f, MiniRadius * 2.5f));
                var clipImg = UiTheme.Image(view.root, "Daire", UiTheme.UiSprite("Sade/Daire"), new Color(0.16f, 0.13f, 0.1f, 0.55f),
                                            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (MiniRadius * 2f));
                clipImg.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                float w = MiniRadius * 2f * (viewMax.x - viewMin.x) / MiniViewMeters;
                float h = w * (viewMax.y - viewMin.y) / (viewMax.x - viewMin.x);
                area = UiTheme.Rect(clipImg.rectTransform, "Alan", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h));
                view.follow = true;
            }
            view.area = area;
            view.areaHome = area.anchoredPosition;

            RawImage plan = Stretch<RawImage>(area, "Plan", 0f);
            bool sepia = sepiaPlan != null;   // sepya zemin: bölge renkleri belirgin çıksın
            plan.texture = sepia ? (Texture)sepiaPlan : planTexture;
            plan.color = sepia ? (big ? Color.white : new Color(1f, 1f, 1f, 0.85f)) : new Color(0.8f, 0.76f, 0.68f, 0.95f);   // mini: yarı saydam

            view.zoneImage = Stretch<RawImage>(area, "Bolgeler", 0f);
            view.warnImage = Stretch<RawImage>(area, "BolgeUyari", 0f);
            view.warnImage.raycastTarget = false;
            if (warnTexture != null) view.warnImage.texture = warnTexture;
            plan.uvRect = view.zoneImage.uvRect = view.warnImage.uvRect = ViewUv;
            view.markers = Stretch<RectTransform>(area, "Isaretler", 0f);
            view.big = big;
            for (int i = 0; i < view.stash.Length; i++) view.stash[i] = IconMarker(view.markers, "ParaTezgahi", UiTheme.Icon.Banknote, UiTheme.Gold, big ? 36f : 26f, out _);

            if (big)
            {
                // haritanın altında iki satır lejant (bölge renkleri + işaretler)
                var leg = UiTheme.Rect(view.root, "Lejant", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                       new Vector2(0f, offset.y - size.y / 2f - 30f), new Vector2(size.x, 40f));
                view.legend = leg;
                view.legendHome = leg.anchoredPosition;
                float y = 24f, y2 = -8f, x = -size.x / 2f + 10f;
                ZoneChip(leg, innerColor, "1  İç", new Vector2(x, y));
                ZoneChip(leg, middleColor, "2  Orta", new Vector2(x + 95, y));
                ZoneChip(leg, outerColor, "3  Dış", new Vector2(x + 205, y));
                Legend(leg, UiTheme.Icon.Navigation, UiTheme.Cream, "Sen", new Vector2(x + 305, y));
                Legend(leg, UiTheme.Icon.User, UiTheme.Mate, "Takım arkadaşı", new Vector2(x + 385, y));
                Legend(leg, UiTheme.Icon.Alert, UiTheme.Hex("C8323F"), "Gürültülü atış", new Vector2(x + 545, y));
                UiTheme.Image(leg, "TezgahIsaret", UiTheme.UiSprite("Sade/Baklava"), new Color(0.1f, 0.075f, 0.06f, 1f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(x, y2), new Vector2(18, 18));
                Legend(leg, "", UiTheme.Cream, "Tezgâh", new Vector2(x, y2));
                UiTheme.Image(leg, "TezgahCerceve", UiTheme.UiSprite("Sade/BaklavaCerceve"), UiTheme.Cream, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(x, y2), new Vector2(18, 18));
                Legend(leg, UiTheme.Icon.Banknote, UiTheme.Gold, "Takımının parası", new Vector2(x + 120, y2));
                Legend(leg, UiTheme.Icon.HandCoins, UiTheme.Cream, "Köşe satıcısı", new Vector2(x + 305, y2));
                Legend(leg, UiTheme.Icon.Cart, UiTheme.Gold, "Para arabası", new Vector2(x + 465, y2));
                Legend(leg, UiTheme.Icon.Bag, EnemyRed, "Takımının tuzağı", new Vector2(x + 615, y2));
                SkinLegend(view, size.x);
                view.closeKey = UiTheme.Rect(leg, "KapatGrubu", new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(0, 8), new Vector2(150, 40));
                DiamondKey(view.closeKey, "M", new Vector2(0f, 0.5f), new Vector2(40, 0));
                SignSkin.Of(this).Keys(view.closeKey);
                UiTheme.Label(view.closeKey, "Kapat", "Kapat", UiTheme.Medium, 16, UiTheme.Cream,
                              new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(64, 0), new Vector2(100, 24), TextAnchor.MiddleLeft);
            }

            view.halo = MakeMarker(view.markers, "BenHale", haloSprite, new Color(0.96f, 0.9f, 0.78f, 0.9f), big ? 56f : 40f);
            view.self = MakeMarker(view.markers, "Ben", arrowSprite, big ? selfColor : UiTheme.Cream, big ? 26f : 24f);
            if (!big)
            {
                // kenara doğru kararma, ince halka ve N baklavası (en üstte)
                var c = new Vector2(0.5f, 0.5f);
                UiTheme.Image(view.root, "Vinyet", UiTheme.UiSprite("Sade/Vinyet"), Color.white, c, c, Vector2.zero, Vector2.one * (MiniRadius * 2f));
                var ring = UiTheme.Image(view.root, "Halka", UiTheme.UiSprite("Sade/Halka"), new Color(0.957f, 0.91f, 0.816f, 0.92f), c, c, Vector2.zero,
                                         Vector2.one * (MiniRadius * 2f * 256f / 246f));
                var sh = ring.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.6f); sh.effectDistance = new Vector2(0, -1.5f);
                UiTheme.Image(view.root, "KuzeyZemin", UiTheme.UiSprite("Sade/Baklava"), new Color(0.08f, 0.06f, 0.05f, 0.92f), c, c, new Vector2(0, MiniRadius), new Vector2(24, 24));
                UiTheme.Image(view.root, "KuzeyCerceve", UiTheme.UiSprite("Sade/BaklavaCerceve"), UiTheme.Gold, c, c, new Vector2(0, MiniRadius), new Vector2(24, 24));
                UiTheme.Label(view.root, "Kuzey", "N", UiTheme.Semi, 11, UiTheme.Gold, c, c, new Vector2(0, MiniRadius + 0.5f), new Vector2(20, 20), TextAnchor.MiddleCenter);
                SkinMini(view);
            }
            return view;
        }

        /// <summary>Baklava tuş (sade dil): koyu dolgu + krem çerçeve + harf.</summary>
        static void DiamondKey(RectTransform parent, string key, Vector2 anchor, Vector2 pos)
        {
            var c = new Vector2(0.5f, 0.5f);
            UiTheme.Image(parent, "TusZemin", UiTheme.UiSprite("Sade/Baklava"), new Color(0.08f, 0.06f, 0.05f, 0.8f), anchor, c, pos, new Vector2(36, 36));
            UiTheme.Image(parent, "TusCerceve", UiTheme.UiSprite("Sade/BaklavaCerceve"), UiTheme.Cream, anchor, c, pos, new Vector2(36, 36));
            UiTheme.Label(parent, "Tus", key, UiTheme.Semi, 14, UiTheme.Cream, anchor, c, pos + new Vector2(0, 0.5f), new Vector2(24, 24), TextAnchor.MiddleCenter);
        }

        static void ZoneChip(RectTransform parent, Color color, string text, Vector2 pos)
        {
            var c = color; c.a = 0.95f;
            UiTheme.Image(parent, "BolgeRenk", UiTheme.Rounded("bolgeChip", Color.white, new Color(0.1f, 0.08f, 0.06f, 1f), 4, 2), c,
                          new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), pos, new Vector2(22, 22));
            UiTheme.Label(parent, "BolgeAd", text, UiTheme.Semi, 16, UiTheme.Cream, new Vector2(0.5f, 0f), new Vector2(0f, 0.5f),
                          pos + new Vector2(18, 0), new Vector2(150, 24), TextAnchor.MiddleLeft);
        }

        static void Legend(RectTransform parent, string icon, Color color, string text, Vector2 pos)
        {
            SignIcon.Attach(UiTheme.IconLabel(parent, "LejantIkon", icon, 18, color, new Vector2(0.5f, 0f), pos), 25);
            UiTheme.Label(parent, "Lejant", text, UiTheme.Medium, 15, UiTheme.Sub, new Vector2(0.5f, 0f), new Vector2(0f, 0.5f),
                          pos + new Vector2(16, 0), new Vector2(240, 24), TextAnchor.MiddleLeft);
        }

        static T Stretch<T>(RectTransform parent, string name, float inset) where T : Component
        {
            GameObject go = typeof(T) == typeof(RectTransform)
                ? new GameObject(name, typeof(RectTransform))
                : new GameObject(name, typeof(RectTransform), typeof(T));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return go.GetComponent<T>();
        }

        static Image MakeMarker(RectTransform parent, string name, Sprite sprite, Color color, float size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // ---------- Güncelleme ----------

        void UpdateView(View view)
        {
            Rect r = view.markers.rect;
            float pxPerMeter = r.width / (viewMax.x - viewMin.x);
            GameManager gmS = GameManager.Instance;
            bool hiding = hideMode && view == full;   // saklamada herkes bedestende bekler: oyuncu işaretleri gereksiz

            PlayerController player = flow != null ? flow.Player : null;
            view.self.enabled = player != null && !hiding;
            if (player != null)
            {
                view.self.rectTransform.anchoredPosition = WorldToMap(player.transform.position, r);
                view.self.rectTransform.localEulerAngles = new Vector3(0f, 0f, -player.transform.eulerAngles.y);
                view.halo.rectTransform.anchoredPosition = view.self.rectTransform.anchoredPosition;
                if (view.follow) view.area.anchoredPosition = -view.self.rectTransform.anchoredPosition;
            }
            view.halo.enabled = view.self.enabled;

            // Takım arkadaşları: yeşil yuvarlak + ad (rakipler gösterilmez)
            int mateCount = 0;
            if (player != null && !hiding)
            {
                foreach (PlayerIdentity id in PlayerIdentity.All)
                {
                    if (id == null || id.gameObject == player.gameObject || id.Team != player.Team) continue;
                    Vector2 at = WorldToMap(id.transform.position, r);
                    Image dot = Pool(view.mates, mateCount, view.markers, mateSprite, mateColor, view.mateSize);
                    dot.rectTransform.anchoredPosition = at;
                    Text label = PoolText(view, mateCount);
                    label.text = id.DisplayName;
                    label.rectTransform.anchoredPosition = at + new Vector2(0f, view.mateSize * 0.5f + view.nameSize * 0.6f);
                    mateCount++;
                }
            }
            Hide(view.mates, mateCount);
            for (int i = mateCount; i < view.mateNames.Count; i++) view.mateNames[i].enabled = false;
            view.halo.transform.SetAsLastSibling();
            UpdateExtras(view, r, gmS);
            // takımın para tezgâhları
            for (int i = 0; i < view.stash.Length; i++)
            {
                int id = gmS != null ? gmS.MyTeamSpots[i] : -1;
                HideSpot spot = id >= 0 ? HideSpot.ById(id) : null;
                view.stash[i].gameObject.SetActive(spot != null);
                if (spot == null) continue;
                view.stash[i].anchoredPosition = WorldToMap(spot.transform.position + spot.transform.forward * 0.6f, r);
                view.stash[i].SetAsLastSibling();
            }
            view.self.transform.SetAsLastSibling();   // kendi okum en üstte

            // Kırmızı daireler
            int circleCount = 0;
            foreach (AlertCircles.Circle c in AlertCircles.Active)
            {
                Image img = Pool(view.circles, circleCount++, view.markers, discSprite, circleColor, 10f);
                img.rectTransform.anchoredPosition = WorldToMap(c.center, r);
                float d = c.radius * 2f * pxPerMeter;
                img.rectTransform.sizeDelta = new Vector2(d, d);
                img.transform.SetAsFirstSibling();   // işaretlerin altında kalsın
            }
            Hide(view.circles, circleCount);
        }

        Image Pool(List<Image> pool, int index, RectTransform parent, Sprite sprite, Color color, float size)
        {
            while (pool.Count <= index) pool.Add(MakeMarker(parent, "Isaret", sprite, color, size));
            Image img = pool[index];
            img.enabled = true;
            return img;
        }

        Text PoolText(View view, int index)
        {
            while (view.mateNames.Count <= index)
            {
                var go = new GameObject("Ad", typeof(RectTransform), typeof(Text), typeof(Outline));
                var rt = (RectTransform)go.transform;
                rt.SetParent(view.markers, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(220f, view.nameSize * 1.6f);
                var t = go.GetComponent<Text>();
                t.font = font;
                t.fontSize = Mathf.RoundToInt(view.nameSize);
                t.fontStyle = FontStyle.Bold;
                t.alignment = TextAnchor.MiddleCenter;
                t.color = mateColor;
                t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                var o = go.GetComponent<Outline>();
                o.effectColor = new Color(0.1f, 0.08f, 0.07f, 0.95f);
                o.effectDistance = new Vector2(1.5f, -1.5f);
                view.mateNames.Add(t);
            }
            Text text = view.mateNames[index];
            text.enabled = true;
            return text;
        }

        static void Hide(List<Image> pool, int fromIndex)
        {
            for (int i = fromIndex; i < pool.Count; i++) pool[i].enabled = false;
        }

        Vector2 WorldToMap(Vector3 world, Rect r)
        {
            float u = Mathf.InverseLerp(viewMin.x, viewMax.x, world.x);
            float v = Mathf.InverseLerp(viewMin.y, viewMax.y, world.z);
            return new Vector2((u - 0.5f) * r.width, (v - 0.5f) * r.height);
        }

        // ---------- Bölge katmanı ----------

        public void RebuildZoneTexture()
        {
            if (zones == null || !zones.TryGetZoneGrid(out byte[] cells, out int cols, out int rows, out _, out _)) return;
            if (zoneTexture == null || zoneTexture.width != cols || zoneTexture.height != rows)
            {
                zoneTexture = new Texture2D(cols, rows, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,   // bölge sınırları yumuşak
                    wrapMode = TextureWrapMode.Clamp,
                    name = "BolgeKatmani"
                };
            }

            Color32[] colors = new Color32[3];
            for (int z = 0; z < 3; z++)
            {
                ZoneId id = (ZoneId)z;
                Color c = !zones.IsOpen(id) ? closedColor
                        : !zones.IsUsable(id) ? warnColor
                        : id == ZoneId.Inner ? innerColor
                        : id == ZoneId.Middle ? middleColor
                        : outerColor;
                colors[z] = c;
            }

            if (outsideCells == null || outsideCells.Length != cols * rows) outsideCells = OutsideMask(cols, rows);
            var px = new Color32[cols * rows];
            for (int i = 0; i < px.Length; i++)
                px[i] = outsideCells != null && outsideCells[i] ? new Color32(0, 0, 0, 0) : colors[Mathf.Min(cells[i], (byte)2)];
            zoneTexture.SetPixels32(px);
            zoneTexture.Apply(false);

            if (mini != null) mini.zoneImage.texture = zoneTexture;
            if (full != null) full.zoneImage.texture = zoneTexture;
            RebuildWarnTexture(cells, cols, rows);
        }

        /// <summary>
        /// Uyarı katmanı (ayrı doku, yanıp söner): kapanmak üzere olan bölge kırmızı çapraz taramalı,
        /// kapalı bölge koyu kırmızı-siyah taramalı. Açık bölgeler boş: güvenli alan net görünür.
        /// </summary>
        void RebuildWarnTexture(byte[] cells, int cols, int rows)
        {
            const int Up = 4;   // tarama çizgileri için bölge ızgarasından daha ince doku
            int w = cols * Up, h = rows * Up;
            if (warnTexture == null || warnTexture.width != w || warnTexture.height != h)
                warnTexture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "BolgeUyari" };
            var state = new int[3];   // 0 açık, 1 kapanıyor, 2 kapalı
            for (int z = 0; z < 3; z++)
            {
                ZoneId id = (ZoneId)z;
                state[z] = !zones.IsOpen(id) ? 2 : !zones.IsUsable(id) ? 1 : 0;
            }
            var warnA = new Color32(235, 40, 30, 235);
            var warnB = new Color32(235, 40, 30, 70);
            var shutA = new Color32(120, 14, 18, 200);
            var shutB = new Color32(10, 8, 8, 120);
            var none = new Color32(0, 0, 0, 0);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int ci = (y / Up) * cols + (x / Up);
                if (outsideCells != null && outsideCells[ci]) { px[y * w + x] = none; continue; }
                int st = state[Mathf.Min(cells[ci], (byte)2)];
                bool stripe = ((x + y) / 3) % 2 == 0;
                px[y * w + x] = st == 0 ? none : st == 1 ? (stripe ? warnA : warnB) : (stripe ? shutA : shutB);
            }
            warnTexture.SetPixels32(px);
            warnTexture.Apply(false);
            foreach (var v in new[] { mini, full })
                if (v != null && v.warnImage != null) v.warnImage.texture = warnTexture;
        }

        /// <summary>Test için: verilen bölge rengini döndürür (doku merkezinden değil, kuraldan).</summary>
        public Color32 ZoneTextureColorAt(Vector3 world)
        {
            if (zoneTexture == null) return default;
            int x = Mathf.Clamp(Mathf.FloorToInt(Mathf.InverseLerp(mapMin.x, mapMax.x, world.x) * zoneTexture.width), 0, zoneTexture.width - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(Mathf.InverseLerp(mapMin.y, mapMax.y, world.z) * zoneTexture.height), 0, zoneTexture.height - 1);
            return zoneTexture.GetPixel(x, y);
        }

        // ---------- Basit sprite'lar ----------

        static Sprite MakeDisc(int size, float ringWidth)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                    float a = d > 1f ? 0f : d > 1f - ringWidth ? 1f : 0.55f;
                    a *= Mathf.Clamp01((1f - d) * size * 0.5f);   // kenar yumuşatma
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Dolu daire, koyu kenarlı (renk ile çarpılınca içi renkli, kenarı siyah kalır).</summary>
        static Sprite MakeOutlinedDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                    float a = Mathf.Clamp01((1f - d) * size * 0.5f);
                    float inner = Mathf.Clamp01((0.72f - d) * size * 0.5f);
                    tex.SetPixel(x, y, new Color(inner, inner, inner, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>
        /// Yön oku: açık dolgu, koyu kenar (tasarımdaki gibi). Renkle çarpılınca dolgu renklenir, kenar koyu kalır.
        /// 4x örneklemeyle kenar yumuşatılır.
        /// </summary>
        static Sprite MakeArrow(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Vector2 a = new Vector2(size * 0.5f, size * 0.96f);   // uç (yukarı = ileri)
            Vector2 b = new Vector2(size * 0.14f, size * 0.06f);
            Vector2 c = new Vector2(size * 0.86f, size * 0.06f);
            Vector2 notch = new Vector2(size * 0.5f, size * 0.3f);
            // iç dolgu: aynı şekil, merkeze doğru küçültülmüş
            Vector2 m = (a + b + c + notch) * 0.25f;
            const float k = 0.72f;
            Vector2 ia = m + (a - m) * k, ib = m + (b - m) * k, ic = m + (c - m) * k, inotch = m + (notch - m) * k;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float outer = 0f, inner = 0f;
                    for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                    {
                        Vector2 p = new Vector2(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f);
                        if (InTri(p, a, b, notch) || InTri(p, a, notch, c)) outer += 1f / 16f;
                        if (InTri(p, ia, ib, inotch) || InTri(p, ia, inotch, ic)) inner += 1f / 16f;
                    }
                    float v = Mathf.Lerp(0.1f, 1f, inner);
                    px[y * size + x] = new Color(v, v, v, outer);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Okun altındaki yarı saydam hale: açık iç, ince açık halka.</summary>
        static Sprite MakeHalo(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                    float edge = Mathf.Clamp01((1f - d) * r);
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) * 14f);
                    px[y * size + x] = new Color(1f, 1f, 1f, edge * (0.28f + 0.45f * ring));
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>
        /// Plan görselini eski harita (sepya) tonuna çevirir: açık yerler parşömen, koyu yerler kahve.
        /// Görsel okunabilir olmasa da çalışır (RenderTexture üzerinden okunur).
        /// </summary>
        /// <summary>
        /// Bölge ızgarasında çarşının dışında kalan hücreler: plan görselinde köşeden başlayıp zemin rengindeki
        /// piksellerden yayılan dolgu (çarşının kırmızı sınır çizgisinde durur). Dış bölge rengi çarşı dışına taşmasın.
        /// </summary>
        bool[] OutsideMask(int cols, int rows)
        {
            if (planRaw == null) return null;
            var col = new Color[cols * rows];
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    int px = Mathf.Clamp(Mathf.FloorToInt((x + 0.5f) / cols * planW), 0, planW - 1);
                    int py = Mathf.Clamp(Mathf.FloorToInt((y + 0.5f) / rows * planH), 0, planH - 1);
                    col[y * cols + x] = planRaw[py * planW + px];
                }
            Color bg = col[0];
            bool Near(Color c) => Mathf.Abs(c.r - bg.r) + Mathf.Abs(c.g - bg.g) + Mathf.Abs(c.b - bg.b) < 0.12f;
            var outside = new bool[cols * rows];
            var stack = new Stack<int>();
            void Seed(int x, int y) { int i = y * cols + x; if (!outside[i] && Near(col[i])) { outside[i] = true; stack.Push(i); } }
            for (int x = 0; x < cols; x++) { Seed(x, 0); Seed(x, rows - 1); }
            for (int y = 0; y < rows; y++) { Seed(0, y); Seed(cols - 1, y); }
            while (stack.Count > 0)
            {
                int i = stack.Pop(), x = i % cols, y = i / cols;
                if (x > 0) Seed(x - 1, y);
                if (x < cols - 1) Seed(x + 1, y);
                if (y > 0) Seed(x, y - 1);
                if (y < rows - 1) Seed(x, y + 1);
            }
            return outside;
        }

        static Texture2D MakeSepia(Texture2D src, out Color[] raw, out int w, out int h)
        {
            raw = null; w = h = 0;
            if (src == null) return null;
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true) { name = "PlanSepya", wrapMode = TextureWrapMode.Clamp };
            tex.ReadPixels(new UnityEngine.Rect(0, 0, src.width, src.height), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            Color dark = new Color(0.36f, 0.29f, 0.21f), light = new Color(0.87f, 0.79f, 0.62f);
            Color[] px = tex.GetPixels(0);
            raw = (Color[])px.Clone();
            w = tex.width; h = tex.height;
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                float l = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c.r * 0.3f + c.g * 0.59f + c.b * 0.11f - 0.45f) / 0.4f));
                Color o = Color.Lerp(dark, light, l);
                o.a = c.a;
                px[i] = o;
            }
            // çarşı dışındaki krem kâğıt zemini şeffaf: kenarlardan zemin rengine benzeyen pikseller doldurulur
            Color[] src0 = raw;   // out parametresi yerel fonksiyonda kullanılamaz
            Color bg = src0[0];
            bool Near(Color c) => Mathf.Abs(c.r - bg.r) + Mathf.Abs(c.g - bg.g) + Mathf.Abs(c.b - bg.b) < 0.14f;
            var outside = new bool[px.Length];
            var stack = new Stack<int>();
            int W = w, H = h;
            void Seed(int x, int y) { int i = y * W + x; if (!outside[i] && Near(src0[i])) { outside[i] = true; stack.Push(i); } }
            for (int x = 0; x < W; x++) { Seed(x, 0); Seed(x, H - 1); }
            for (int y = 0; y < H; y++) { Seed(0, y); Seed(W - 1, y); }
            while (stack.Count > 0)
            {
                int i = stack.Pop(), x = i % W, y = i / W;
                if (x > 0) Seed(x - 1, y);
                if (x < W - 1) Seed(x + 1, y);
                if (y > 0) Seed(x, y - 1);
                if (y < H - 1) Seed(x, y + 1);
            }
            for (int i = 0; i < px.Length; i++)
                if (outside[i]) px[i] = new Color(px[i].r, px[i].g, px[i].b, 0f);
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0;
            bool pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
    }
}
