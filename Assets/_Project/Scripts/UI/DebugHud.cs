using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// OnGUI ile çizilen maç içi parçalar (UiTheme stilleriyle, 1920x1080 referansa ölçeklenir):
    /// - Arama başında doğuş bölgesi seçimi (1 İç, 2 Orta, 3 Dış)
    /// - Takım arkadaşlarının adı başlarının üstünde, nişan alırken nişangâh
    /// Süre, puan, takımlar ve etkileşim kartı MatchHud'da (bu bileşen ekler).
    /// </summary>
    public class DebugHud : MonoBehaviour
    {
        [SerializeField] GameManager gameManager;
        [SerializeField] ZoneManager zones;
        [SerializeField] LocalMatchFlow flow;

        string warning;
        float warningUntil;
        int lastFlashFrame = -1;
        PlayerIdentity localIdentity;
        GUIStyle nameTag, nameShadow;

        void Awake()
        {
            if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
            if (zones == null) zones = FindAnyObjectByType<ZoneManager>();
            if (flow == null) flow = FindAnyObjectByType<LocalMatchFlow>();
            if (zones != null)
            {
                zones.ZoneWarning += OnZoneWarning;
                zones.ZoneClosed += OnZoneClosed;
            }
            PlayerIdentity.LocalSpawned += OnLocalSpawned;
            if (GetComponent<MatchHud>() == null) gameObject.AddComponent<MatchHud>();   // üst bar + etkileşim kartı
            if (GetComponent<Scoreboard>() == null) gameObject.AddComponent<Scoreboard>();   // Tab: puan tablosu
            if (GetComponent<MatchFeedback>() == null) gameObject.AddComponent<MatchFeedback>();
            if (GetComponent<EconomyHud>() == null) gameObject.AddComponent<EconomyHud>();   // para, cihazlar, satıcı paneli
            if (GetComponent<AmbienceAudio>() == null) gameObject.AddComponent<AmbienceAudio>();   // kalabalık uğultusu   // anons, bölge oku, isabet, takım bildirimleri
        }

        void OnDestroy()
        {
            PlayerIdentity.LocalSpawned -= OnLocalSpawned;
            if (localIdentity != null) localIdentity.Notice -= Flash;
            if (zones == null) return;
            zones.ZoneWarning -= OnZoneWarning;
            zones.ZoneClosed -= OnZoneClosed;
        }

        void OnLocalSpawned(PlayerIdentity me)
        {
            if (localIdentity != null) localIdentity.Notice -= Flash;
            localIdentity = me;
            localIdentity.Notice += Flash;
        }

        void OnZoneWarning(ZoneId zone, float secondsLeft) =>
            Flash($"{GameManager.Label(zone)} bölge {secondsLeft:0} sn içinde kapanıyor! Dışarı çık.");

        void OnZoneClosed(ZoneId zone) => Flash($"{GameManager.Label(zone)} bölge kapandı.");

        void Flash(string text)
        {
            // Aynı karede gelen mesajlar (ör. "bölge kapandı" + "yeniden doğdun") birlikte gösterilir.
            warning = Time.frameCount == lastFlashFrame && warning != null ? warning + "\n" + text : text;
            lastFlashFrame = Time.frameCount;
            warningUntil = Time.time + 6f;
        }

        void OnGUI()
        {
            if (gameManager == null) return;
            if (gameManager.Phase != GamePhase.Hide && gameManager.Phase != GamePhase.Search) return;

            DrawMateNames();   // ekran pikselinde (ölçeksiz)

            UiTheme.BeginGui();
            try
            {
                if (flow != null && (flow.Choosing || flow.Waiting))
                {
                    DrawZoneChoice();
                    return;
                }

                // Bildirimler, bölge durumu, mermi ve etkileşim ipucu MatchHud'da. Burada sadece nişangâh.
                PlayerIdentity me = PlayerIdentity.Local;
                Revolver revolver = me != null ? me.GetComponent<Revolver>() : null;
                if (revolver != null && revolver.IsAiming) DrawCrosshair();
                else if (revolver != null && revolver.KnifeOut && !me.IsDead) DrawKnifeDot(revolver.KnifeTargetInReach);
            }
            finally { UiTheme.EndGui(); }
        }

        // ------------------------------------------------------------------ Parçalar

        void DrawInfoPanel(Revolver revolver)
        {
            float H = UiTheme.GuiHeight;
            var rows = new System.Collections.Generic.List<(string icon, string text)>();
            if (gameManager.Phase == GamePhase.Hide && flow != null)
                rows.Add((UiTheme.Icon.MapPin, $"Doğuş bölgesi: <b>{GameManager.Label(flow.ChosenZone)}</b>  <color=#{Hex(UiTheme.Sub)}>(saklama bitince seçilir)</color>"));
            if (zones != null)
                rows.Add((UiTheme.Icon.Map, $"İç {ZoneState(ZoneId.Inner)}   Orta {ZoneState(ZoneId.Middle)}   Dış {ZoneState(ZoneId.Outer)}"));
            if (revolver != null)
                rows.Add((UiTheme.Icon.Crosshair, $"Mermi  <b>{revolver.Ammo}</b><color=#{Hex(UiTheme.Sub)}>/{revolver.MaxAmmo}</color>"));
            var circles = AlertCircles.Active;
            if (circles.Count > 0)
            {
                string t = "";
                foreach (var c in circles)
                    t += $"{(c.zone.HasValue ? GameManager.Label(c.zone.Value) : "?")} ({c.expiresAt - Time.time:0}s)  ";
                rows.Add((UiTheme.Icon.Alert, $"<color=#E2574C>Kırmızı daire:</color> {t}"));
            }

            float w = 470, rowH = 28, h = 24 + rows.Count * rowH + 30;
            var r = new Rect(16, H - h - 16, w, h);
            GUI.Box(r, GUIContent.none, UiTheme.Style("panel"));
            var icon = UiTheme.Style("icon"); icon.fontSize = 17;
            var body = UiTheme.Style("body"); body.fontSize = 15;
            for (int i = 0; i < rows.Count; i++)
            {
                float yy = r.y + 12 + i * rowH;
                GUI.Label(new Rect(r.x + 12, yy, 26, rowH), rows[i].icon, icon);
                GUI.Label(new Rect(r.x + 44, yy, w - 56, rowH), rows[i].text, body);
            }
            float ky = r.yMax - 34;
            UiTheme.GuiLine(new Rect(r.x + 12, ky - 4, w - 24, 1), new Color(UiTheme.Sub.r, UiTheme.Sub.g, UiTheme.Sub.b, 0.25f));
            float kx = r.x + 12;
            kx = Hint(kx, ky, "E", "Ara / Sakla");
            kx = Hint(kx, ky, "M", "Harita");
            kx = Hint(kx, ky, "F5", "Faz (host)");
            Hint(kx, ky, "Esc", "İmleç");
        }

        float Hint(float x, float y, string key, string text)
        {
            float kw = key.Length > 1 ? 36 : 24;
            UiTheme.GuiKey(new Rect(x, y + 3, kw, 24), key);
            var sub = UiTheme.Style("sub"); sub.fontSize = 13;
            float tw = sub.CalcSize(new GUIContent(text)).x;
            GUI.Label(new Rect(x + kw + 6, y, tw + 4, 30), text, sub);
            return x + kw + tw + 22;
        }

        /// <summary>Bıçak eldeyken küçük nokta; birine yetişiyorsa iki yanında altın çizgi (kim olduğu belli olmaz).</summary>
        void DrawKnifeDot(bool inReach)
        {
            float cx = UiTheme.GuiWidth / 2f, cy = UiTheme.GuiHeight / 2f;
            UiTheme.GuiLine(new Rect(cx - 2, cy - 2, 5, 5), new Color(0, 0, 0, 0.6f));
            UiTheme.GuiLine(new Rect(cx - 1, cy - 1, 3, 3), inReach ? UiTheme.Gold : UiTheme.Cream);
            if (!inReach) return;
            UiTheme.GuiLine(new Rect(cx - 16, cy - 1, 9, 2), UiTheme.Gold);
            UiTheme.GuiLine(new Rect(cx + 8, cy - 1, 9, 2), UiTheme.Gold);
        }

        void DrawCrosshair()
        {
            float cx = UiTheme.GuiWidth / 2f, cy = UiTheme.GuiHeight / 2f;
            Color c = UiTheme.Cream;
            Color sh = new Color(0, 0, 0, 0.6f);
            foreach (var (col, o) in new[] { (sh, 1f), (c, 0f) })
            {
                UiTheme.GuiLine(new Rect(cx - 1 + o, cy - 14 + o, 2, 9), col);
                UiTheme.GuiLine(new Rect(cx - 1 + o, cy + 5 + o, 2, 9), col);
                UiTheme.GuiLine(new Rect(cx - 14 + o, cy - 1 + o, 9, 2), col);
                UiTheme.GuiLine(new Rect(cx + 5 + o, cy - 1 + o, 9, 2), col);
            }
            UiTheme.GuiLine(new Rect(cx - 1, cy - 1, 2, 2), UiTheme.Gold);
        }

        /// <summary>Bildirim kartı: solda yuvarlak ikon, üstte başlık (Cinzel), altta metin.</summary>
        void Notice(Rect r, string icon, string title, string text, string panel)
        {
            GUI.Box(r, GUIContent.none, UiTheme.Style(panel));
            if (panel != "panelWarn") UiTheme.GuiOrnaments(r);
            bool warn = panel == "panelWarn";
            var ic = UiTheme.Style("icon"); ic.fontSize = 26;
            var old = ic.normal.textColor;
            ic.normal.textColor = warn ? UiTheme.Hex("E2574C") : UiTheme.Gold;
            GUI.Label(new Rect(r.x + 10, r.y + (r.height - 40) / 2f, 44, 40), icon, ic);
            ic.normal.textColor = old;
            var head = UiTheme.Style("heading"); head.fontSize = 15;
            var hc = head.normal.textColor;
            head.normal.textColor = warn ? UiTheme.Hex("E8A0A0") : UiTheme.Gold;
            GUI.Label(new Rect(r.x + 62, r.y + 6, r.width - 74, 20), title, head);
            head.normal.textColor = hc;
            var body = UiTheme.Style("body"); body.fontSize = 16;
            GUI.Label(new Rect(r.x + 62, r.y + 26, r.width - 74, r.height - 30), text, body);
        }

        /// <summary>Takım arkadaşlarının adı başlarının üstünde (rakiplerinki gösterilmez).</summary>
        void DrawMateNames()
        {
            PlayerIdentity me = PlayerIdentity.Local;
            Camera cam = Camera.main;
            if (me == null || cam == null) return;
            if (nameTag == null)
            {
                nameTag = new GUIStyle { font = UiTheme.Semi, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
                nameTag.normal.textColor = UiTheme.Mate;
                nameShadow = new GUIStyle(nameTag);
                nameShadow.normal.textColor = new Color(0.08f, 0.06f, 0.05f, 0.9f);
            }
            foreach (PlayerIdentity p in PlayerIdentity.All)
            {
                if (p == null || p == me || p.Team != me.Team) continue;
                Vector3 head = p.transform.position + Vector3.up * 2.05f;
                Vector3 sp = cam.WorldToScreenPoint(head);
                if (sp.z <= 0.2f || sp.z > 80f) continue;
                float y = Screen.height - sp.y;
                float size = Mathf.Lerp(18f, 12f, Mathf.InverseLerp(4f, 50f, sp.z));
                nameTag.fontSize = nameShadow.fontSize = Mathf.RoundToInt(size * Screen.height / 1080f * 1.3f);
                var r = new Rect(sp.x - 150f, y - 20f, 300f, 24f);
                string label = $"{p.DisplayName}  ·  {sp.z:0} m";
                GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), label, nameShadow);
                GUI.Label(r, label, nameTag);
            }
        }

        // haritadaki bölge renkleriyle aynı (MapUI): 1 iç mavi, 2 orta turuncu, 3 dış kırmızı
        static readonly Color[] ZoneColors = { new Color(0.10f, 0.55f, 0.80f), new Color(0.98f, 0.56f, 0.06f), new Color(0.80f, 0.10f, 0.20f) };

        static Texture2D Sade(string name)
        {
            string key = "Sade/" + name;
            if (!zoneTex.TryGetValue(key, out var t) || t == null) zoneTex[key] = t = Resources.Load<Texture2D>("UI/Sade/" + name);
            return t;
        }

        static void Tex(Rect r, string name, Color c)
        {
            var t = Sade(name);
            if (t == null) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
        }

        GUIStyle zTitle, zSub, zNum, zName, zState;

        /// <summary>
        /// Arama başında: doğulacak bölgeyi seç (1 İç, 2 Orta, 3 Dış). Sade dil (ana menü ile aynı): ekran kararır, kutu yok;
        /// Cinzel başlık + sönen çizgi; her bölge haritadaki renginde ince çizgili büyük baklava (seçili: içte altın ikinci
        /// baklava, hafif dolgu, büyür). Yazılar koyu dış hatlı (her zeminde okunur).
        /// </summary>
        void DrawZoneChoice()
        {
            if (zTitle == null)
            {
                zTitle = new GUIStyle { font = UiTheme.TitleBold, fontSize = 46, alignment = TextAnchor.MiddleCenter };
                zTitle.normal.textColor = UiTheme.Cream;
                zSub = new GUIStyle { font = UiTheme.Semi, fontSize = 19, alignment = TextAnchor.MiddleCenter, richText = true };
                zSub.normal.textColor = new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.9f);
                zNum = new GUIStyle { font = UiTheme.TitleBold, fontSize = 56, alignment = TextAnchor.MiddleCenter };
                zName = new GUIStyle { font = UiTheme.Bold, fontSize = 22, alignment = TextAnchor.MiddleCenter };
                zState = new GUIStyle { font = UiTheme.Bold, fontSize = 15, alignment = TextAnchor.MiddleCenter };
            }
            float W = UiTheme.GuiWidth, H = UiTheme.GuiHeight, cx = W / 2f, cy = H / 2f;
            UiTheme.GuiLine(new Rect(0, 0, W, H), new Color(0.03f, 0.02f, 0.015f, 0.45f));
            Tex(new Rect(cx - 900, cy - 420, 1800, 840), "Golge", new Color(1, 1, 1, 0.95f));

            bool signs = GameSettings.SignButtons;
            if (signs)
                UiTheme.GuiPanel(new Rect(cx - 480, cy - 284, 960, 482));
            zTitle.normal.textColor = signs ? UiTheme.SignGold : UiTheme.Cream;
            UiTheme.GuiOutlined(new Rect(cx - 500, cy - 250, 1000, 60), "DOĞUŞ BÖLGESİ", zTitle);
            UiTheme.GuiDivider(cx, cy - 192, 300, new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.9f));
            string gold = ColorUtility.ToHtmlStringRGB(UiTheme.Gold);
            if (flow.Waiting && gameManager != null)
                UiTheme.GuiOutlined(new Rect(cx - 500, cy - 176, 1000, 30),
                    $"Seçimin: <color=#{gold}>{GameManager.Label(flow.ChosenZone)} bölge</color>   ·   Diğer oyuncular bekleniyor ({gameManager.DeployChosen}/{gameManager.DeployTotal})   ·   en geç {Mathf.CeilToInt(gameManager.DeploySecondsLeft)} sn", zSub);
            else
                UiTheme.GuiOutlined(new Rect(cx - 500, cy - 176, 1000, 30),
                    $"Tuşla (1 · 2 · 3) ya da tıklayarak seç   ·   <color=#{gold}>{Mathf.CeilToInt(flow.ChooseSecondsLeft)} sn</color> sonra: {GameManager.Label(flow.ChosenZone)}", zSub);

            ZoneId[] order = { ZoneId.Inner, ZoneId.Middle, ZoneId.Outer };
            string[] names = { "İç bölge", "Orta bölge", "Dış bölge" };
            float size = 150f, gap = 110f, x0 = cx - (size * 3f + gap * 2f) / 2f, by = cy - 80f;
            for (int i = 0; i < 3; i++)
            {
                ZoneId z = order[i];
                bool ok = flow.CanChoose(z);
                bool sel = z == flow.ChosenZone;
                var br = new Rect(x0 + i * (size + gap), by, size, size);
                bool hover = br.Contains(Event.current.mousePosition);
                float k = sel ? 1.1f : hover && ok ? 1.04f : 1f;
                var dr = new Rect(br.center.x - size * k / 2f, br.center.y - size * k / 2f, size * k, size * k);
                Color zc = ZoneColors[i];
                Color dim = new Color(0.6f, 0.56f, 0.5f, 0.6f);

                Tex(new Rect(dr.x - 40, dr.y - 40, dr.width + 80, dr.height + 80), "Golge", new Color(1, 1, 1, 0.8f));
                // hafif dolgu (seçili daha belirgin), ince renkli çerçeve; seçilide içte altın ikinci baklava
                if (signs) Tex(dr, "Baklava", ok ? new Color(zc.r, zc.g, zc.b, sel ? 0.95f : hover ? 0.6f : 0.4f) : new Color(0.3f, 0.26f, 0.22f, 0.35f));   // dolu, çerçevesiz
                else Tex(dr, "Baklava", ok ? new Color(zc.r, zc.g, zc.b, sel ? 0.32f : hover ? 0.2f : 0.12f) : new Color(0.08f, 0.07f, 0.06f, 0.55f));
                if (!signs) Tex(dr, "BaklavaInce", ok ? new Color(Mathf.Min(1, zc.r * 1.25f + 0.1f), Mathf.Min(1, zc.g * 1.25f + 0.1f), Mathf.Min(1, zc.b * 1.25f + 0.1f), 1f) : dim);
                if (sel)
                {
                    float m = dr.width * 0.12f;
                    if (!signs) Tex(new Rect(dr.x + m, dr.y + m, dr.width - 2 * m, dr.height - 2 * m), "BaklavaInce", UiTheme.Gold);
                    Tex(new Rect(dr.center.x - 7, dr.y - 26, 14, 14), "Baklava", UiTheme.Gold);   // üstte küçük işaret
                }

                zNum.normal.textColor = ok ? (sel && !signs ? UiTheme.Gold : UiTheme.Cream) : dim;
                UiTheme.GuiOutlined(dr, (i + 1).ToString(), zNum);
                if (ok && GUI.Button(br, GUIContent.none, GUIStyle.none)) flow.ChooseZone(z);

                zName.normal.textColor = ok ? (sel ? UiTheme.Gold : UiTheme.Cream) : dim;
                UiTheme.GuiOutlined(new Rect(br.x - 60, br.yMax + 26, size + 120, 30), names[i], zName);
                zState.normal.textColor = !ok ? UiTheme.Hex("E26054") : sel ? UiTheme.Gold : new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.75f);
                string st = ok ? (sel ? "SEÇİLİ" : "AÇIK") : "KAPALI";
                UiTheme.GuiOutlined(new Rect(br.x - 60, br.yMax + 56, size + 120, 22), string.Join("\u2009", st.ToCharArray()), zState);
            }
        }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> zoneTex = new System.Collections.Generic.Dictionary<string, Texture2D>();

        string ZoneState(ZoneId zone)
        {
            if (!zones.IsOpen(zone)) return "<color=#E2574C>kapalı</color>";
            return zones.IsUsable(zone) ? $"<color=#{Hex(UiTheme.Mate)}>açık</color>" : $"<color=#{Hex(UiTheme.Gold)}>kapanıyor</color>";
        }

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
