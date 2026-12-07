using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GrandBazaar
{
    /// <summary>
    /// Bağlantı ve lobi ekranı (geçici, OnGUI).
    /// - "Oda kur (kod ile)": Unity Relay üzerinden oda açar, katılım kodu verir. Port açmak gerekmez.
    ///   Proje Unity hesabına bağlı olmalı (Project Settings → Services).
    /// - "Kod ile katıl": koddan odaya katılır.
    /// - "Oda kur / Katıl (yerel ağ / IP)": aynı ağda ya da aynı bilgisayarda test için, Unity hesabı gerekmez.
    /// Lobide host maçı başlatır. En fazla 6 oyuncu.
    /// Komut satırı (test): -gbHost, -gbJoin &lt;ip&gt;, -gbAutotest
    /// </summary>
    public class NetSession : MonoBehaviour
    {
        [SerializeField] ushort port = 7777;
        [SerializeField] int maxPlayers = 6;

        string joinCode = "";
        string playerName;
        string ipAddress = "127.0.0.1";
        string status = "";
        string sessionCode;
        bool busy;
        bool menuUnlocked;
        /// <summary>Maç içi Esc menüsü açık mı (harita tıklamaları menünün altına geçmesin)?</summary>
        public static bool PauseMenuOpen { get; private set; }
        ISession session;

        NetworkManager Net => NetworkManager.Singleton;
        bool Connected => Net != null && (Net.IsServer || Net.IsConnectedClient);

        void Start()
        {
            if (Net == null)
            {
                Debug.LogError("[NetSession] Sahnede NetworkManager yok.");
                return;
            }
            Net.NetworkConfig.ConnectionApproval = true;
            Net.ConnectionApprovalCallback = Approve;
            Net.OnClientDisconnectCallback += OnClientDisconnect;
            if (statusAfterReload != null) { status = statusAfterReload; statusAfterReload = null; }

            string[] args = Environment.GetCommandLineArgs();
            string menuShot = ArgValue("-gbMenuShot");
            if (menuShot != null) StartCoroutine(MenuShot(menuShot));   // test: menü ekran görüntüsü
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-gbName") PlayerIdentity.LocalNameSetting = args[i + 1];   // test: oyuncu adı
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-gbHost") StartIpHost();
                if (args[i] == "-gbJoin" && i + 1 < args.Length) StartIpClient(args[i + 1]);
                if (args[i] == "-gbRelayHost") StartRelayHost();
                if (args[i] == "-gbRelayJoin" && i + 1 < args.Length) JoinRelay(args[i + 1]);
                if (args[i] == "-gbAutotest") StartCoroutine(Autotest());
            }
        }

        void OnDestroy()
        {
            if (Net != null) Net.OnClientDisconnectCallback -= OnClientDisconnect;
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool full = Net.ConnectedClientsIds.Count >= maxPlayers;
            bool started = GameManager.Instance != null && GameManager.Instance.Phase != GamePhase.Lobby && GameManager.Instance.Phase != GamePhase.End;
            response.Approved = !full && !started;
            response.CreatePlayerObject = response.Approved;
            response.Reason = full ? "Oda dolu (en fazla 6 oyuncu)." : started ? "Maç başladı, bitince katılabilirsin." : null;
        }

        void OnClientDisconnect(ulong clientId)
        {
            if (Net == null || Net.IsServer || clientId != Net.LocalClientId) return;
            string reason = string.IsNullOrEmpty(Net.DisconnectReason) ? "Bağlantı koptu." : Net.DisconnectReason;
            if (joined && !leaving) StartCoroutine(ReturnToMenu(reason));   // oda kapandı / atıldı: ana menü baştan
            else status = reason;   // hiç girilemedi (oda dolu vb.): sahne zaten temiz
        }

        // ------------------------------------------------------------------ Bağlantı

        async Task EnsureSignedIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                // Aynı bilgisayarda birden fazla oyuncu açılırsa her biri ayrı kimlikle girsin.
                var options = new InitializationOptions().SetProfile("p" + UnityEngine.Random.Range(0, 1000000));
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        public async void StartRelayHost()
        {
            if (busy) return;
            busy = true;
            status = "Oda kuruluyor...";
            try
            {
                await EnsureSignedIn();
                var options = new SessionOptions { MaxPlayers = maxPlayers }.WithRelayNetwork();
                session = await MultiplayerService.Instance.CreateSessionAsync(options);
                sessionCode = session.Code;
                status = "Oda kuruldu.";
                Debug.Log("[Relay] Oda kodu: " + sessionCode);
            }
            catch (Exception e)
            {
                status = "Oda kurulamadı: " + e.Message + "\n(Proje Unity hesabına bağlı mı? Project Settings → Services)";
                Debug.LogException(e);
            }
            busy = false;
        }

        public async void JoinRelay(string code)
        {
            if (busy || string.IsNullOrWhiteSpace(code)) return;
            busy = true;
            status = "Katılınıyor...";
            try
            {
                await EnsureSignedIn();
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                sessionCode = session.Code;
                status = "Katıldın.";
                Debug.Log("[Relay] Odaya katıldı: " + sessionCode);
            }
            catch (Exception e)
            {
                status = "Katılınamadı: " + e.Message;
                Debug.LogException(e);
            }
            busy = false;
        }

        public void StartIpHost()
        {
            var transport = Net.GetComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            status = Net.StartHost() ? $"Yerel oda kuruldu (port {port})." : "Yerel oda kurulamadı.";
        }

        public void StartIpClient(string ip)
        {
            var transport = Net.GetComponent<UnityTransport>();
            transport.SetConnectionData(ip.Trim(), port);
            status = Net.StartClient() ? $"{ip} adresine bağlanılıyor..." : "Bağlanılamadı.";
        }

        /// <summary>Odadan ayrıl: bağlantı kapanır ve sahne baştan yüklenir (eski maçtan hiçbir şey kalmaz).</summary>
        public void Leave()
        {
            if (!leaving) StartCoroutine(ReturnToMenu("Ayrıldın."));
        }

        // Yeniden yüklemeden sonra ana menüde gösterilecek yazı (sahne değişince alanlar sıfırlanır).
        static string statusAfterReload;
        bool leaving, joined;

        IEnumerator ReturnToMenu(string message)
        {
            leaving = true;
            busy = true;
            status = "Ana menüye dönülüyor...";
            if (session != null)
            {
                Task t = null;
                try { t = session.LeaveAsync(); } catch (Exception e) { Debug.LogException(e); }
                float until = Time.realtimeSinceStartup + 5f;
                while (t != null && !t.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
                if (t != null && t.IsFaulted) Debug.LogException(t.Exception);
            }
            session = null;
            sessionCode = null;
            if (Telemetry.Recording) Telemetry.End("left");
            if (Net != null && Net.IsListening) Net.Shutdown();
            while (Net != null && Net.ShutdownInProgress) yield return null;
            statusAfterReload = message;
            AlertCircles.Clear();
            if (Net != null) Destroy(Net.gameObject);   // sahneyle yenisi gelir
            Debug.Log("[NetSession] Odadan ayrıldı, sahne baştan yükleniyor.");
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        // ------------------------------------------------------------------ İmleç

        void Update()
        {
            if (Net != null && Net.IsConnectedClient) joined = true;
            GameManager gm = GameManager.Instance;
            bool inMatch = Connected && gm != null && (gm.Phase == GamePhase.Hide || gm.Phase == GamePhase.Search);
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (inMatch && !LocalMatchFlow.IsChoosingZone)
                {
                    if (menuUnlocked && pauseSettings) pauseSettings = false;   // önce ayarlar kapanır
                    else { menuUnlocked = !menuUnlocked; pauseSettings = false; }
                    if (!menuUnlocked) GameSettings.Save();
                }
                else if (!Connected && page == MenuPage.Settings) { page = MenuPage.None; GameSettings.Save(); }
            }
            if (!inMatch) { menuUnlocked = false; pauseSettings = false; }

            PauseMenuOpen = menuUnlocked;
            bool locked = inMatch && !menuUnlocked && !LocalMatchFlow.IsChoosingZone && !LocalMatchFlow.IsHidingOnMap;   // saklarken ve bölge seçerken imleç serbest
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // ------------------------------------------------------------------ Ekran

        void OnGUI()
        {
            GameManager gm = GameManager.Instance;
            bool menu = !Connected || gm == null || gm.Phase == GamePhase.Lobby || gm.Phase == GamePhase.End;
            if (!menu)
            {
                // maç içi: Esc menüsü (oyun durmaz, çok oyunculu)
                if (menuUnlocked && !LocalMatchFlow.IsChoosingZone)
                {
                    UiTheme.BeginGui();
                    try { DrawPauseMenu(); }
                    finally { UiTheme.EndGui(); }
                }
                return;
            }
            UiTheme.BeginGui();
            try
            {
                // ana menüde dünya canlı görünür (sol şerit DrawConnectMenu'de); lobide arka plan karartılır
                if (!Connected) DrawConnectMenu();
                else DrawLobby(gm);
            }
            finally { UiTheme.EndGui(); }
        }

        // ------------------------------------------------------------------ Ana menü ve lobi (sade dil)

        enum MenuPage { None, Code, Local, Settings }
        bool pauseSettings;
        MenuPage page;
        float lobbyHeight = 500f;
        Action pendingAction;          // ad sorulduktan sonra yapılacak iş (oda kur / katıl)
        string pendingLabel;
        GUIStyle menuItem, menuTitle, menuTag, menuSmall, underlineField, menuBody, menuCode;

        static Texture2D SadeTex(string name) => Resources.Load<Texture2D>("UI/Sade/" + name);

        static void DrawTex(Rect r, string name, Color c)
        {
            var t = SadeTex(name);
            if (t == null) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
        }

        void EnsureMenuStyles()
        {
            if (menuItem != null) return;
            menuItem = new GUIStyle { font = UiTheme.Bold, fontSize = 34, alignment = TextAnchor.MiddleLeft, richText = true };
            menuItem.normal.textColor = UiTheme.Cream;
            menuTitle = new GUIStyle { font = UiTheme.TitleBold, fontSize = 104, alignment = TextAnchor.MiddleLeft };
            menuTitle.normal.textColor = UiTheme.Cream;
            menuTag = new GUIStyle { font = UiTheme.Semi, fontSize = 22, alignment = TextAnchor.MiddleLeft, richText = true };
            menuTag.normal.textColor = new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.88f);
            menuSmall = new GUIStyle { font = UiTheme.Bold, fontSize = 16, alignment = TextAnchor.MiddleLeft, richText = true };
            menuSmall.normal.textColor = UiTheme.Gold;
            menuBody = new GUIStyle { font = UiTheme.Medium, fontSize = 22, alignment = TextAnchor.MiddleLeft, richText = true, wordWrap = true };
            menuBody.normal.textColor = UiTheme.Cream;
            menuCode = new GUIStyle { font = UiTheme.TitleBold, fontSize = 54, alignment = TextAnchor.MiddleLeft };
            menuCode.normal.textColor = UiTheme.Gold;
            underlineField = new GUIStyle { font = UiTheme.Medium, fontSize = 26, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(4, 4, 4, 4) };
            underlineField.normal.textColor = UiTheme.Cream;
            underlineField.focused.textColor = UiTheme.Cream;
            underlineField.hover.textColor = UiTheme.Cream;
        }

        static string Spaced(string s) => string.Join(" ", s.ToCharArray());

        static readonly Dictionary<GUIStyle, GUIStyle> shadows = new Dictionary<GUIStyle, GUIStyle>();
        static GUIStyle ShadowOf(GUIStyle s)
        {
            if (!shadows.TryGetValue(s, out var sh)) { sh = new GUIStyle(s); shadows[s] = sh; }
            sh.fontSize = s.fontSize; sh.font = s.font; sh.alignment = s.alignment; sh.wordWrap = s.wordWrap;
            sh.normal.textColor = new Color(0, 0, 0, 0.7f);
            return sh;
        }

        /// <summary>Okunur yazı: etrafında ince koyu hat + aşağı gölge (açık zeminde de seçilir).</summary>
        static readonly System.Text.RegularExpressions.Regex colorTags =
            new System.Text.RegularExpressions.Regex("</?color[^>]*>", System.Text.RegularExpressions.RegexOptions.Compiled);
        static readonly Vector2[] ring8 =
        {
            new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, -1), new Vector2(0, 1),
            new Vector2(-0.7f, -0.7f), new Vector2(0.7f, -0.7f), new Vector2(-0.7f, 0.7f), new Vector2(0.7f, 0.7f),
        };

        /// <summary>
        /// Okunur yazı: geniş yumuşak koyu hale + sıkı koyu kontur + aşağı gölge (açık/parlak zeminde de seçilir).
        /// Gölge geçişlerinde renk etiketleri atılır (yoksa altın yazıların gölgesi de altın olup yazıyı bulandırıyordu).
        /// </summary>
        static void Shadowed(Rect r, string text, GUIStyle st)
        {
            var sh = ShadowOf(st);
            string plain = text != null && text.IndexOf('<') >= 0 ? colorTags.Replace(text, "") : text;
            float o = Mathf.Max(2f, st.fontSize * 0.06f);
            // hale
            sh.normal.textColor = new Color(0.03f, 0.02f, 0.01f, 0.22f);
            foreach (var d in ring8) GUI.Label(new Rect(r.x + d.x * o * 2.6f, r.y + d.y * o * 2.6f, r.width, r.height), plain, sh);
            // kontur
            sh.normal.textColor = new Color(0.02f, 0.015f, 0.01f, 0.8f);
            foreach (var d in ring8) GUI.Label(new Rect(r.x + d.x * o, r.y + d.y * o, r.width, r.height), plain, sh);
            // gölge
            sh.normal.textColor = new Color(0, 0, 0, 0.9f);
            GUI.Label(new Rect(r.x + o * 0.7f, r.y + o * 1.8f, r.width, r.height), plain, sh);
            GUI.Label(r, text, st);
        }

        /// <summary>Kutusuz menü maddesi: üstüne gelince altın + solda baklava + altında sönen çizgi.</summary>
        bool MenuItem(Rect r, string text, bool selected, bool enabled = true, int size = 42)
        {
            if (GameSettings.SignButtons) return SignItem(r, text, selected, enabled);
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            bool on = hover || selected;
            int oldSize = menuItem.fontSize; var old = menuItem.normal.textColor;
            menuItem.fontSize = size;
            menuItem.normal.textColor = !enabled ? new Color(0.78f, 0.73f, 0.65f, 0.85f) : on ? UiTheme.Gold : UiTheme.Cream;
            Shadowed(r, Spaced(text), menuItem);
            menuItem.fontSize = oldSize; menuItem.normal.textColor = old;
            if (on)
            {
                float d = size * 0.45f;
                DrawTex(new Rect(r.x - d - 18, r.center.y - d / 2, d, d), "Baklava", UiTheme.Gold);
                DrawTex(new Rect(r.x, r.yMax - 3, 360, 3), "CizgiSol", new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.85f));
            }
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>Alt çizgili yazı alanı (kutu yok): üstünde küçük altın etiket.</summary>
        string LineField(Rect r, string label, string value, int max)
        {
            Shadowed(new Rect(r.x, r.y - 26, r.width + 100, 24), Spaced(label), menuSmall);
            string v = GUI.TextField(r, value ?? "", max, underlineField);
            DrawTex(new Rect(r.x, r.yMax, r.width + 60, 3), "CizgiSol", new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.75f));
            return v;
        }

        /// <summary>Küçük metin düğmesi: baklava + yazı.</summary>
        bool SmallAction(Rect r, string text, bool primary, bool enabled = true)
        {
            if (GameSettings.SignButtons) return SignAction(r, text, primary, enabled);
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            int oldSize = menuItem.fontSize; var old = menuItem.normal.textColor;
            menuItem.fontSize = 22;
            menuItem.normal.textColor = !enabled ? new Color(0.6f, 0.56f, 0.5f, 0.6f) : hover ? UiTheme.Gold : primary ? new Color(0.91f, 0.77f, 0.48f) : UiTheme.Cream;
            bool filled = enabled && (hover || primary);
            DrawTex(new Rect(r.x, r.center.y - 8, 16, 16), filled ? "Baklava" : "BaklavaCerceve", filled ? UiTheme.Gold : UiTheme.Cream);
            Shadowed(new Rect(r.x + 28, r.y, r.width - 28, r.height), Spaced(text), menuItem);
            menuItem.fontSize = oldSize; menuItem.normal.textColor = old;
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // --- Tabela stili (Ayarlar > Tabela tarzı arayüz). Kapalıyken MenuItem ve SmallAction eski sade çizimi kullanır.

        // Ölçüler: başlık tabelası 800 geniş; düğmeler altında ortalı, birbirine zincirle asılı; açılan sayfa sağda panoda.
        const float SignX = 90f, SignY = 76f, SignW = 580f, SignH = 88f, SignStep = 108f, SignPageX = 890f;
        static float SignBx => SignX + (800f - SignW) / 2f;
        static float SignBy => SignY + 160f + 30f;

        /// <summary>Menünün i. maddesinin yeri (eski görünümde plain).</summary>
        static Rect ItemRect(int i, Rect plain) => GameSettings.SignButtons ? new Rect(SignBx, SignBy + i * SignStep, SignW, SignH) : plain;

        /// <summary>Başlık tabelası ve altındaki count düğmeyi taşıyan iki zincir (düğmelerden önce çizilir).</summary>
        static void SignHeader(float y, int count)
        {
            UiTheme.GuiTitleSign(SignX, y);
            for (int i = 0; i < count; i++)
                foreach (float dx in new[] { 96f, SignW - 96f })
                {
                    float y1 = y + 190f + i * SignStep;
                    UiTheme.GuiChain(SignBx + dx, i == 0 ? y + 160f : y1 - SignStep + SignH, y1 + 1f);
                }
        }

        /// <summary>Menü maddesi, dükkân tabelası gibi: ceviz; üstüne gelince ya da seçiliyken bordo.</summary>
        bool SignItem(Rect s, string text, bool selected, bool enabled)
        {
            bool hover = enabled && s.Contains(Event.current.mousePosition);
            bool on = hover || selected;
            var d = s;
            if (hover && GUIUtility.hotControl != 0) d.y += 2f;
            UiTheme.GuiSign(d, text, Mathf.RoundToInt(s.height * 0.39f), true, on ? "Bordo" : "Ceviz", enabled, on);
            return enabled && GUI.Button(s, GUIContent.none, GUIStyle.none);
        }

        /// <summary>Küçük düğme, tabelanın ortasındaki levha gibi: ana düğme bordo, diğerleri ceviz.</summary>
        bool SignAction(Rect r, string text, bool primary, bool enabled)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            if (text.Length == 1)   // ok tuşları
            {
                var d = new Rect(r.center.x - 20f, r.center.y - 20f, 40f, 40f);
                UiTheme.GuiKey(new Rect(d.x + 3f, d.y + 3f, 34f, 34f), !enabled ? new Color(1, 1, 1, 0.45f) : hover ? new Color(1f, 0.62f, 0.62f) : Color.white);
                int fs = menuItem.fontSize; var tc = menuItem.normal.textColor; var al = menuItem.alignment;
                menuItem.fontSize = 18; menuItem.alignment = TextAnchor.MiddleCenter;
                menuItem.normal.textColor = enabled ? UiTheme.Cream : new Color(0.6f, 0.56f, 0.5f, 0.6f);
                GUI.Label(d, text, menuItem);
                menuItem.fontSize = fs; menuItem.normal.textColor = tc; menuItem.alignment = al;
            }
            else
            {
                r = new Rect(r.x, r.y - 5f, r.width, r.height + 10f);
                var s = r;
                if (hover && GUIUtility.hotControl != 0) s.y += 1f;
                int size = 20;
                while (size > 13 && UiTheme.GuiSignTextWidth(text, size) > r.width - 46f) size--;
                UiTheme.GuiSign(s, text, size, false, hover || primary && enabled ? "Bordo" : "Ceviz", enabled, hover);
            }
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>Baklava onay kutusu.</summary>
        bool DiamondToggle(Rect r, bool value, string text)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            if (GameSettings.SignButtons) UiTheme.GuiKey(new Rect(r.x - 2, r.center.y - 12, 24, 24), hover ? Color.white : new Color(0.85f, 0.85f, 0.85f));
            else DrawTex(new Rect(r.x, r.center.y - 9, 18, 18), "BaklavaCerceve", hover ? UiTheme.Gold : UiTheme.Cream);
            if (value) DrawTex(new Rect(r.x + 4, r.center.y - 5, 10, 10), "Baklava", UiTheme.Gold);
            var st = menuBody; int fs = st.fontSize; st.fontSize = 18;
            Shadowed(new Rect(r.x + 30, r.y, r.width - 30, r.height), text, st);
            st.fontSize = fs;
            return GUI.Button(r, GUIContent.none, GUIStyle.none) ? !value : value;
        }

        // ------------------------------------------------------------------ Ayarlar (ana menü ve Esc menüsü)

        /// <summary>
        /// Ayarlar: SES (ana, müzik, efekt, ortam), KONTROL (fare hassasiyeti), GÖRÜNTÜ (tam ekran, dikey senkron, kalite).
        /// Kutusuz: altın küçük başlıklar, ince çizgi kaydırıcılar, baklava tutamaklar.
        /// </summary>
        void DrawSettings(float x, float y, Action close)
        {
            GameSettings.Load();
            if (GameSettings.SignButtons) UiTheme.GuiPanel(new Rect(x - 40, y - 34, 670, 560));
            else DrawTex(new Rect(x - 110, y - 70, 860, 680), "Golge", new Color(1, 1, 1, 0.9f));   // panelin arkası: yumuşak koyu gölge
            float master = GameSettings.Master, music = GameSettings.Music, fx = GameSettings.Effects, mouse = GameSettings.MouseSensitivity;
            float row = 46f, cy = y;

            Shadowed(new Rect(x, cy, 600, 26), Spaced("SES"), menuSmall); cy += 34;
            master = SettingSlider(new Rect(x, cy, 560, 34), "Ana ses", master, 0f, 1f, $"{Mathf.RoundToInt(master * 100)}%"); cy += row;
            music = SettingSlider(new Rect(x, cy, 560, 34), "Müzik", music, 0f, 1f, $"{Mathf.RoundToInt(music * 100)}%"); cy += row;
            fx = SettingSlider(new Rect(x, cy, 560, 34), "Ses efektleri", fx, 0f, 1f, $"{Mathf.RoundToInt(fx * 100)}%"); cy += row + 10;   // kalabalık dahil

            Shadowed(new Rect(x, cy, 600, 26), Spaced("KONTROL"), menuSmall); cy += 34;
            mouse = SettingSlider(new Rect(x, cy, 560, 34), "Fare hassasiyeti", mouse, 0.2f, 3f, $"{mouse:0.0}x"); cy += row + 10;
            GameSettings.Set(master, music, fx, mouse);

            Shadowed(new Rect(x, cy, 600, 26), Spaced("GÖRÜNTÜ"), menuSmall); cy += 34;
            bool full = DiamondToggle(new Rect(x, cy, 260, 32), GameSettings.Fullscreen, "Tam ekran");
            bool vs = DiamondToggle(new Rect(x + 280, cy, 260, 32), GameSettings.VSync, "Dikey senkron"); cy += 38;
            GameSettings.SetSignButtons(DiamondToggle(new Rect(x, cy, 420, 32), GameSettings.SignButtons, "Tabela tarzı arayüz")); cy += row;
            int q = GameSettings.Quality < 0 ? QualitySettings.GetQualityLevel() : GameSettings.Quality;
            string[] names = QualitySettings.names;
            var st = menuBody; int fs = st.fontSize; st.fontSize = 20;
            Shadowed(new Rect(x, cy, 220, 34), "Grafik kalitesi", st);
            if (SmallAction(new Rect(x + 230, cy, 44, 34), "<", false, q > 0)) q--;
            Shadowed(new Rect(x + 280, cy, 200, 34), names.Length > 0 ? KaliteAdi(names[Mathf.Clamp(q, 0, names.Length - 1)]) : "-", st);
            if (SmallAction(new Rect(x + 470, cy, 44, 34), ">", false, q < names.Length - 1)) q++;
            st.fontSize = fs;
            cy += row + 14;
            if (full != GameSettings.Fullscreen || vs != GameSettings.VSync || q != GameSettings.Quality) GameSettings.SetDisplay(full, vs, q);

            if (SmallAction(new Rect(x, cy, 230, 36), "VARSAYILAN", false)) GameSettings.ResetDefaults();
            if (close != null && SmallAction(new Rect(x + 260, cy, 200, 36), "TAMAM", true)) close();
        }

        static string KaliteAdi(string unityName)
        {
            switch (unityName.ToLowerInvariant())
            {
                case "mobile": return "Düşük";
                case "pc": return "Yüksek";
                case "very low": return "Çok düşük";
                case "low": return "Düşük";
                case "medium": return "Orta";
                case "high": return "Yüksek";
                case "very high": return "Çok yüksek";
                case "ultra": return "Ultra";
                default: return unityName;
            }
        }

        static void Solid(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>İnce çizgi kaydırıcı: solda ad, ortada çizgi (dolu kısım altın), baklava tutamak, sağda değer.</summary>
        float SettingSlider(Rect r, string label, float value, float min, float max, string valueText)
        {
            var st = menuBody; int fs = st.fontSize; st.fontSize = 20;
            Shadowed(new Rect(r.x, r.y, 220, r.height), label, st);
            var track = new Rect(r.x + 230, r.center.y - 2, 260, 4);
            float k = Mathf.InverseLerp(min, max, value);
            Solid(new Rect(track.x, track.y + 0.5f, track.width, 3), new Color(0f, 0f, 0f, 0.55f));
            Solid(new Rect(track.x, track.y, track.width, 2), new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.55f));
            Solid(new Rect(track.x, track.y - 0.5f, track.width * k, 3), UiTheme.Gold);
            var hit = new Rect(track.x - 10, r.y, track.width + 20, r.height);
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            bool hover = hit.Contains(e.mousePosition) || GUIUtility.hotControl == id;
            DrawTex(new Rect(track.x + track.width * k - 9, r.center.y - 9, 18, 18), "Baklava", hover ? UiTheme.Gold : UiTheme.Cream);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (hit.Contains(e.mousePosition)) { GUIUtility.hotControl = id; k = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width); e.Use(); }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) { k = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width); e.Use(); }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
                    break;
            }
            Shadowed(new Rect(track.xMax + 18, r.y, 80, r.height), valueText, st);
            st.fontSize = fs;
            return Mathf.Lerp(min, max, k);
        }

        /// <summary>Ana menüde ayarlar sayfasını açar.</summary>
        public void OpenSettings() => page = MenuPage.Settings;

        /// <summary>Maç içinde Esc menüsünü açar (isteğe bağlı ayarlarla).</summary>
        public void OpenPauseMenu(bool settings) { menuUnlocked = true; pauseSettings = settings; }

        /// <summary>Oyun içi Esc menüsü: maç durmaz; sol sütunda maddeler, sağda ayarlar.</summary>
        void DrawPauseMenu()
        {
            EnsureMenuStyles();
            float W = UiTheme.GuiWidth, H = UiTheme.GuiHeight;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(-10, -10, W + 20, H + 20), Texture2D.whiteTexture);
            GUI.color = old;
            DrawLeftShade(H);
            float x = 140, y = 170;
            bool sign = GameSettings.SignButtons;
            if (sign) SignHeader(SignY, 4);
            else DrawHeader(x, y, Spaced("MENÜ") + "   <color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.Gold) + ">·</color>   maç sürüyor");
            float my = y + 250, step = 86;
            if (MenuItem(ItemRect(0, new Rect(x, my, 520, 62)), "DEVAM ET", false)) { menuUnlocked = false; pauseSettings = false; GameSettings.Save(); }
            if (MenuItem(ItemRect(1, new Rect(x, my + step, 520, 62)), "AYARLAR", pauseSettings)) { if (pauseSettings) GameSettings.Save(); pauseSettings = !pauseSettings; }
            if (MenuItem(ItemRect(2, new Rect(x, my + step * 2, 520, 62)), "ODADAN AYRIL", false)) { menuUnlocked = false; pauseSettings = false; GameSettings.Save(); Leave(); }
            if (MenuItem(ItemRect(3, new Rect(x, my + step * 3, 520, 62)), "OYUNDAN ÇIK", false))
            {
                GameSettings.Save();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            if (pauseSettings) DrawSettings(sign ? SignPageX + 40 : x + 560, sign ? SignBy + 34 : my - 30, () => { GameSettings.Save(); pauseSettings = false; });
        }

        void DrawLeftShade(float H)
        {
            // sinematik: ekran kenarlarında yumuşak kararma + yazı sütununun arkasında hafif gölge (koca siyah blok yok);
            // yazıların okunurluğu kendi koyu dış hatlarından gelir
            float W = UiTheme.GuiWidth;
            // tüm sahne çok hafif kararır (siyah değil): arka plan geri çekilir, menü öne çıkar
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.26f);
            GUI.DrawTexture(new Rect(-10, -10, W + 20, H + 20), Texture2D.whiteTexture);
            GUI.color = old;
            DrawTex(new Rect(-W * 0.25f, -H * 0.3f, W * 1.5f, H * 1.6f), "Vinyet", new Color(1, 1, 1, 0.9f));
            // yazı sütununun arkası: daha koyu yumuşak gölge (parlak vitrin önünde de okunsun)
            DrawTex(new Rect(-80, -40, 1100, H + 80), "Serit", new Color(1, 1, 1, 0.75f));
            DrawTex(new Rect(-160, 40, 1100, H - 80), "Golge", new Color(1, 1, 1, 0.7f));
            DrawTex(new Rect(-60, 120, 820, H - 260), "Golge", new Color(1, 1, 1, 0.45f));
        }

        void DrawHeader(float x, float y, string tagline)
        {
            Shadowed(new Rect(x, y, 1100, 130), "KAPALIÇARŞI", menuTitle);
            DrawTex(new Rect(x - 8, y + 134, 16, 16), "Baklava", UiTheme.Gold);
            DrawTex(new Rect(x + 14, y + 140, 680, 4), "CizgiSol", new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.85f));
            if (!string.IsNullOrEmpty(tagline)) Shadowed(new Rect(x, y + 158, 900, 32), tagline, menuTag);
        }

        /// <summary>Oda kurmadan / katılmadan önce adı sor (son girilen ad hazır gelir).</summary>
        void AskName(string label, Action action)
        {
            pendingLabel = label;
            pendingAction = action;
            if (playerName == null) playerName = PlayerIdentity.LocalNameSetting;
        }

        void DrawConnectMenu()
        {
            EnsureMenuStyles();
            float H = UiTheme.GuiHeight;
            DrawLeftShade(H);
            float x = 140, y = 170;
            bool sign = GameSettings.SignButtons;
            if (sign) SignHeader(SignY, 5);
            else DrawHeader(x, y, null);   // alt yazı yok: başlık ve menü yeterli

            float my = y + 230, step = 86;
            bool ask = pendingAction != null;
            bool can = !busy && !ask;
            if (MenuItem(ItemRect(0, new Rect(x, my, 520, 62)), "ODA KUR", false, can)) { page = MenuPage.None; AskName("ODA KUR", StartRelayHost); }
            if (MenuItem(ItemRect(1, new Rect(x, my + step, 520, 62)), "KODLA KATIL", page == MenuPage.Code && !ask, can)) page = page == MenuPage.Code ? MenuPage.None : MenuPage.Code;
            if (MenuItem(ItemRect(2, new Rect(x, my + step * 2, 520, 62)), "YEREL AĞ", page == MenuPage.Local && !ask, can)) page = page == MenuPage.Local ? MenuPage.None : MenuPage.Local;
            if (MenuItem(ItemRect(3, new Rect(x, my + step * 3, 520, 62)), "AYARLAR", page == MenuPage.Settings && !ask, can))
            {
                if (page == MenuPage.Settings) GameSettings.Save();
                page = page == MenuPage.Settings ? MenuPage.None : MenuPage.Settings;
            }
            if (MenuItem(ItemRect(4, new Rect(x, my + step * 4, 520, 62)), "ÇIKIŞ", false, !ask))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }

            float sx = sign ? SignPageX + 40 : x + 560;
            if (ask)
            {
                // ad sorusu: seçilen maddenin yanında
                float sy = sign ? SignBy + 84 : my + 14;
                if (sign) UiTheme.GuiPanel(new Rect(sx - 40, sy - 84, 490, 236));
                int ls = menuSmall.fontSize; menuSmall.fontSize = 20;
                Shadowed(new Rect(sx, sy - 52, 600, 30), Spaced(pendingLabel), menuSmall);
                menuSmall.fontSize = ls;
                if (playerName == null) playerName = PlayerIdentity.LocalNameSetting;
                GUI.SetNextControlName("adAlani");
                playerName = LineField(new Rect(sx, sy + 10, 300, 42), "ADIN", playerName, 20);
                if (GUI.GetNameOfFocusedControl() != "adAlani" && Event.current.type == EventType.Repaint && string.IsNullOrEmpty(playerName)) GUI.FocusControl("adAlani");
                bool okName = !string.IsNullOrWhiteSpace(playerName);
                bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
                if (SmallAction(new Rect(sx, sy + 76, 170, 36), "DEVAM", true, okName) || (enter && okName))
                {
                    PlayerIdentity.LocalNameSetting = playerName.Trim();
                    var a = pendingAction; pendingAction = null;
                    a?.Invoke();
                }
                if (SmallAction(new Rect(sx + 200, sy + 76, 190, 36), "VAZGEÇ", false)) pendingAction = null;
            }
            else if (page == MenuPage.Code)
            {
                float sy = sign ? SignBy + SignStep + 30 : my + step + 10;
                if (sign) UiTheme.GuiPanel(new Rect(sx - 40, sy - 58, 540, 134));
                joinCode = LineField(new Rect(sx, sy, 240, 42), "KATILIM KODU", joinCode, 12);
                if (SmallAction(new Rect(sx + 290, sy + 4, 150, 36), "KATIL", true, !busy && !string.IsNullOrWhiteSpace(joinCode)))
                    AskName("KODLA KATIL", () => JoinRelay(joinCode));
            }
            else if (page == MenuPage.Settings)
            {
                DrawSettings(sx, sign ? SignBy + 34 : my - 30, () => { GameSettings.Save(); page = MenuPage.None; });
            }
            else if (page == MenuPage.Local)
            {
                float sy = sign ? SignBy + SignStep * 2 + 30 : my + step * 2 + 10;
                if (sign) UiTheme.GuiPanel(new Rect(sx - 40, sy - 58, 720, 134));
                if (SmallAction(new Rect(sx, sy + 4, 200, 36), "ODA KUR", true, !busy)) AskName("YEREL ODA KUR", StartIpHost);
                ipAddress = LineField(new Rect(sx + 230, sy, 220, 42), "IP ADRESİ", ipAddress, 40);
                if (SmallAction(new Rect(sx + 490, sy + 4, 150, 36), "KATIL", false, !busy)) AskName("YEREL AĞDA KATIL", () => StartIpClient(ipAddress));
            }

            if (!string.IsNullOrEmpty(status) || busy)
                Shadowed(new Rect(x, H - 120, 900, 70), busy && string.IsNullOrEmpty(status) ? "Bekleniyor..." : status, menuBody);
        }

        void DrawLobby(GameManager gm)
        {
            EnsureMenuStyles();
            float H = UiTheme.GuiHeight;
            DrawLeftShade(H);
            bool sign = GameSettings.SignButtons;
            float x = sign ? SignX + 44 : 140, y = 110;

            string tagline = "LOBİ";
            if (gm != null && gm.Phase == GamePhase.End)
            {
                int a = gm.Points(TeamId.A), b = gm.Points(TeamId.B);
                int cmp = a != b ? a.CompareTo(b) : gm.CorrectHits(TeamId.A) != gm.CorrectHits(TeamId.B)   // ScoreBoard.Winner ile aynı sıra
                    ? gm.CorrectHits(TeamId.A).CompareTo(gm.CorrectHits(TeamId.B)) : gm.ItemsFound(TeamId.A).CompareTo(gm.ItemsFound(TeamId.B));
                tagline = cmp == 0 ? $"Maç bitti  ·  berabere  ({a} – {b})"
                                 : $"Maç bitti  ·  <color=#{ColorUtility.ToHtmlStringRGB(UiTheme.Gold)}>{(cmp > 0 ? "A" : "B")} takımı kazandı</color>  ({a} – {b})";
            }
            else tagline = Spaced("LOBİ");
            float cy = y + 200;
            if (sign)
            {
                SignHeader(52f, 0);
                UiTheme.GuiPanel(new Rect(SignX, 232, 800, lobbyHeight));   // yükseklik bir önceki çizimden
                Shadowed(new Rect(x, 258, 720, 32), tagline, menuTag);
                cy = 304;
            }
            else DrawHeader(x, y, tagline);

            // katılım kodu
            if (!string.IsNullOrEmpty(sessionCode))
            {
                Shadowed(new Rect(x, cy, 400, 22), Spaced("KATILIM KODU"), menuSmall);
                Shadowed(new Rect(x, cy + 20, 360, 64), sessionCode, menuCode);
                if (SmallAction(new Rect(x + 300, cy + 34, 190, 36), "KOPYALA", false)) { GUIUtility.systemCopyBuffer = sessionCode; status = "Kod kopyalandı."; }
                cy += 104;
            }

            // oyuncular
            int count = 0;
            foreach (PlayerIdentity p in PlayerIdentity.All) if (p != null && !p.IsBot) count++;
            Shadowed(new Rect(x, cy, 500, 22), Spaced($"OYUNCULAR  {count}/{maxPlayers}"), menuSmall);
            cy += 34;
            foreach (TeamId team in new[] { TeamId.A, TeamId.B })
            {
                Color tc = Color.Lerp(UiTheme.TeamColor(team), Color.white, 0.25f);
                DrawTex(new Rect(x, cy + 8, 18, 18), "Baklava", tc);
                var st = menuBody; int fs = st.fontSize;
                st.fontSize = 24;
                Shadowed(new Rect(x + 30, cy, 600, 34), $"{(team == TeamId.A ? "A" : "B")} takımı", st);
                cy += 38;
                st.fontSize = 21;
                bool any = false;
                foreach (PlayerIdentity p in PlayerIdentity.All)
                {
                    if (p == null || p.IsBot || p.Team != team) continue;
                    any = true;
                    string me = p.IsLocal ? "  <color=#C9A45A>· sen</color>" : "";
                    string host = p.OwnerClientId == NetworkManager.ServerClientId ? "  <color=#9C8F7C>· host</color>" : "";
                    Shadowed(new Rect(x + 30, cy, 600, 30), $"{p.DisplayName}{host}{me}", st);
                    cy += 32;
                }
                if (!any)
                {
                    var old = st.normal.textColor; st.normal.textColor = new Color(1, 1, 1, 0.45f);
                    Shadowed(new Rect(x + 30, cy, 600, 30), "boş", st);
                    st.normal.textColor = old; cy += 32;
                }
                st.fontSize = fs;
                cy += 12;
            }
            if (PlayerIdentity.Local != null && SmallAction(new Rect(x, cy, 300, 36), "TAKIMIMI DEĞİŞTİR", false))
                PlayerIdentity.Local.RequestTeamSwapRpc();
            cy += 60;
            if (Event.current.type == EventType.Repaint) lobbyHeight = cy - 232 + 6;

            // alt: başlat / ayrıl
            float by = Mathf.Max(cy + (sign ? 14 : 0), H - (sign ? 270 : 250));
            if (Net.IsServer)
            {
                NpcSpawner spawner = NpcSpawner.Instance;
                if (spawner != null)
                    spawner.FillEmptyTeamWithBots = DiamondToggle(new Rect(x, by, 620, 30), spawner.FillEmptyTeamWithBots, "Oyuncusu olmayan takımı botla doldur (test)");
                if (MenuItem(sign ? new Rect(SignBx, by + 42, SignW, SignH) : new Rect(x, by + 50, 620, 56), gm != null && gm.Phase == GamePhase.End ? "YENİ MAÇ BAŞLAT" : "MAÇI BAŞLAT", false, true, 36)) gm?.StartMatch();
                if (MenuItem(sign ? new Rect(SignBx + 90, by + 146, SignW - 180, 64) : new Rect(x, by + 116, 300, 44), "AYRIL", false, true, 26)) Leave();
            }
            else
            {
                Shadowed(new Rect(x, by + 10, 700, 30), "Host'un maçı başlatması bekleniyor...", menuTag);
                if (MenuItem(sign ? new Rect(SignBx + 90, by + 60, SignW - 180, 64) : new Rect(x, by + 70, 300, 44), "AYRIL", false, true, 26)) Leave();
            }
            if (!string.IsNullOrEmpty(status)) Shadowed(new Rect(x, H - (sign ? 48 : 60), 900, 34), status, UiTheme.Style("sub"));
        }

        // ------------------------------------------------------------------ Otomatik test (komut satırı)

        static string ArgValue(string name)
        {
            string[] a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        IEnumerator MenuShot(string path)
        {
            yield return new WaitForSeconds(4f);
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[Autotest] Menü görüntüsü: " + path);
        }

        IEnumerator Autotest()
        {
            Debug.Log("[Autotest] Başladı.");
            float t0 = Time.realtimeSinceStartup;
            while (PlayerIdentity.Local == null && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            if (PlayerIdentity.Local == null)
            {
                Debug.Log("[Autotest] HATA: oyuncu doğmadı.");
                yield break;
            }
            PlayerIdentity me = PlayerIdentity.Local;
            Debug.Log($"[Autotest] Bağlandı. İstemci {Net.LocalClientId}, takım {me.Team}, oyuncu sayısı {PlayerIdentity.All.Count}");

            GameManager gm = GameManager.Instance;
            gm.LocalMessage += m => Debug.Log($"[Autotest] Host mesajı: {m}");
            bool sameTeam = Array.IndexOf(Environment.GetCommandLineArgs(), "-gbSameTeam") >= 0;
            if (sameTeam && !Net.IsServer)
            {
                yield return new WaitForSeconds(0.5f);
                if (me.Team != TeamId.A) me.RequestTeamSwapRpc();
                float sw = Time.realtimeSinceStartup;
                while (me.Team != TeamId.A && Time.realtimeSinceStartup - sw < 5f) yield return null;
                Debug.Log($"[Autotest] Aynı takım testi: takımım {me.Team}");
            }

            // Host rolü: ikinci oyuncu gelince maçı başlatır.
            if (Net.IsServer)
            {
                float w = Time.realtimeSinceStartup;
                while (Net.ConnectedClientsIds.Count < 2 && Time.realtimeSinceStartup - w < 120f) yield return null;
                Debug.Log($"[Autotest] Host: bağlı istemci {Net.ConnectedClientsIds.Count}. Maç başlıyor.");
                yield return new WaitForSeconds(sameTeam ? 3f : 1f);
                gm.StartMatch();
            }

            while (gm.Phase != GamePhase.Hide) yield return null;
            Debug.Log($"[Autotest] Saklama fazı. Takım {me.Team}, kalan {gm.TimeRemaining:0} sn");
            yield return new WaitForSeconds(1f);

            // A takımı her bölgenin ilk tezgâhlarına, B son tezgâhlarına saklar (farklı yerler).
            HideSpot SpotFor(TeamId team, ZoneId zone, int k = 0)
            {
                var list = HideSpot.All.FindAll(s => s.Zone == zone && s.HasCounter);
                list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                return team == TeamId.A ? list[k] : list[list.Count - 1 - k];
            }

            var controller = me.GetComponent<PlayerController>();
            foreach (ZoneId zone in new[] { ZoneId.Inner, ZoneId.Middle, ZoneId.Outer })
                for (int k = 0; k < ScoreBoard.StashesPerZone; k++)
                {
                    gm.RequestHide(SpotFor(me.Team, zone, k));
                    yield return new WaitForSeconds(0.4f);
                }
            Debug.Log($"[Autotest] Saklanan bölgeler (senkron): İç {gm.HasPlaced(me.Team, ZoneId.Inner)}, Orta {gm.HasPlaced(me.Team, ZoneId.Middle)}, Dış {gm.HasPlaced(me.Team, ZoneId.Outer)}");

            if (Net.IsServer)
            {
                TeamId other = me.Team == TeamId.A ? TeamId.B : TeamId.A;
                float w = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - w < 30f &&
                       !(gm.HasPlaced(other, ZoneId.Inner) && gm.HasPlaced(other, ZoneId.Middle) && gm.HasPlaced(other, ZoneId.Outer)))
                    yield return null;
                Debug.Log($"[Autotest] Host: rakip takım saklaması İç {gm.HasPlaced(other, ZoneId.Inner)} Orta {gm.HasPlaced(other, ZoneId.Middle)} Dış {gm.HasPlaced(other, ZoneId.Outer)}. Arama fazına geçiliyor.");
                gm.DebugSkipPhase();
            }

            while (gm.Phase != GamePhase.Search) yield return null;
            string choiceShot = ArgValue("-gbChoiceShot");
            if (choiceShot != null)
            {
                yield return new WaitForSeconds(0.3f);
                ScreenCapture.CaptureScreenshot(choiceShot);   // bölge seçme paneli (autotest'te 2 sn açık)
                Debug.Log("[Autotest] Bölge seçimi görüntüsü: " + choiceShot);
            }
            yield return new WaitForSeconds(2f);
            int npcCount = FindObjectsByType<NpcAgent>(FindObjectsInactive.Exclude).Length;
            Debug.Log($"[Autotest] Arama fazı. Gördüğüm NPC: {npcCount}, oyuncular: {PlayerIdentity.All.Count}, puan A {gm.Points(TeamId.A)} B {gm.Points(TeamId.B)}, kalan {gm.TimeRemaining:0} sn");
            foreach (PlayerIdentity p in PlayerIdentity.All)
                if (p != null) Debug.Log($"[Autotest] Oyuncu: {p.DisplayName} takım {p.Team}{(p.IsBot ? " (bot)" : "")}{(p == me ? " (ben)" : "")} bölge {gm.Zones?.GetZoneAt(p.transform.position)}");

            // Takım arkadaşı görünümü: arkadaşın 5 m arkasına geçip ekran görüntüsü (ad etiketi + haritada yeşil nokta)
            string mateShot = ArgValue("-gbMateShot");
            if (mateShot != null)
            {
                PlayerIdentity mate = PlayerIdentity.All.Find(p => p != null && p != me && p.Team == me.Team);
                if (mate != null)
                {
                    var ctl = me.GetComponent<PlayerController>();
                    Vector3 back = mate.transform.position - mate.transform.forward * 5f;
                    ctl.Teleport(back, Quaternion.LookRotation(mate.transform.position - back));
                    var tpc = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
                    if (tpc != null) tpc.SnapBehindTarget();
                    yield return new WaitForSeconds(1.5f);
                    ScreenCapture.CaptureScreenshot(mateShot);
                    Debug.Log($"[Autotest] Arkadaş görüntüsü: {mateShot} (arkadaş {mate.DisplayName})");
                    yield return new WaitForSeconds(0.5f);
                }
                else Debug.Log("[Autotest] Takım arkadaşı yok, arkadaş görüntüsü alınmadı.");
            }

            // performans: 3 sn'lik ortalama kare süresi
            {
                int frames = 0;
                float t0f = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0f < 3f) { frames++; yield return null; }
                float dt = (Time.realtimeSinceStartup - t0f) / Mathf.Max(1, frames);
                Debug.Log($"[Autotest] Performans: ortalama {1f / dt:0} FPS ({dt * 1000f:0.0} ms), ekran {Screen.width}x{Screen.height}");
                string[] a = Environment.GetCommandLineArgs();
                int si = Array.IndexOf(a, "-gbShot");
                if (si >= 0 && si + 1 < a.Length)
                {
                    ScreenCapture.CaptureScreenshot(a[si + 1]);
                    Debug.Log("[Autotest] Ekran görüntüsü: " + a[si + 1]);
                }
            }

            Vector3 firstNpc = Vector3.zero;
            NpcAgent anyNpc = FindAnyObjectByType<NpcAgent>();
            if (anyNpc != null) firstNpc = anyNpc.transform.position;
            yield return new WaitForSeconds(2f);
            if (anyNpc != null)
                Debug.Log($"[Autotest] Bir NPC 2 sn'de {Vector3.Distance(firstNpc, anyNpc.transform.position):0.0} m hareket etti (host'tan senkron).");

            // İstemci rolü: rakibin iç bölgedeki parasını arar (+100 ₺ beklenir).
            if (!Net.IsServer)
            {
                TeamId enemy = me.Team == TeamId.A ? TeamId.B : TeamId.A;
                HideSpot target = SpotFor(enemy, ZoneId.Inner);
                int before = me.Money;
                controller.Teleport(NpcAgent.StandPoint(target), Quaternion.LookRotation(-target.transform.forward));
                yield return new WaitForSeconds(0.6f);
                gm.RequestSearch(target);
                yield return new WaitForSeconds(1f);
                Debug.Log($"[Autotest] Rakip parası arandı ({target.name}). Param {before} → {me.Money}");

                // Nişan pozu ekran görüntüsü (karakter modeli testi)
                string aimShot = ArgValue("-gbAimShot");
                var aimGun = me.GetComponent<Revolver>();
                if (aimShot != null && aimGun != null)
                {
                    aimGun.DebugForceAim = true;
                    yield return new WaitForSeconds(0.8f);
                    ScreenCapture.CaptureScreenshot(aimShot);
                    yield return new WaitForSeconds(0.3f);
                    aimGun.DebugForceAim = false;
                    Debug.Log("[Autotest] Nişan ekran görüntüsü: " + aimShot);
                }

                // En yakın NPC'ye ateş (yanlış vuruş: kırmızı daire beklenir).
                NpcAgent closest = null;
                float best = float.MaxValue;
                foreach (NpcAgent n in FindObjectsByType<NpcAgent>(FindObjectsInactive.Exclude))
                {
                    float d = Vector3.Distance(n.transform.position, me.transform.position);
                    if (d < best) { best = d; closest = n; }
                }
                var gun = me.GetComponent<Revolver>();
                if (closest != null && gun != null)
                {
                    Vector3 eye = me.transform.position + Vector3.up * 1.5f;
                    gun.FireRay(new Ray(eye, (closest.transform.position + Vector3.up * 1.2f - eye).normalized));
                    yield return new WaitForSeconds(1f);
                    Debug.Log($"[Autotest] {best:0.0} m'deki NPC'ye ateş edildi. Mermi {gun.Ammo}, kırmızı daire {AlertCircles.Active.Count}");
                }

                // Kapı testi: iç bölge kapanırken bir kapının dış tarafında durup kepengin inişini çek.
                string gateShot = ArgValue("-gbGateShot");
                if (gateShot != null)
                {
                    var gate = GameObject.Find("Bariyer_Ic_05");
                    if (gate != null)
                    {
                        Transform gt = gate.transform;
                        Vector3 p1 = gt.position + gt.forward * 5f, p2 = gt.position - gt.forward * 5f;
                        Vector3 stand = gm.Zones.GetZoneAt(p1) == ZoneId.Inner ? p2 : p1;
                        controller.Teleport(stand, Quaternion.LookRotation(gt.position - stand));
                        var tpc = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
                        if (tpc != null) tpc.SnapBehindTarget();
                        bool closed = false;
                        gm.Zones.ZoneClosed += z => { if (z == ZoneId.Inner) closed = true; };
                        float w0 = Time.realtimeSinceStartup;
                        while (!closed && Time.realtimeSinceStartup - w0 < 20f) yield return null;
                        yield return new WaitForSeconds(0.9f);
                        ScreenCapture.CaptureScreenshot(gateShot + "_iniyor.png");
                        yield return new WaitForSeconds(2.6f);
                        ScreenCapture.CaptureScreenshot(gateShot + "_indi.png");
                        Debug.Log($"[Autotest] Kapı testi: iç bölge kapandı={closed}, oyuncu {me.transform.position}, kapı {gt.position}");
                    }
                }
            }
            else
            {
                // Host rolü: istemcinin aramasını bekleyip maçı bitirir.
                yield return new WaitForSeconds(6f);
                if (ArgValue("-gbGateShot") != null)
                {
                    gm.Zones.DebugSkipTo(119f);   // iç bölge ~1 sn sonra kapanır
                    Debug.Log("[Autotest] Host: iç bölge kapanışı öne alındı.");
                    yield return new WaitForSeconds(7f);
                }
                foreach (PlayerIdentity p in PlayerIdentity.All)
                    if (p != me && !p.IsBot) Debug.Log($"[Autotest] Host: diğer oyuncu ({p.Team}) konumu {p.transform.position}");
                Debug.Log($"[Autotest] Host: puan A {gm.Points(TeamId.A)} B {gm.Points(TeamId.B)}. Maç bitiriliyor.");
                gm.DebugSkipPhase();
            }

            while (gm.Phase == GamePhase.Search) yield return null;
            Debug.Log($"[Autotest] Faz {gm.Phase}. Son puan A {gm.Points(TeamId.A)} B {gm.Points(TeamId.B)}. Bitti.");
        }
    }
}
