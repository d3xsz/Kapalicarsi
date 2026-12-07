using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>
    /// Tab basılıyken puan tablosu (sade dil: kutu yok, yumuşak koyu gölge, ince çizgiler, baklavalar).
    /// Her takım: takım rengi baklava + ad, takım puanı; oyuncu satırları:
    /// öldürme, ölüm, kazanılan para, ping. Kendi takımın üstte, kendi adın altın. Veriler PlayerIdentity / GameManager'dan.
    /// Düzenleyicide önizleme: BuildPreview(kamera).
    /// </summary>
    public partial class Scoreboard : MonoBehaviour
    {
        static readonly Color Cream = new Color(0.957f, 0.91f, 0.816f);
        static readonly Color Gold = new Color(0.84f, 0.675f, 0.33f);
        static readonly Color Red = new Color(0.886f, 0.376f, 0.33f);
        static readonly Color Green = new Color(0.43f, 0.82f, 0.47f);
        static readonly Color Yellow = new Color(0.95f, 0.78f, 0.3f);
        static readonly Color Grey = new Color(0.62f, 0.58f, 0.53f);

        const float PanelW = 1000f, RowH = 34f;
        static readonly float[] ColX = { 120f, 240f, 360f, 470f };   // panel ortasına göre: öldürme, ölüm, para, ping
        static readonly string[] ColNames = { "ÖLDÜRME", "ÖLÜM", "PARA", "PİNG" };

        Canvas canvas;
        RectTransform panel, content;
        Image shade;
        bool built;

        class TeamBlock
        {
            public RectTransform root;
            public Image mark;
            public Text name, tag, points, pointsLabel, detail;
            public RectTransform rowsRoot;
            public readonly List<Row> rows = new List<Row>();
        }
        class Row { public RectTransform root; public Text name, tag; public Text[] cols; public Image line; }
        readonly TeamBlock[] blocks = new TeamBlock[2];

        struct Entry { public string name; public bool me, bot; public int kills, deaths, items, ping; }

        void Start() { if (!built) Build(); }

        static Sprite Sp(string name) => UiTheme.UiSprite("Sade/" + name);

        static Image Img(Transform parent, string name, string sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
            => UiTheme.Image(parent, name, sprite != null ? Sp(sprite) : UiTheme.FillSprite, color, anchor, pivot, pos, size);

        static Text Txt(Transform parent, string name, string text, Font font, int size, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, TextAnchor align)
        {
            var t = UiTheme.Label(parent, name, text, font, size, color, anchor, pivot, pos, box, align);
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(0f, -Mathf.Max(1.5f, size * 0.07f));
            return t;
        }

        static string Spaced(string s) => string.Join(" ", s.ToCharArray());

        // ------------------------------------------------------------------ Kurulum

        void Build()
        {
            built = true;
            canvas = UiTheme.MakeCanvas(transform, "PuanTablosu", 8);
            var c = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);

            var dim = Img(canvas.transform, "Karartma", null, new Color(0.02f, 0.015f, 0.01f, 0.6f), c, c, Vector2.zero, Vector2.zero);
            UiTheme.Stretch(dim.rectTransform, 0);
            panel = UiTheme.Rect(canvas.transform, "Tablo", c, c, new Vector2(0, 10), new Vector2(PanelW, 800));
            shade = Img(panel, "Golge", "Golge", new Color(1, 1, 1, 1f), c, c, Vector2.zero, new Vector2(PanelW + 420, 900));

            Txt(panel, "Baslik", Spaced("PUAN TABLOSU"), UiTheme.Semi, 16, Gold, top, top, new Vector2(0, -8), new Vector2(600, 24), TextAnchor.MiddleCenter);
            var div = Img(panel, "Cizgi", "Cizgi", new Color(Cream.r, Cream.g, Cream.b, 0.85f), top, c, new Vector2(0, -42), new Vector2(PanelW, 4));
            Img(panel, "Baklava", "Baklava", Gold, top, c, new Vector2(0, -42), new Vector2(12, 12));

            // sütun başlıkları (bir kez, üstte)
            for (int i = 0; i < ColX.Length; i++)
                Txt(panel, "Sutun", Spaced(ColNames[i]), UiTheme.Semi, 11, new Color(Cream.r, Cream.g, Cream.b, 0.6f), top, c,
                    new Vector2(ColX[i], -66), new Vector2(110, 18), TextAnchor.MiddleCenter);
            Txt(panel, "SutunAd", Spaced("OYUNCU"), UiTheme.Semi, 11, new Color(Cream.r, Cream.g, Cream.b, 0.6f), top, new Vector2(0f, 0.5f),
                new Vector2(-PanelW / 2f + 44, -66), new Vector2(200, 18), TextAnchor.MiddleLeft);

            content = UiTheme.Rect(panel, "Icerik", top, top, new Vector2(0, -84), new Vector2(PanelW, 700));
            for (int t = 0; t < 2; t++) blocks[t] = MakeBlock(t);
            SkinSigns();
            canvas.enabled = false;
        }

        TeamBlock MakeBlock(int index)
        {
            var b = new TeamBlock();
            var top = new Vector2(0.5f, 1f);
            var left = new Vector2(0f, 0.5f);
            b.root = UiTheme.Rect(content, "Takim" + index, top, top, Vector2.zero, new Vector2(PanelW, 300));
            b.mark = Img(b.root, "Isaret", "Baklava", Color.white, top, new Vector2(0.5f, 0.5f), new Vector2(-PanelW / 2f + 16, -34), new Vector2(18, 18));
            b.name = Txt(b.root, "Ad", "", UiTheme.Semi, 22, Cream, top, left, new Vector2(-PanelW / 2f + 44, -33), new Vector2(300, 30), TextAnchor.MiddleLeft);
            b.tag = Txt(b.root, "Etiket", "", UiTheme.Medium, 13, Gold, top, left, new Vector2(-PanelW / 2f + 200, -25), new Vector2(200, 20), TextAnchor.MiddleLeft);
            b.detail = Txt(b.root, "Detay", "", UiTheme.Body, 14, new Color(Cream.r, Cream.g, Cream.b, 0.72f), top, left, new Vector2(-PanelW / 2f + 44, -50), new Vector2(500, 20), TextAnchor.MiddleLeft);
            b.points = Txt(b.root, "Puan", "0", UiTheme.Medium, 40, Cream, top, new Vector2(1f, 0.5f), new Vector2(PanelW / 2f - 64, -34), new Vector2(160, 50), TextAnchor.MiddleRight);
            b.pointsLabel = Txt(b.root, "PuanYazi", Spaced("PUAN"), UiTheme.Semi, 11, Gold, top, new Vector2(1f, 0.5f), new Vector2(PanelW / 2f - 10, -38), new Vector2(60, 18), TextAnchor.MiddleRight);
            Img(b.root, "Cizgi", "CizgiSol", new Color(Cream.r, Cream.g, Cream.b, 0.45f), top, left, new Vector2(-PanelW / 2f + 10, -68), new Vector2(PanelW - 20, 3));
            b.rowsRoot = UiTheme.Rect(b.root, "Satirlar", top, top, new Vector2(0, -74), new Vector2(PanelW, 200));
            return b;
        }

        Row MakeRow(TeamBlock b, int i)
        {
            var top = new Vector2(0.5f, 1f);
            var c = new Vector2(0.5f, 0.5f);
            var r = new Row();
            r.root = UiTheme.Rect(b.rowsRoot, "Oyuncu", top, top, new Vector2(0, -i * RowH), new Vector2(PanelW, RowH));
            r.line = Img(r.root, "Ayrac", null, new Color(Cream.r, Cream.g, Cream.b, 0.08f), new Vector2(0.5f, 0f), c, new Vector2(0, 0), new Vector2(PanelW - 40, 1));
            r.name = Txt(r.root, "Ad", "", UiTheme.Medium, 18, Cream, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-PanelW / 2f + 44, 0), new Vector2(360, 28), TextAnchor.MiddleLeft);
            r.tag = Txt(r.root, "Etiket", "", UiTheme.Semi, 11, Grey, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-PanelW / 2f + 44, 0), new Vector2(60, 20), TextAnchor.MiddleLeft);
            r.cols = new Text[ColX.Length];
            for (int k = 0; k < ColX.Length; k++)
                r.cols[k] = Txt(r.root, "Deger", "", UiTheme.Medium, 18, Cream, new Vector2(0.5f, 0.5f), c, new Vector2(ColX[k], 0), new Vector2(110, 28), TextAnchor.MiddleCenter);
            b.rows.Add(r);
            return r;
        }

        // ------------------------------------------------------------------ Doldurma

        void Fill(TeamBlock b, TeamId team, bool mine, int points, int found, int hits, List<Entry> players, float y)
        {
            b.root.anchoredPosition = new Vector2(0, -y);
            Color tc = UiTheme.TeamColor(team);
            b.mark.color = Color.Lerp(tc, Color.white, 0.25f);
            b.name.text = team == TeamId.A ? "A TAKIMI" : "B TAKIMI";
            b.tag.text = mine ? Spaced("SENİN TAKIMIN") : "";
            b.tag.rectTransform.anchoredPosition = new Vector2(-PanelW / 2f + 52 + Mathf.Min(b.name.preferredWidth, 240f), -34);
            b.points.text = points.ToString();
            b.detail.text = "";   // öldürme / ölüm / para sütunları zaten var

            while (b.rows.Count < players.Count) MakeRow(b, b.rows.Count);
            for (int i = 0; i < b.rows.Count; i++)
            {
                var r = b.rows[i];
                bool on = i < players.Count;
                r.root.gameObject.SetActive(on);
                if (!on) continue;
                var p = players[i];
                r.name.text = p.name;
                r.name.color = p.me ? Gold : Cream;
                r.tag.text = p.bot ? Spaced("BOT") : p.me ? Spaced("SEN") : "";
                r.tag.color = p.me ? Gold : Grey;
                r.tag.rectTransform.anchoredPosition = new Vector2(-PanelW / 2f + 52 + Mathf.Min(r.name.preferredWidth, 340f), 0);
                r.cols[0].text = p.kills.ToString();
                r.cols[1].text = p.deaths.ToString();
                r.cols[2].text = p.items > 0 ? $"{p.items} ₺" : "–";
                r.cols[2].color = p.items > 0 ? Gold : Cream;
                if (p.bot || p.ping < 0) { r.cols[3].text = "–"; r.cols[3].color = Grey; }
                else
                {
                    r.cols[3].text = p.ping.ToString();
                    r.cols[3].color = p.ping < 60 ? Green : p.ping < 120 ? Yellow : Red;
                }
            }
        }

        float BlockHeight(int rows) => 74f + rows * RowH + 34f;

        void Layout(TeamId first, int[] pts, int[] found, int[] hits, List<Entry>[] lists, bool haveMe)
        {
            float y = 0;
            for (int k = 0; k < 2; k++)
            {
                TeamId t = k == 0 ? first : first.Other();
                int ti = (int)t;
                Fill(blocks[k], t, haveMe && k == 0, pts[ti], found[ti], hits[ti], lists[ti], y);
                y += BlockHeight(lists[ti].Count);
            }
            float total = 84f + y;
            panel.sizeDelta = new Vector2(PanelW, total);
            shade.rectTransform.sizeDelta = new Vector2(PanelW + 420, total + 200);
            FitBoard(total);
        }

        // ------------------------------------------------------------------ Güncelleme

        void Update()
        {
            if (!built || !Application.isPlaying) return;
            GameManager gm = GameManager.Instance;
            bool inMatch = gm != null && (gm.Phase == GamePhase.Hide || gm.Phase == GamePhase.Search);
            var kb = Keyboard.current;
            bool show = inMatch && kb != null && kb.tabKey.isPressed;
            if (canvas.enabled != show) canvas.enabled = show;
            if (!show) return;

            PlayerIdentity me = PlayerIdentity.Local;
            var lists = new[] { new List<Entry>(), new List<Entry>() };
            foreach (PlayerIdentity p in PlayerIdentity.All)
            {
                if (p == null) continue;
                lists[(int)p.Team].Add(new Entry
                {
                    name = p.DisplayName, me = p == me, bot = p.IsBot,
                    kills = p.Kills, deaths = p.Deaths, items = p.MoneyEarned, ping = p.Ping
                });
            }
            foreach (var l in lists)
                l.Sort((a, b) => a.me != b.me ? (a.me ? -1 : 1) : b.kills != a.kills ? b.kills.CompareTo(a.kills) : b.items.CompareTo(a.items));
            TeamId first = me != null ? me.Team : TeamId.A;
            Layout(first,
                   new[] { gm.Points(TeamId.A), gm.Points(TeamId.B) },
                   new[] { gm.ItemsFound(TeamId.A), gm.ItemsFound(TeamId.B) },
                   new[] { gm.CorrectHits(TeamId.A), gm.CorrectHits(TeamId.B) },
                   lists, me != null);
        }

        /// <summary>Düzenleyici önizlemesi: örnek verilerle açık gösterir.</summary>
        public void BuildPreview(Camera cam)
        {
            if (!built) Build();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.03f;
            canvas.enabled = true;
            var a = new List<Entry>
            {
                new Entry { name = "DenizArhn", me = true, kills = 3, deaths = 1, items = 400, ping = 0 },
                new Entry { name = "PlayerTwo", kills = 1, deaths = 2, items = 0, ping = 48 },
                new Entry { name = "Bot 12", bot = true, kills = 0, deaths = 1, items = 0, ping = -1 },
            };
            var b = new List<Entry>
            {
                new Entry { name = "GameDevTR", kills = 2, deaths = 3, items = 100, ping = 87 },
                new Entry { name = "Misafir", kills = 1, deaths = 2, items = 0, ping = 143 },
            };
            Layout(TeamId.A, new[] { 18, 13 }, new[] { 1, 1 }, new[] { 4, 1 }, new[] { a, b }, true);
        }
    }
}
