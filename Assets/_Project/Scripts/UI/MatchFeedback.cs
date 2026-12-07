using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>
    /// Maç içi geri bildirim (playtest sonrası), aynı sade görsel dil:
    /// - Anons: bölge kapanırken ekranın üst ortasında büyük şerit + gong (Resources/Ses/Anons_* varsa sesli anons).
    /// - Bölge oku: bulunduğun bölge kapanıyorsa ya da kapandıysa, açık bölgeye giden yolu gösteren ok + mesafe.
    /// - Takım bildirimleri: para bulundu, para arabası, takım arkadaşı vurdu / vuruldu, dilenci ipucu.
    /// - İsabet işareti ve sesi, mermi kutusu sesi, vurulunca kırmızı flaş.
    /// - Dilenci: yakınındayken "E · Dilenciyle konuş".
    /// </summary>
    public partial class MatchFeedback : MonoBehaviour
    {
        static readonly Color Cream = UiTheme.Cream, Gold = UiTheme.Gold;
        static readonly Color Red = new Color(0.86f, 0.22f, 0.2f);
        const string S = "Sade/";

        Canvas canvas;
        ZoneManager zones;
        GameManager gmBound;
        MatchHud hud;

        // anons şeridi
        RectTransform banner;
        Text bannerTitle, bannerSub;
        Image bannerMark;
        CanvasGroup bannerFade;
        readonly Queue<(string title, string sub, Color color)> bannerQueue = new Queue<(string, string, Color)>();
        float bannerUntil;

        // bölge oku
        RectTransform arrowRoot, arrow;
        Text arrowText;
        float nextPath;
        Vector3 arrowTarget;
        bool arrowOn;
        NavMeshPath path;   // Start'ta oluşturulur (alan başlatıcısında olmaz)

        // isabet
        RectTransform hit;
        Image[] hitLines;
        float hitUntil;

        // vurulma flaşı
        Image flash;
        bool wasDead;

        // dilenci
        RectTransform beggarPrompt;

        // dilenci konuşması: alt ortada altyazı gibi (ad + daktilo yazısı); bitince solda kalıcı ipucu olur
        RectTransform dialog;
        CanvasGroup dialogFade;
        Text dialogName, dialogText;
        string dialogFull;
        float dialogStart, dialogUntil;
        bool dialogToHint;
        RectTransform hintRoot;
        readonly List<RectTransform> hints = new List<RectTransform>();
        GamePhase lastPhase = GamePhase.Lobby;

        void Start()
        {
            path = new NavMeshPath();
            canvas = UiTheme.MakeCanvas(transform, "Geribildirim", 6);
            hud = GetComponent<MatchHud>();
            Build();
            zones = FindAnyObjectByType<ZoneManager>();
            if (zones != null)
            {
                zones.ZoneWarning += OnZoneWarning;
                zones.ZoneClosed += OnZoneClosed;
            }
            Revolver.LocalShotResult += OnShotResult;
        }

        void OnDestroy()
        {
            if (zones != null)
            {
                zones.ZoneWarning -= OnZoneWarning;
                zones.ZoneClosed -= OnZoneClosed;
            }
            Revolver.LocalShotResult -= OnShotResult;
            Bind(null);
        }

        void Bind(GameManager gm)
        {
            if (gm == gmBound) return;
            if (gmBound != null)
            {
                gmBound.TeamEvent -= OnTeamEvent;
                gmBound.AmmoPicked -= OnAmmoPicked;
                gmBound.LocalMessage -= OnLocalMessage;
            }
            gmBound = gm;
            if (gmBound != null)
            {
                gmBound.TeamEvent += OnTeamEvent;
                gmBound.AmmoPicked += OnAmmoPicked;
                gmBound.LocalMessage += OnLocalMessage;
            }
        }

        /// <summary>Türkçe büyük harf (i → İ, ı → I).</summary>
        static string Upper(string s) => s.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant();

        static Sprite Sp(string name) => UiTheme.UiSprite(S + name);

        Image Img(Transform parent, string name, string sprite, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var img = UiTheme.Image(parent, name, sprite != null ? Sp(sprite) : UiTheme.FillSprite, color, anchor, new Vector2(0.5f, 0.5f), pos, size);
            img.raycastTarget = false;
            return img;
        }

        Text Txt(Transform parent, string name, string text, Font font, int size, Color color, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var t = UiTheme.Label(parent, name, text, font, size, color, anchor, new Vector2(0.5f, 0.5f), pos, box, TextAnchor.MiddleCenter);
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(0f, -Mathf.Max(1.5f, size * 0.07f));
            var ol = t.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.55f);
            ol.effectDistance = new Vector2(1.2f, -1.2f);
            t.raycastTarget = false;
            return t;
        }

        void Build()
        {
            var top = new Vector2(0.5f, 1f);
            var mid = new Vector2(0.5f, 0.5f);

            // vurulma flaşı (tam ekran, kenarlarda yoğun)
            flash = Img(canvas.transform, "Flas", "Vinyet", new Color(0.8f, 0.05f, 0.05f, 0f), mid, Vector2.zero, new Vector2(2400, 1400));

            // anons şeridi
            banner = UiTheme.Rect(canvas.transform, "Anons", top, top, new Vector2(0, -205), new Vector2(1000, 110));
            bannerFade = banner.gameObject.AddComponent<CanvasGroup>();
            Img(banner, "Golge", "Golge", new Color(1, 1, 1, 0.9f), mid, new Vector2(0, 0), new Vector2(980, 170));
            bannerTitle = Txt(banner, "Baslik", "", UiTheme.Bold, 34, Gold, mid, new Vector2(0, 18), new Vector2(1000, 46));
            bannerMark = Img(banner, "Baklava", "Baklava", Gold, mid, new Vector2(0, -10), new Vector2(12, 12));
            Img(banner, "Cizgi", "Cizgi", new Color(Cream.r, Cream.g, Cream.b, 0.8f), mid, new Vector2(0, -10), new Vector2(420, 3)).transform.SetSiblingIndex(2);
            bannerSub = Txt(banner, "Alt", "", UiTheme.Semi, 20, Cream, mid, new Vector2(0, -34), new Vector2(1000, 30));
            banner.gameObject.SetActive(false);

            // bölge oku
            arrowRoot = UiTheme.Rect(canvas.transform, "BolgeOku", top, top, new Vector2(0, -300), new Vector2(300, 120));
            Img(arrowRoot, "Golge", "Golge", new Color(1, 1, 1, 0.75f), mid, new Vector2(0, 0), new Vector2(300, 150));
            arrow = UiTheme.Rect(arrowRoot, "Ok", mid, mid, new Vector2(0, 14), new Vector2(60, 60));
            Img(arrow, "Govde", null, Red, mid, new Vector2(0, -6), new Vector2(7, 34));
            var l = Img(arrow, "Sol", null, Red, mid, new Vector2(-8, 12), new Vector2(7, 26)); l.rectTransform.localRotation = Quaternion.Euler(0, 0, -40);
            var r = Img(arrow, "Sag", null, Red, mid, new Vector2(8, 12), new Vector2(7, 26)); r.rectTransform.localRotation = Quaternion.Euler(0, 0, 40);
            foreach (var g in arrow.GetComponentsInChildren<Image>()) { var o = g.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.7f); o.effectDistance = new Vector2(2, -2); }
            arrowText = Txt(arrowRoot, "Yazi", "", UiTheme.Bold, 18, Red, mid, new Vector2(0, -34), new Vector2(300, 26));
            arrowRoot.gameObject.SetActive(false);

            // isabet işareti
            hit = UiTheme.Rect(canvas.transform, "Isabet", mid, mid, Vector2.zero, new Vector2(60, 60));
            hitLines = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + 90f * i;
                Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                hitLines[i] = Img(hit, "Cizgi", null, Color.white, mid, dir * 15f, new Vector2(3.5f, 13f));
                hitLines[i].rectTransform.localRotation = Quaternion.Euler(0, 0, a - 90f);
                var o = hitLines[i].gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.6f); o.effectDistance = new Vector2(1, -1);
            }
            hit.gameObject.SetActive(false);

            // dilenci
            beggarPrompt = UiTheme.Rect(canvas.transform, "Dilenci", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 190), new Vector2(460, 60));
            Img(beggarPrompt, "Golge", "Golge", new Color(1, 1, 1, 0.75f), mid, Vector2.zero, new Vector2(460, 90));
            Img(beggarPrompt, "TusZemin", "Baklava", new Color(0.08f, 0.06f, 0.05f, 0.7f), mid, new Vector2(-150, 0), new Vector2(46, 46));
            Img(beggarPrompt, "TusCerceve", "BaklavaCerceve", Cream, mid, new Vector2(-150, 0), new Vector2(46, 46));
            Txt(beggarPrompt, "E", "E", UiTheme.Semi, 18, Cream, mid, new Vector2(-150, 1), new Vector2(30, 30));
            Txt(beggarPrompt, "Yazi", "Dilenciyle konuş", UiTheme.Semi, 22, Cream, mid, new Vector2(30, 0), new Vector2(320, 34));
            beggarPrompt.gameObject.SetActive(false);

            // dilenci konuşması: alt ortada geniş koyu şerit, solda altın baklava + ad, altında söz (daktilo)
            var bottom = new Vector2(0.5f, 0f);
            dialog = UiTheme.Rect(canvas.transform, "DilenciKonusma", bottom, bottom, new Vector2(0, 260), new Vector2(1100, 130));
            dialogFade = dialog.gameObject.AddComponent<CanvasGroup>();
            Img(dialog, "Golge", "Golge", new Color(1, 1, 1, 0.95f), mid, Vector2.zero, new Vector2(1250, 210));
            Img(dialog, "Serit", "Cizgi", new Color(Gold.r, Gold.g, Gold.b, 0.85f), mid, new Vector2(0, 52), new Vector2(760, 2.5f));
            Img(dialog, "SeritAlt", "Cizgi", new Color(Gold.r, Gold.g, Gold.b, 0.5f), mid, new Vector2(0, -58), new Vector2(560, 2f));
            Img(dialog, "Baklava", "Baklava", Gold, mid, new Vector2(0, 52), new Vector2(14, 14));
            dialogName = Txt(dialog, "Ad", "D İ L E N C İ", UiTheme.Bold, 17, Gold, mid, new Vector2(0, 30), new Vector2(600, 26));
            dialogText = Txt(dialog, "Soz", "", UiTheme.Medium, 25, Cream, mid, new Vector2(0, -12), new Vector2(1060, 70));
            dialogText.horizontalOverflow = HorizontalWrapMode.Wrap;
            dialogText.verticalOverflow = VerticalWrapMode.Overflow;
            dialogText.lineSpacing = 1.1f;
            dialog.gameObject.SetActive(false);

            // kalıcı ipuçları (sol, takım listesinin altında); yeni maçta silinir
            hintRoot = UiTheme.Rect(canvas.transform, "Ipuclari", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18, -300), new Vector2(420, 300));
            SkinSigns();
        }

        /// <summary>Dilencinin sözü: altyazı gibi, harf harf yazılır; bitince (isteğe göre) sola ipucu olarak düşer.</summary>
        void ShowDialog(string speaker, string text, bool keepAsHint)
        {
            if (dialog.gameObject.activeSelf && dialogToHint && dialogFull != null) AddHint(dialogFull);   // öncekini kaybetme
            dialogName.text = string.Join(" ", Upper(speaker).ToCharArray());
            dialogFull = text;
            dialogText.text = "";
            dialogStart = Time.time;
            dialogUntil = Time.time + Mathf.Clamp(text.Length / 32f, 2.5f, 6f) + 3.2f;
            dialogToHint = keepAsHint;
            dialog.gameObject.SetActive(true);
        }

        void UpdateDialog()
        {
            if (hud != null) hud.DialogOpen = dialog.gameObject.activeSelf && !EconomyHud.ShopOpen;
            if (!dialog.gameObject.activeSelf) return;
            if (EconomyHud.ShopOpen)   // satıcı paneliyle aynı yerde: panel kapanınca baştan söyler
            {
                dialogUntil += Time.time - dialogStart;
                dialogStart = Time.time;
                dialogFade.alpha = 0f;
                return;
            }
            float t = Time.time - dialogStart;
            int n = Mathf.Min(dialogFull.Length, Mathf.FloorToInt(t * 45f));
            dialogText.text = dialogFull.Substring(0, n);
            float left = dialogUntil - Time.time;
            dialogFade.alpha = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01(left / 0.6f);
            dialog.anchoredPosition = new Vector2(0, 260 - 14f * (1f - Mathf.Clamp01(t / 0.3f)));
            if (left <= 0f)
            {
                dialog.gameObject.SetActive(false);
                if (dialogToHint) AddHint(dialogFull);
            }
        }

        /// <summary>Solda kalıcı ipucu satırı (en fazla 3, en yeni üstte).</summary>
        void AddHint(string text)
        {
            var top = new Vector2(0f, 1f);
            var rt = UiTheme.Rect(hintRoot, "Ipucu", top, top, Vector2.zero, new Vector2(420, 66));
            UiTheme.Image(rt, "Serit", UiTheme.UiSprite(S + "Serit"), new Color(1, 1, 1, 0.85f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-12, 0), new Vector2(440, 74)).raycastTarget = false;
            UiTheme.Image(rt, "Cizgi", UiTheme.FillSprite, Gold, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4, 0), new Vector2(2, 52)).raycastTarget = false;
            var head = UiTheme.Label(rt, "Baslik", "İ P U C U", UiTheme.Bold, 11, Gold, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16, -4), new Vector2(380, 16), TextAnchor.UpperLeft);
            head.raycastTarget = false;
            var body = UiTheme.Label(rt, "Yazi", text.Trim('"'), UiTheme.Medium, 14, Cream, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16, -20), new Vector2(392, 44), TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.raycastTarget = false;
            var sh = body.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(0, -1.5f);
            float bodyH = Mathf.Max(36f, body.preferredHeight);
            rt.sizeDelta = new Vector2(420, 26f + bodyH);
            body.rectTransform.sizeDelta = new Vector2(392, bodyH);
            ((RectTransform)rt.Find("Serit")).sizeDelta = new Vector2(440, 34f + bodyH);
            ((RectTransform)rt.Find("Cizgi")).sizeDelta = new Vector2(2, 14f + bodyH);
            if (SignSkin.On)
            {
                rt.Find("Serit").GetComponent<Image>().enabled = false;
                SignSkin.Plate(rt, "PanoK_Ceviz", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-9, 0), new Vector2(421, 36f + bodyH));
                ((RectTransform)rt.Find("Cizgi")).anchoredPosition = new Vector2(8, 0);
            }
            hints.Insert(0, rt);
            while (hints.Count > 3) { Destroy(hints[hints.Count - 1].gameObject); hints.RemoveAt(hints.Count - 1); }
            float y = 0f;
            foreach (var h in hints) { h.anchoredPosition = new Vector2(0, -y); y += h.sizeDelta.y + (SignSkin.On ? 20f : 12f); }
            if (hud != null) hud.HintHeight = y - 12f;
        }

        void ClearHints()
        {
            foreach (var h in hints) if (h != null) Destroy(h.gameObject);
            hints.Clear();
            if (hud != null) hud.HintHeight = 0f;
        }

        /// <summary>Dilencinin kısa cevapları ("Bildiğimi söyledim..."): konuşma şeridinde, ipucu olmadan.</summary>
        void OnLocalMessage(string msg)
        {
            if (string.IsNullOrEmpty(msg) || !msg.StartsWith("Dilenci:")) return;
            ShowDialog("Dilenci", msg.Substring("Dilenci:".Length).Trim(), false);
        }

        // ------------------------------------------------------------------ Anons

        void Banner(string title, string sub, Color color)
        {
            bannerQueue.Enqueue((title, sub, color));
            if (!banner.gameObject.activeSelf) NextBanner();
        }

        void NextBanner()
        {
            if (bannerQueue.Count == 0) { banner.gameObject.SetActive(false); return; }
            var b = bannerQueue.Dequeue();
            bannerTitle.text = b.title;
            bannerTitle.color = b.color;
            bannerMark.color = b.color;
            bannerPlate.sprite = UiTheme.SignSprite(b.color == Red ? "Pano_Bordo" : "Pano_Ceviz");
            if (SignSkin.On) bannerTitle.color = UiTheme.Hex("FFE2A0");
            bannerSub.text = b.sub ?? "";
            banner.gameObject.SetActive(true);
            bannerUntil = Time.time + 3.6f;
        }

        void OnZoneWarning(ZoneId zone, float secondsLeft)
        {
            var gm = GameManager.Instance;
            string at = MatchHud.ClockAt(gm, MatchHud.MatchElapsed(gm) + secondsLeft);
            Announce(zone, false);
            Banner($"DİKKAT  ·  {Upper(GameManager.Label(zone))} BÖLGE KAPANIYOR",
                   $"Kepenkler {at}'de iniyor. Açık bölgeye geçin.", Red);
        }

        void OnZoneClosed(ZoneId zone)
        {
            Announce(zone, true);
            Banner($"{Upper(GameManager.Label(zone))} BÖLGE KAPANDI", "Kepenkler indi; o bölgedeki paralar kayboldu.", Red);
        }

        /// <summary>Sesli anons kaydı varsa onu, yoksa gong çalar.</summary>
        static void Announce(ZoneId zone, bool closed)
        {
            string z = zone == ZoneId.Inner ? "Ic" : zone == ZoneId.Middle ? "Orta" : "Dis";
            var voice = Sfx.Recorded($"Anons_{z}_{(closed ? "Kapandi" : "Uyari")}");
            Sfx.Play2D(Sfx.Gong, 0.9f, closed ? 0.85f : 1f);
            if (voice != null) Sfx.Play2D(voice, 1f);
        }

        void OnTeamEvent(int kind, string title, string sub)
        {
            if (kind == GameManager.EventHint)
            {
                Sfx.Play2D(Sfx.Ipucu, 0.8f);
                ShowDialog(title, sub ?? "", true);
                return;
            }
            Color c = kind == GameManager.EventBad ? Red : kind == GameManager.EventInfo ? Cream : Gold;
            Banner(title, sub, c);
            Sfx.Play2D(kind == GameManager.EventBad ? Sfx.KotuHaber : kind == GameManager.EventInfo ? Sfx.Ipucu : Sfx.EsyaBulundu, 0.8f);
            if (hud != null)
            {
                if (kind == GameManager.EventGood) hud.Reward(title, sub);
                else if (kind == GameManager.EventBad) hud.Wrong(sub != null ? $"{title} {sub}" : title);
                else hud.Note(kind == GameManager.EventInfo ? UiTheme.Icon.Cart : UiTheme.Icon.Scroll, Gold, kind == GameManager.EventInfo ? title : sub ?? title);
            }
        }

        void OnAmmoPicked(int added)
        {
            Sfx.Play2D(Sfx.Toplama, 0.8f);
            if (hud != null) hud.Note(UiTheme.Icon.Crosshair, Gold, $"+{added} mermi");
        }

        void OnShotResult(int result)
        {
            if (result == 0) return;
            bool kill = result == 2;
            foreach (var l in hitLines) l.color = kill ? Red : Color.white;
            hit.localScale = Vector3.one * (kill ? 1.5f : 1.1f);
            hit.gameObject.SetActive(true);
            hitUntil = Time.time + (kill ? 0.5f : 0.25f);
            Sfx.Play2D(kill ? Sfx.Vurus : Sfx.Isabet, kill ? 0.9f : 0.6f);
            if (kill) ThirdPersonCamera.Kick(1.2f);
        }

        // ------------------------------------------------------------------ Güncelleme

        void Update()
        {
            var gm = GameManager.Instance;
            Bind(gm);
            bool inMatch = gm != null && (gm.Phase == GamePhase.Hide || gm.Phase == GamePhase.Search);
            if (canvas.enabled != inMatch) canvas.enabled = inMatch;
            if (!inMatch) { bannerQueue.Clear(); banner.gameObject.SetActive(false); dialog.gameObject.SetActive(false); return; }
            var me = PlayerIdentity.Local;

            // anons
            if (banner.gameObject.activeSelf && me != null && me.IsDead)
            {
                bannerUntil += Time.deltaTime;   // "ÖLDÜN" yazısının üstüne binmesin, yeniden doğunca sürer
                bannerFade.alpha = 0f;
            }
            else if (banner.gameObject.activeSelf)
            {
                float left = bannerUntil - Time.time;
                float shown = 3.6f - left;
                bannerFade.alpha = Mathf.Clamp01(shown / 0.2f) * Mathf.Clamp01(left / 0.5f);
                banner.localScale = Vector3.one * Mathf.Lerp(1.08f, 1f, Mathf.Clamp01(shown / 0.25f));
                if (left <= 0f) NextBanner();
            }

            // isabet
            if (hit.gameObject.activeSelf)
            {
                float left = hitUntil - Time.time;
                hit.localScale = Vector3.Lerp(hit.localScale, Vector3.one, 1f - Mathf.Exp(-14f * Time.deltaTime));
                foreach (var l in hitLines) { var c = l.color; c.a = Mathf.Clamp01(left / 0.15f); l.color = c; }
                if (left <= 0f) hit.gameObject.SetActive(false);
            }

            // vurulma flaşı
            bool dead = me != null && me.IsDead;
            if (dead && !wasDead) { flash.color = new Color(0.8f, 0.05f, 0.05f, 0.85f); }   // ses ve ölüm ekranı: MatchHud.Death
            wasDead = dead;
            var fc = flash.color; fc.a = Mathf.MoveTowards(fc.a, 0f, Time.deltaTime * 0.9f); flash.color = fc;

            if (gm.Phase == GamePhase.Hide && lastPhase != GamePhase.Hide) ClearHints();   // yeni maç
            lastPhase = gm.Phase;
            if (hud != null) hintRoot.anchoredPosition = new Vector2(18, hud.HintTop);
            UpdateDialog();
            UpdateArrow(gm, me);
            UpdateBeggar(gm, me);
        }

        void UpdateArrow(GameManager gm, PlayerIdentity me)
        {
            bool show = false;
            if (me != null && !me.IsDead && gm.Phase == GamePhase.Search && zones != null)
            {
                ZoneId? here = zones.GetZoneAt(me.transform.position);
                show = here.HasValue && !zones.IsUsable(here.Value);
            }
            if (!show) { if (arrowRoot.gameObject.activeSelf) arrowRoot.gameObject.SetActive(false); arrowOn = false; return; }

            if (Time.time >= nextPath || !arrowOn)
            {
                nextPath = Time.time + 0.4f;
                arrowOn = FindExit(me.transform.position, out arrowTarget, out float dist);
                arrowText.text = arrowOn ? $"AÇIK BÖLGEYE  ·  {dist:0} m" : "AÇIK BÖLGEYE GEÇ";
            }
            arrowRoot.gameObject.SetActive(true);
            var cam = Camera.main;
            if (cam != null && arrowOn)
            {
                Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                Vector3 d = Vector3.ProjectOnPlane(arrowTarget - me.transform.position, Vector3.up);
                float ang = Vector3.SignedAngle(f, d, Vector3.up);
                arrow.localRotation = Quaternion.Euler(0, 0, -ang);
            }
            float pulse = 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(Time.time * 4f));
            arrow.localScale = Vector3.one * pulse;
        }

        /// <summary>En yakın kullanılabilir bölgedeki doğma noktasına yol; ok yolun ilk dönemecini gösterir.</summary>
        bool FindExit(Vector3 from, out Vector3 target, out float distance)
        {
            target = default; distance = 0f;
            var cands = new List<SpawnPoint>();
            foreach (var sp in SpawnPoint.All)
                if (sp != null && sp.kind == SpawnKind.Search && zones.IsUsable(sp.zone)) cands.Add(sp);
            if (cands.Count == 0) return false;
            cands.Sort((a, b) => (a.transform.position - from).sqrMagnitude.CompareTo((b.transform.position - from).sqrMagnitude));
            if (!NavMesh.SamplePosition(from, out NavMeshHit start, 2.5f, NavMesh.AllAreas))
            {
                target = cands[0].transform.position; distance = Vector3.Distance(from, target); return true;
            }
            float best = float.MaxValue;
            for (int i = 0; i < Mathf.Min(4, cands.Count); i++)
            {
                if (!NavMesh.SamplePosition(cands[i].transform.position, out NavMeshHit end, 2.5f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                float len = 0f;
                for (int k = 1; k < path.corners.Length; k++) len += Vector3.Distance(path.corners[k - 1], path.corners[k]);
                if (len >= best) continue;
                best = len;
                target = path.corners.Length > 1 ? path.corners[1] : end.position;
                for (int k = 1; k < path.corners.Length; k++)
                    if ((path.corners[k] - from).sqrMagnitude > 1.5f * 1.5f) { target = path.corners[k]; break; }
            }
            if (best == float.MaxValue)
            {
                target = cands[0].transform.position; distance = Vector3.Distance(from, target); return true;
            }
            distance = best;
            return true;
        }

        void UpdateBeggar(GameManager gm, PlayerIdentity me)
        {
            BeggarSpot b = me != null && !me.IsDead && gm.Phase == GamePhase.Search && !dialog.gameObject.activeSelf ? BeggarSpot.NearestTo(me.transform.position, 2.6f) : null;
            if (beggarPrompt.gameObject.activeSelf != (b != null)) beggarPrompt.gameObject.SetActive(b != null);
            if (b == null || Cursor.lockState != CursorLockMode.Locked) return;
            var kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame) gm.RequestHint(b.Id);
        }
    }
}
