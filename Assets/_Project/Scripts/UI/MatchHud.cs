using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>
    /// Maç arayüzü — sade dil (ince krem çizgiler, küçük altın baklavalar, kutu yok; yazıların arkasında
    /// kenarı belirsiz yumuşak koyu gölge). Parçalar Resources/UI/Sade (Tools/ui_sade.py).
    /// - Üst orta: çarşı saati (09:00 açılış, 17:00 kapanış; arama süresine orantılı), altında sönen çizgi + faz adı.
    /// - Sol üst: takım (baklava işaret: yeşil çevrimiçi, gri bot; kendi adın altın).
    /// - Sol: bildirimler (sağa sönen koyu şerit + solda renkli ince çizgi + ikon). Puan gösterilmez.
    /// - Orta: "Iska" gibi kısa sonuçlar sadece yazı.
    /// - Alt orta: etkileşim (baklava tuş + yazı; işlem sürerken ince ilerleme çizgisi).
    /// - Sağ alt: mermi (altı baklava: dolu / boş) + sayı.
    /// Düzenleyicide önizleme: BuildPreview(kamera).
    /// </summary>
    public partial class MatchHud : MonoBehaviour
    {
        static readonly Color Cream = new Color(0.957f, 0.91f, 0.816f);   // F4E8D0
        static readonly Color Gold = new Color(0.84f, 0.675f, 0.33f);     // D6AC54
        static readonly Color Red = new Color(0.886f, 0.376f, 0.33f);     // E26054
        static readonly Color Green = new Color(0.43f, 0.82f, 0.47f);
        static readonly Color Grey = new Color(0.55f, 0.52f, 0.48f);
        const string S = "Sade/";

        const float NoteW = 470f, NoteH = 40f, NoteH2 = 58f, RowStep = 34f;
        const float BarW = 240f;
        static float NoteGap => SignSkin.On ? 18f : 10f;

        Canvas canvas;
        ZoneManager zones;
        bool built;

        Text timeText, phaseText;
        // saatin hemen altında bölge uyarısı: kapanış saati çarşı saatiyle ("İç bölge kapanıyor · 12:31")
        RectTransform zoneLine;
        Text zoneText;
        Image zoneMark;
        float zoneLineUntil;
        RectTransform teamList;
        Image teamShade;
        readonly List<(RectTransform row, Text name, Image mark)> rows = new List<(RectTransform, Text, Image)>();

        RectTransform prompt, keyGroup, barRoot;
        Text promptText, progressCaption;
        Image barFill, barHead;

        RectTransform ammoRoot;
        // kılık değiştirme hakkı (G, maç başına bir kez)
        RectTransform disguiseRoot;
        Text disguiseText, disguiseKey;
        Image disguiseKeyFill, disguiseKeyFrame;
        Text ammoText;
        readonly List<Image> pips = new List<Image>();

        RectTransform noteRoot, textRoot;
        // takımın para sakladığı tezgâhların üstünde ekran işareti (baklava + para + mesafe)
        readonly RectTransform[] stashMarks = new RectTransform[ScoreBoard.StashesPerTeam];
        readonly Text[] stashDist = new Text[ScoreBoard.StashesPerTeam];
        readonly CanvasGroup[] stashFade = new CanvasGroup[ScoreBoard.StashesPerTeam];

        // sürenin iki yanında oyuncu portreleri (solda kendi takımın, sağda rakip): ölünce kararır, üstünde geri sayım
        class Slot { public RectTransform root; public Image portrait, ring, shade, mark; public Text count; }
        readonly Slot[] slots = new Slot[6];
        const int SlotsPerTeam = 3;
        const float SlotSize = 58f, SlotStep = 72f, SlotFirst = 168f;
        class Item { public RectTransform rt; public Graphic[] fades; public float[] baseAlpha; public float until; public float height; }
        readonly List<Item> notes = new List<Item>(), texts = new List<Item>();
        string lastGunMsg, lastShopMsg;
        PlayerIdentity noticeIdentity;

        void Start()
        {
            if (!built) Build();
            zones = FindAnyObjectByType<ZoneManager>();
            if (zones != null)
            {
                zones.ZoneWarning += OnZoneWarning;
                zones.ZoneClosed += OnZoneClosed;
            }
        }

        void OnDestroy()
        {
            if (zones != null)
            {
                zones.ZoneWarning -= OnZoneWarning;
                zones.ZoneClosed -= OnZoneClosed;
            }
            if (noticeIdentity != null) noticeIdentity.Notice -= OnIdentityNotice;
            ClearDeath();
        }

        // ------------------------------------------------------------------ Parçalar

        static Sprite Sp(string name) => UiTheme.UiSprite(S + name);

        static Image Img(Transform parent, string name, string sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
            => UiTheme.Image(parent, name, sprite != null ? Sp(sprite) : UiTheme.FillSprite, color, anchor, pivot, pos, size);

        /// <summary>Yazı: ince, krem; altında hafif koyu gölge (kalın kontur yok).</summary>
        static Text Txt(Transform parent, string name, string text, Font font, int size, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, TextAnchor align)
        {
            var t = UiTheme.Label(parent, name, text, font, size, color, anchor, pivot, pos, box, align);
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(0f, -Mathf.Max(1.5f, size * 0.07f));
            return t;
        }

        /// <summary>Çizgiye hafif gölge (açık zeminde de seçilsin).</summary>
        static Image Shadowed(Image img)
        {
            var sh = img.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(0f, -1.5f);
            return img;
        }

        /// <summary>Harfleri açar (uGUI'de harf aralığı yok): "ARAMA" -> "A R A M A".</summary>
        static string Spaced(string s) => string.Join(" ", s.ToCharArray());

        // ------------------------------------------------------------------ Kurulum

        void Build()
        {
            built = true;
            canvas = UiTheme.MakeCanvas(transform, "MacArayuzu", 4);
            var top = new Vector2(0.5f, 1f);

            // çarşı saati
            var clock = UiTheme.Rect(canvas.transform, "Saat", top, top, new Vector2(0, -16), new Vector2(480, 100));
            Img(clock, "Golge", "Golge", new Color(1, 1, 1, 0.78f), top, top, new Vector2(0, 4), new Vector2(360, 108));
            timeText = Txt(clock, "Saat", "09:00", UiTheme.Medium, 40, Cream, top, top, new Vector2(0, -6), new Vector2(240, 50), TextAnchor.MiddleCenter);
            Shadowed(Img(clock, "Cizgi", "Cizgi", new Color(Cream.r, Cream.g, Cream.b, 0.9f), top, new Vector2(0.5f, 0.5f), new Vector2(0, -66), new Vector2(250, 4)));   // portreler çizginin iki ucunda
            foreach (float dx in new[] { -60f, 60f })
                Img(clock, "Centik", null, new Color(Cream.r, Cream.g, Cream.b, 0.55f), top, new Vector2(0.5f, 0.5f), new Vector2(dx, -66), new Vector2(1.4f, 9));
            Shadowed(Img(clock, "Baklava", "Baklava", Gold, top, new Vector2(0.5f, 0.5f), new Vector2(0, -66), new Vector2(13, 13)));
            phaseText = Txt(clock, "Faz", "", UiTheme.Semi, 13, Gold, top, top, new Vector2(0, -76), new Vector2(240, 20), TextAnchor.MiddleCenter);

            zoneLine = UiTheme.Rect(canvas.transform, "BolgeUyari", top, top, new Vector2(0, -112), new Vector2(560, 34));
            Img(zoneLine, "Golge", "Golge", new Color(1, 1, 1, 0.85f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 64));
            zoneMark = Img(zoneLine, "Baklava", "Baklava", Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-200, 0), new Vector2(10, 10));
            zoneText = Txt(zoneLine, "Yazi", "", UiTheme.Bold, 19, Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540, 30), TextAnchor.MiddleCenter);
            zoneLine.gameObject.SetActive(false);

            // portreler: saat çizgisinin iki yanında, yüz yüze
            for (int i = 0; i < slots.Length; i++)
            {
                int side = i < SlotsPerTeam ? -1 : 1, k = i % SlotsPerTeam;
                slots[i] = MakeSlot(canvas.transform, new Vector2(side * (SlotFirst + k * SlotStep), -52));
            }

            // takım
            teamList = UiTheme.Rect(canvas.transform, "TakimListesi", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0, -22), new Vector2(320, 200));
            teamShade = Img(teamList, "Golge", "Serit", new Color(1, 1, 1, 0.85f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0, 6), new Vector2(330, 120));

            // etkileşim
            prompt = UiTheme.Rect(canvas.transform, "Ipucu", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(520, 110));
            Img(prompt, "Golge", "Golge", new Color(1, 1, 1, 0.75f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(420, 120));
            progressCaption = Txt(prompt, "Aciklama", "", UiTheme.Medium, 15, new Color(Cream.r, Cream.g, Cream.b, 0.85f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -4), new Vector2(500, 22), TextAnchor.MiddleCenter);
            keyGroup = UiTheme.Rect(prompt, "Tus", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(400, 46));
            var keyFill = Img(keyGroup, "TusZemin", "Baklava", new Color(0.08f, 0.06f, 0.05f, 0.7f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(23, 0), new Vector2(46, 46));
            Shadowed(Img(keyGroup, "TusCerceve", "BaklavaCerceve", Cream, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(23, 0), new Vector2(46, 46)));
            Txt(keyGroup, "E", "E", UiTheme.Semi, 18, Cream, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(23, 1), new Vector2(30, 30), TextAnchor.MiddleCenter);
            promptText = Txt(keyGroup, "Yazi", "", UiTheme.Semi, 22, Cream, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(58, 0), new Vector2(340, 34), TextAnchor.MiddleLeft);
            barRoot = UiTheme.Rect(prompt, "Ilerleme", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -36), new Vector2(BarW, 12));
            Img(barRoot, "Ray", null, new Color(Cream.r, Cream.g, Cream.b, 0.3f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(BarW, 2));
            barFill = Shadowed(Img(barRoot, "Dolgu", null, Gold, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0, 2.4f)));
            barHead = Img(barRoot, "Uc", "Baklava", Gold, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11, 11));

            // mermi
            ammoRoot = UiTheme.Rect(canvas.transform, "Mermi", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22, 22), new Vector2(300, 100));
            Img(ammoRoot, "Golge", "Golge", new Color(1, 1, 1, 0.75f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(20, -14), new Vector2(330, 120));
            var weaponLabel = Txt(ammoRoot, "Baslik", Spaced("TABANCA"), UiTheme.Semi, 12, Gold, new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-4, 74), new Vector2(200, 18), TextAnchor.MiddleRight);
            Shadowed(Img(ammoRoot, "Cizgi", "Cizgi", new Color(Cream.r, Cream.g, Cream.b, 0.7f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-110, 60), new Vector2(230, 3)));
            for (int i = 0; i < 6; i++)
                pips.Add(Shadowed(Img(ammoRoot, "Mermi" + i, "Baklava", Cream, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-14 - (5 - i) * 30, 30), new Vector2(19, 19))));
            ammoText = Txt(ammoRoot, "Sayi", "6", UiTheme.Medium, 30, Cream, new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-14 - 6 * 30 + 4, 30), new Vector2(60, 40), TextAnchor.MiddleRight);

            BuildWeapon(weaponLabel);
            BuildMissions();

            // kılık: mermi panelinin üstünde, baklava tuş + yazı
            disguiseRoot = UiTheme.Rect(canvas.transform, "Kilik", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22, 128), new Vector2(320, 40));
            Img(disguiseRoot, "Golge", "Golge", new Color(1, 1, 1, 0.7f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(30, 0), new Vector2(330, 70));
            disguiseKeyFill = Img(disguiseRoot, "TusZemin", "Baklava", new Color(0.08f, 0.06f, 0.05f, 0.75f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-18, 0), new Vector2(34, 34));
            disguiseKeyFrame = Shadowed(Img(disguiseRoot, "TusCerceve", "BaklavaCerceve", Cream, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-18, 0), new Vector2(34, 34)));
            disguiseKey = Txt(disguiseRoot, "Tus", "G", UiTheme.Semi, 14, Cream, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-18, 1), new Vector2(24, 24), TextAnchor.MiddleCenter);
            disguiseText = Txt(disguiseRoot, "Yazi", Spaced("KILIK DEĞİŞTİR"), UiTheme.Semi, 13, Cream, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-44, 0), new Vector2(260, 24), TextAnchor.MiddleRight);

            for (int i = 0; i < stashMarks.Length; i++)
            {
                var c = new Vector2(0.5f, 0.5f);
                var rt = UiTheme.Rect(canvas.transform, "EsyaIsareti", Vector2.zero, c, Vector2.zero, new Vector2(80, 70));
                Img(rt, "Golge", "Golge", new Color(1, 1, 1, 0.6f), c, c, new Vector2(0, 4), new Vector2(90, 80));
                Img(rt, "Zemin", "Baklava", new Color(0.08f, 0.06f, 0.05f, 0.85f), c, c, new Vector2(0, 10), new Vector2(30, 30));
                Shadowed(Img(rt, "Cerceve", "BaklavaCerceve", Gold, c, c, new Vector2(0, 10), new Vector2(30, 30)));
                Txt(rt, "Ikon", UiTheme.Icon.Banknote, UiTheme.Icons, 13, Gold, c, c, new Vector2(0, 10), new Vector2(24, 24), TextAnchor.MiddleCenter);
                stashDist[i] = Txt(rt, "Mesafe", "", UiTheme.Semi, 13, Cream, c, c, new Vector2(0, -16), new Vector2(80, 20), TextAnchor.MiddleCenter);
                stashFade[i] = rt.gameObject.AddComponent<CanvasGroup>();
                stashMarks[i] = rt;
                rt.SetAsFirstSibling();   // dünya işareti, panellerin yazısının üstüne binmesin
                rt.gameObject.SetActive(false);
            }

            noteRoot = UiTheme.Rect(canvas.transform, "Bildirimler", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14, -430), new Vector2(NoteW, 300));
            textRoot = UiTheme.Rect(canvas.transform, "Yazilar", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(900, 200));
            BuildDeath();
            SkinSigns();
        }

        Slot MakeSlot(Transform parent, Vector2 pos)
        {
            var c = new Vector2(0.5f, 0.5f);
            var sl = new Slot();
            sl.root = UiTheme.Rect(parent, "Portre", new Vector2(0.5f, 1f), c, pos, new Vector2(SlotSize, SlotSize));
            Img(sl.root, "Golge", "Golge", new Color(1, 1, 1, 0.7f), c, c, new Vector2(0, -2), new Vector2(SlotSize * 1.8f, SlotSize * 1.8f));
            var mask = Img(sl.root, "Daire", "Daire", new Color(0.1f, 0.08f, 0.06f, 0.85f), c, c, Vector2.zero, new Vector2(SlotSize - 4, SlotSize - 4));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            // herkeste aynı silüet: oyun saklanma üzerine, kimin hangi karakter olduğu belli olmamalı
            sl.portrait = Img(mask.rectTransform, "Siluet", "Siluet", Cream, c, c, new Vector2(0, -3), new Vector2(SlotSize * 0.92f, SlotSize * 0.92f));
            sl.shade = Img(mask.rectTransform, "Karartma", "Daire", new Color(0.05f, 0.03f, 0.02f, 0.6f), c, c, Vector2.zero, new Vector2(SlotSize, SlotSize));
            sl.ring = Shadowed(Img(sl.root, "Halka", "HalkaInce", Cream, c, c, Vector2.zero, new Vector2(SlotSize, SlotSize)));
            sl.mark = Img(sl.root, "Isaret", "Baklava", Cream, c, c, new Vector2(0, -SlotSize / 2f - 2), new Vector2(11, 11));
            sl.count = Txt(sl.root, "Sayac", "", UiTheme.Bold, 24, Cream, c, c, new Vector2(0, 1), new Vector2(SlotSize, SlotSize), TextAnchor.MiddleCenter);
            return sl;
        }

        struct SlotData { public bool used, me, dead, bot; public float left; public Color team; }

        void SetSlot(Slot sl, SlotData d)
        {
            sl.root.gameObject.SetActive(true);
            sl.portrait.enabled = d.used;
            // ölü: kararır, kırmızı halka, üstünde kalan saniye; boş yer: sadece soluk halka
            sl.portrait.color = d.dead ? new Color(0.45f, 0.42f, 0.4f, 0.6f) : d.me ? new Color(0.92f, 0.78f, 0.45f, 0.9f) : new Color(Cream.r, Cream.g, Cream.b, 0.85f);
            sl.shade.enabled = d.dead;
            sl.count.text = d.dead ? Mathf.CeilToInt(d.left).ToString() : "";
            Color ring = !d.used ? new Color(Cream.r, Cream.g, Cream.b, 0.25f) : d.dead ? Red : d.me ? Gold : Cream;
            sl.ring.color = ring;
            sl.mark.enabled = d.used;
            sl.mark.color = d.dead ? Red : Color.Lerp(d.team, Color.white, 0.3f);
            sl.root.localScale = Vector3.one * (d.me ? 1.08f : 1f);
        }

        void UpdatePortraits(PlayerIdentity me)
        {
            TeamId mine = me != null ? me.Team : TeamId.A;
            for (int side = 0; side < 2; side++)
            {
                TeamId team = side == 0 ? mine : mine.Other();
                var list = new List<PlayerIdentity>();
                foreach (PlayerIdentity p in PlayerIdentity.All) if (p != null && p.Team == team) list.Add(p);
                // sırayla: ben (saate en yakın), oyuncular, botlar
                list.Sort((a, b) => a == me ? -1 : b == me ? 1 : a.IsBot != b.IsBot ? (a.IsBot ? 1 : -1) : a.TeamSlot.CompareTo(b.TeamSlot));
                for (int k = 0; k < SlotsPerTeam; k++)
                {
                    var d = new SlotData { team = UiTheme.TeamColor(team) };
                    if (k < list.Count)
                    {
                        var p = list[k];
                        d.used = true; d.me = p == me; d.bot = p.IsBot; d.dead = p.IsDead; d.left = p.RespawnSecondsLeft;
                    }
                    SetSlot(slots[side * SlotsPerTeam + k], d);
                }
            }
        }

        /// <summary>Düzenleyici önizlemesi: arayüzü kameraya çizilecek şekilde örnek verilerle kurar.</summary>
        public void BuildPreview(Camera cam)
        {
            if (!built) Build();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.02f;   // sahnedeki yakın duvarlar arayüzü örtmesin
            timeText.text = "12:47";
            phaseText.text = Spaced("ARAMA");
            string[] names = { "DenizArhn", "PlayerTwo", "GameDevTR" };
            for (int i = 0; i < names.Length; i++) { var r = MakeRow(i); r.name.text = names[i]; r.name.color = i == 0 ? Gold : Cream; r.mark.color = i == 2 ? Grey : Green; rows.Add(r); }
            FitTeamShade(names.Length);
            ShowZoneLine($"{GameManager.Label(ZoneId.Inner)} bölge kapanıyor  ·  12:31", Gold, 99f);
            Reward("Para bulundu!", "Rakibin parasını buldun! +100 ₺");
            Wrong("Yanlış atış!  -2");
            Say("Iska", Cream, 26);
            SetPrompt("Tezgâhı Ara", true, 0.45f, "Tezgâh aranıyor...");
            SetAmmo(4, 6);
            missionRoot.anchoredPosition = new Vector2(0, -68f - names.Length * RowStep);
            SetMission(missionRows[0], MissionId.Streak, GameManager.MissionInfo(MissionId.Streak) + "  ·  1/3", false, 0f);
            SetMission(missionRows[1], MissionId.Knife, GameManager.MissionInfo(MissionId.Knife), false, 0f);
            SetDisguise(true);
            for (int i = 0; i < 6; i++)
                SetSlot(slots[i], new SlotData
                {
                    used = i != 5, me = i == 0, dead = i == 4, left = 3.2f,
                    team = UiTheme.TeamColor(i < 3 ? TeamId.A : TeamId.B)
                });
            Animate(notes, NoteGap, true);
            Animate(texts, 6, true);
        }

        // ------------------------------------------------------------------ Bildirimler

        /// <summary>Çarşının açılışından (herkesin yerleştiği an) geçen süre (sn). Saklama ve bölge seçimi sayılmaz.</summary>
        internal static float MatchElapsed(GameManager gm)
        {
            if (gm == null || gm.Phase != GamePhase.Search || !gm.Deployed) return 0f;   // bölge seçilirken 09:00
            return Mathf.Max(0f, gm.SearchDuration - gm.TimeRemaining);
        }

        /// <summary>Çarşı saati: açılış 09:00, kapanış 17:00 (arama süresine orantılı).</summary>
        internal static string ClockAt(GameManager gm, float elapsed)
        {
            float total = gm != null ? Mathf.Max(1f, gm.SearchDuration) : 1f;
            float minutes = 9f * 60f + 8f * 60f * Mathf.Clamp01(elapsed / total);
            return $"{(int)(minutes / 60f):00}:{(int)(minutes % 60f):00}";
        }

        /// <summary>Saatin altında tek satır: uyarı altın, kapanış kırmızı.</summary>
        void ShowZoneLine(string text, Color color, float seconds)
        {
            zoneText.text = text;
            zoneText.color = color;
            zoneMark.color = color;
            float w = Mathf.Min(zoneText.preferredWidth, 520f);
            zoneMark.rectTransform.anchoredPosition = new Vector2(-w / 2f - 16f, 0);
            if (SignSkin.On) zoneText.color = SignBright;   // bordo levhada kırmızı yazı okunmaz
            SignSkin.Fit(zonePlate, "Levha_Bordo", new Vector2(-8, 0), new Vector2(w + 110f, 40f));
            zoneLine.gameObject.SetActive(true);
            zoneLineUntil = Time.time + seconds;
        }

        // Çarşı saati hızlı aktığı için "30 sn sonra" yerine kapanışın çarşı saati yazılır (saatle aynı yerde, hemen altında).
        void OnZoneWarning(ZoneId zone, float secondsLeft)
        {
            var gm = GameManager.Instance;
            string at = ClockAt(gm, MatchElapsed(gm) + secondsLeft);
            ShowZoneLine($"{GameManager.Label(zone)} bölge kapanıyor  ·  {at}", Gold, secondsLeft + 0.5f);
        }

        void OnZoneClosed(ZoneId zone) => ShowZoneLine($"{GameManager.Label(zone)} bölge kapandı", Red, 6f);

        void OnIdentityNotice(string text) => Note(UiTheme.Icon.BellRing, Cream, text);

        /// <summary>Bildirim: sağa sönen koyu şerit, solda renkli ince çizgi, ikon ve yazı (kutu yok).</summary>
        public void Note(string icon, Color color, string text) => AddNote(icon, color, text, null, Cream);

        /// <summary>Ödül: altın başlık + alt satır (puan yazılmaz).</summary>
        public void Reward(string title, string line) => AddNote(UiTheme.Icon.Gem, Gold, title, line, Gold);

        /// <summary>Yanlış atış: kırmızı.</summary>
        public void Wrong(string text) => AddNote(UiTheme.Icon.Alert, Red, text, null, Red);

        void AddNote(string icon, Color accent, string title, string sub, Color titleColor)
        {
            var rt = UiTheme.Rect(noteRoot, "Bildirim", new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(NoteW, NoteH));
            var t1 = NoteText(rt, "Baslik", title, UiTheme.Semi, 18, titleColor, 26f, out float h1);
            float h2 = 0f;
            var t2 = sub != null ? NoteText(rt, "Alt", sub, UiTheme.Body, 14, new Color(Cream.r, Cream.g, Cream.b, 0.85f), 22f, out h2) : null;
            // uzun yazı alt satıra iner, bildirim o kadar uzar
            float h = h1 + h2 + (sub != null ? NoteH2 - 48f : NoteH - 26f);
            float ty = h2 * 0.5f;
            rt.sizeDelta = new Vector2(NoteW, h);
            t1.rectTransform.anchoredPosition = new Vector2(52, ty);
            if (t2 != null) t2.rectTransform.anchoredPosition = new Vector2(52, -h1 * 0.5f);
            if (SignSkin.On) NotePlate(rt, t1, t2, h, accent == Red);
            else Img(rt, "Serit", "Serit", new Color(1, 1, 1, 0.92f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-6, 0), new Vector2(NoteW + 20, h + 22));
            Img(rt, "Cizgi", null, accent, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(10, 0), new Vector2(2, h - 8));
            SignIcon.Attach(Txt(rt, "Ikon", icon, UiTheme.Icons, 18, accent, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(32, ty), new Vector2(26, 26), TextAnchor.MiddleCenter), 30);
            t1.transform.SetAsLastSibling();
            if (t2 != null) t2.transform.SetAsLastSibling();
            Add(notes, rt, h, 5f, 4, NoteGap);
        }

        static Text NoteText(Transform parent, string name, string text, Font font, int size, Color color, float lineHeight, out float height)
        {
            var left = new Vector2(0f, 0.5f);
            var t = Txt(parent, name, text, font, size, color, left, left, Vector2.zero, new Vector2(NoteW - 60, lineHeight), TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            height = Mathf.Max(lineHeight, t.preferredHeight + 2f);
            t.rectTransform.sizeDelta = new Vector2(NoteW - 60, height);
            return t;
        }

        /// <summary>Sol sütun yukarıdan aşağı: takım, görevler, dilenci ipuçları (MatchFeedback), bildirimler. İpuçları buradan başlar.</summary>
        internal float HintTop { get; private set; } = -320f;
        /// <summary>İpuçlarının kapladığı yükseklik (MatchFeedback yazar); bildirimler altından başlar.</summary>
        internal float HintHeight { get; set; }
        /// <summary>Dilenci konuşurken "Iska" gibi yazılar altyazının üstüne çıkar.</summary>
        internal bool DialogOpen { get; set; }

        void LayoutLeft()
        {
            float bottom = missionRoot.gameObject.activeSelf ? missionRoot.anchoredPosition.y - missionRoot.sizeDelta.y : -22f - teamShade.rectTransform.sizeDelta.y;
            HintTop = bottom - (SignSkin.On ? 26f : 14f);
            float usual = -((RectTransform)canvas.transform).rect.height * 0.5f + 110f;
            noteRoot.anchoredPosition = new Vector2(14, Mathf.Min(usual, HintTop - (HintHeight > 0f ? HintHeight + 14f : 4f)));
            textRoot.anchoredPosition = new Vector2(0, DialogOpen ? -30f : -150f);
        }

        /// <summary>Kısa sonuç (ör. "Iska"): sadece yazı, arkasında yumuşak gölge.</summary>
        public void Say(string text, Color color, int size)
        {
            var rt = UiTheme.Rect(textRoot, "Yazi", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(900, size + 14));
            var t = Txt(rt, "Yazi", text, UiTheme.Semi, size, color, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, size + 14), TextAnchor.MiddleCenter);
            var sh = Img(rt, "Golge", "Golge", new Color(1, 1, 1, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(t.preferredWidth + 90, size + 36));
            sh.transform.SetAsFirstSibling();
            Add(texts, rt, size + 14, 2.5f, 3, 6f);
        }

        /// <summary>Yeni satır en alta eklenir: eskiler yerinde kalır, hiçbir anda üst üste binmez.</summary>
        void Add(List<Item> list, RectTransform rt, float h, float life, int max, float gap)
        {
            if (list.Count > 0)
            {
                Item last = list[list.Count - 1];
                rt.anchoredPosition = new Vector2(0, last.rt.anchoredPosition.y - last.height - gap);
            }
            var g = rt.GetComponentsInChildren<Graphic>();
            var a = new float[g.Length];
            for (int i = 0; i < g.Length; i++) a[i] = 1f;
            list.Add(new Item { rt = rt, fades = g, baseAlpha = a, until = Time.time + life, height = h });
            while (list.Count > max) { DestroySafe(list[0].rt.gameObject); list.RemoveAt(0); }
        }

        static void DestroySafe(GameObject go)
        {
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }

        static void Animate(List<Item> list, float gap, bool snap = false)
        {
            float y = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var it = list[i];
                float left = it.until - Time.time;
                if (!snap && left <= 0) { Destroy(it.rt.gameObject); list.RemoveAt(i); i--; continue; }
                if (!snap)
                {
                    float a = Mathf.Clamp01(left / 0.5f);
                    foreach (var g in it.fades) if (g != null) g.canvasRenderer.SetAlpha(a);
                }
                var target = new Vector2(0, -y);
                it.rt.anchoredPosition = snap ? target : Vector2.Lerp(it.rt.anchoredPosition, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
                y += it.height + gap;
            }
        }

        void UpdateMessages(PlayerIdentity me)
        {
            if (me != noticeIdentity)
            {
                if (noticeIdentity != null) noticeIdentity.Notice -= OnIdentityNotice;
                noticeIdentity = me;
                if (me != null) me.Notice += OnIdentityNotice;
            }
            var gun = me != null ? me.GetComponent<Revolver>() : null;
            var it = me != null ? me.GetComponent<PlayerInteractor>() : null;

            string g = gun != null ? gun.Message : null;
            if (g != lastGunMsg)
            {
                lastGunMsg = g;
                if (!string.IsNullOrEmpty(g))
                {
                    if (g.StartsWith("Doğru")) Reward("Doğru kişi!", $"Rakibi {(g.Contains("bıçak") ? "bıçakladın" : "vurdun")}.  +{ScoreBoard.HitPoints}");
                    else if (g.StartsWith("Yanlış")) Wrong($"{(g.Contains("harita") ? "Yanlış atış" : "Yanlış kişi")}!  {ScoreBoard.WrongHitPoints}");
                    else if (g.StartsWith("Güvenlik") || g.StartsWith("Yelek")) Note(UiTheme.Icon.Shield, Gold, g);
                    else if (g.StartsWith("Iska")) Say("Iska", Cream, 26);
                    else Note(UiTheme.Icon.Crosshair, Cream, g);
                }
            }
            string s = it != null ? it.Message : null;
            if (s != lastShopMsg)
            {
                lastShopMsg = s;
                if (!string.IsNullOrEmpty(s) && !s.StartsWith("Dilenci:"))   // dilenci sözü MatchFeedback'te (konuşma şeridi)
                {
                    if (s.Contains("rakibe görünüyor")) Note(UiTheme.Icon.Alert, Red, s);
                    else if (s.Contains("buldun")) Reward("Para bulundu!", s);
                    else if (s.Contains("soydun")) Reward("Soygun tamam!", s);
                    else Note(UiTheme.Icon.Store, Cream, s);
                }
            }
            Animate(notes, NoteGap);
            Animate(texts, 6);
        }

        // ------------------------------------------------------------------ Güncelleme

        void Update()
        {
            if (canvas == null || !Application.isPlaying) return;
            GameManager gm = GameManager.Instance;
            bool inMatch = gm != null && gm.Phase == GamePhase.Search;   // saklama fazında ekran tamamen harita (MapUI.Hide)
            if (canvas.enabled != inMatch) canvas.enabled = inMatch;
            UpdateDeath(inMatch ? PlayerIdentity.Local : null);   // maç ölüyken biterse etkiler kapansın
            if (!inMatch) return;
            PlayerIdentity me = PlayerIdentity.Local;

            // çarşı saati: yerleşince 09:00, arama sonu 17:00
            float t = Mathf.Max(0f, gm.TimeRemaining);
            timeText.text = ClockAt(gm, MatchElapsed(gm));
            if (zoneLine.gameObject.activeSelf && Time.time > zoneLineUntil) zoneLine.gameObject.SetActive(false);
            bool late = t < 30f && gm.Phase == GamePhase.Search;
            timeText.color = late ? Red : Cream;
            phaseText.text = Spaced("ARAMA");

            UpdateTeamList(me);
            UpdatePortraits(me);
            LayoutLeft();
            UpdateMessages(me);
            UpdatePrompt(me);
            UpdateAmmo(me);
            UpdateDisguise(me);
            UpdateStashMarks(me);
        }

        /// <summary>Takımın para sakladığı tezgâhın üstünde işaret: ekranda, mesafeyle.</summary>
        void UpdateStashMarks(PlayerIdentity me)
        {
            var gm = GameManager.Instance;
            Camera cam = Camera.main;
            var canvasRt = (RectTransform)canvas.transform;
            for (int i = 0; i < stashMarks.Length; i++)
            {
                int id = gm != null ? gm.MyTeamSpots[i] : -1;
                HideSpot spot = id >= 0 ? HideSpot.ById(id) : null;
                bool on = spot != null && cam != null && me != null;
                Vector3 sp = default;
                if (on)
                {
                    Vector3 world = spot.transform.position + Vector3.up * 4.7f;   // tabelanın üstü
                    sp = cam.WorldToScreenPoint(world);
                    on = sp.z > 0.3f;
                }
                stashMarks[i].gameObject.SetActive(on);
                if (!on) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out Vector2 local);
                stashMarks[i].anchoredPosition = local + canvasRt.rect.size * 0.5f;
                float dist = Vector3.Distance(me.transform.position, spot.transform.position);
                stashDist[i].text = $"{dist:0} m";
                // uzaktakiler soluk ve küçük, yakındakiler belirgin
                stashFade[i].alpha = Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(15f, 80f, dist));
                stashMarks[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.7f, Mathf.InverseLerp(15f, 80f, dist));
            }
        }

        void SetDisguise(bool available)
        {
            Color c = available ? Cream : new Color(Cream.r, Cream.g, Cream.b, 0.4f);
            disguiseText.text = Spaced(available ? "KILIK DEĞİŞTİR" : "KILIK KULLANILDI");
            disguiseText.color = available ? Cream : c;
            disguiseKey.color = c;
            disguiseKeyFrame.color = available ? Gold : c;
            disguiseKeyFill.color = SignSkin.On ? new Color(1, 1, 1, available ? 1f : 0.45f) : new Color(0.08f, 0.06f, 0.05f, available ? 0.75f : 0.4f);
        }

        void UpdateDisguise(PlayerIdentity me)
        {
            disguiseRoot.gameObject.SetActive(me != null);
            if (me != null) SetDisguise(!me.DisguiseUsed);
        }

        (RectTransform row, Text name, Image mark) MakeRow(int i)
        {
            var row = UiTheme.Rect(teamList, "Oyuncu", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0, -12 - i * RowStep), new Vector2(300, RowStep));
            var mark = Shadowed(Img(row, "Isaret", "Baklava", Green, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(32, 0), new Vector2(11, 11)));
            var name = Txt(row, "Ad", "", UiTheme.Medium, 19, Cream, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(48, 0), new Vector2(240, 28), TextAnchor.MiddleLeft);
            return (row, name, mark);
        }

        void FitTeamShade(int count)
        {
            teamShade.gameObject.SetActive(count > 0);
            teamShade.rectTransform.sizeDelta = new Vector2(330, count * RowStep + 40);
            teamPlate.gameObject.SetActive(count > 0);
            SignSkin.Fit(teamPlate, "PanoK_Ceviz", new Vector2(9, -4), new Vector2(255, count * RowStep + 16));
        }

        void UpdateTeamList(PlayerIdentity me)
        {
            var list = new List<PlayerIdentity>();
            if (me != null)
                foreach (PlayerIdentity p in PlayerIdentity.All)
                    if (p != null && p.Team == me.Team) list.Add(p);
            list.Sort((a, b) => a == me ? -1 : b == me ? 1 : a.IsBot != b.IsBot ? (a.IsBot ? 1 : -1) : a.TeamSlot.CompareTo(b.TeamSlot));
            while (rows.Count < list.Count) rows.Add(MakeRow(rows.Count));
            for (int i = 0; i < rows.Count; i++)
            {
                bool on = i < list.Count;
                rows[i].row.gameObject.SetActive(on);
                if (!on) continue;
                rows[i].name.text = list[i].DisplayName;
                rows[i].name.color = list[i] == me ? Gold : Cream;
                rows[i].mark.color = list[i].IsBot ? Grey : Green;
            }
            FitTeamShade(list.Count);
            UpdateMissions(me, list.Count);
        }

        void SetPrompt(string label, bool busy, float progress, string caption)
        {
            promptText.text = label;
            // tuş + yazı grubu ortalanır
            float w = 58f + Mathf.Min(promptText.preferredWidth, 340f);
            keyGroup.sizeDelta = new Vector2(w, 46);
            SignSkin.Fit(promptPlate, "Levha_Ceviz", Vector2.zero, new Vector2(w + 70f, 54f));
            barRoot.gameObject.SetActive(busy);
            progressCaption.gameObject.SetActive(busy);
            if (!busy) return;
            float fw = BarW * Mathf.Clamp01(progress);
            barFill.rectTransform.sizeDelta = new Vector2(fw, 2.4f);
            barHead.rectTransform.anchoredPosition = new Vector2(fw, 0);
            progressCaption.text = caption;
        }

        void UpdatePrompt(PlayerIdentity me)
        {
            PlayerInteractor it = me != null ? me.GetComponent<PlayerInteractor>() : null;
            bool choosing = LocalMatchFlow.IsChoosingZone;
            bool busy = it != null && it.InProgress;
            bool canAct = it != null && !busy && it.ActionLabel != null && !choosing;
            prompt.gameObject.SetActive(busy || canAct);
            if (busy) SetPrompt("İptal Et", true, it.Progress01, it.ProgressText);
            else if (canAct) SetPrompt(it.ActionLabel, false, 0, null);
        }

        void SetAmmo(int ammo, int max)
        {
            for (int i = 0; i < pips.Count; i++)
            {
                bool exists = i >= pips.Count - max;
                pips[i].gameObject.SetActive(exists);
                // sağdan sola: dolu mermiler solda, boşlar sağda
                int idx = i - (pips.Count - max);
                bool loaded = idx < ammo;
                pips[i].sprite = Sp(loaded ? "Baklava" : "BaklavaCerceve");
                pips[i].color = ammo == 0 ? Red : Cream;
            }
            ammoText.text = ammo.ToString();
            ammoText.color = ammo == 0 ? Red : Cream;
        }

        void UpdateAmmo(PlayerIdentity me)
        {
            var gun = me != null ? me.GetComponent<Revolver>() : null;
            ammoRoot.gameObject.SetActive(gun != null);
            if (gun == null) return;
            SetAmmo(gun.Ammo, Mathf.Min(gun.MaxAmmo, pips.Count));
            SetWeapon(gun.KnifeOut);
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
