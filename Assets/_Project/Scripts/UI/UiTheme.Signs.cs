using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>
    /// Tabela tarzı arayüz parçaları (dükkân tabelalarının dili: ceviz, altın çizgi, yeşil/bordo zemin, Cinzel yazı).
    /// Görseller ve ölçüler: Tools/ui_tabela.py -> Resources/UI/Tabela. Ayar: GameSettings.SignButtons.
    /// OnGUI için GuiSign / GuiPanel / GuiChain, uGUI için SignSkin.
    /// </summary>
    public static partial class UiTheme
    {
        public static readonly Color SignGold = Hex("E2B65E");

        /// <summary>height 0: dokuz dilim (köşe sabit); değilse üç dilim (uçlar yükseklikle ölçeklenir).</summary>
        public readonly struct SignShape
        {
            public readonly float height, cap, pad, px;
            public SignShape(float height, float cap, float pad, float px) { this.height = height; this.cap = cap; this.pad = pad; this.px = px; }
        }

        public static SignShape ShapeOf(string name)
        {
            if (name.StartsWith("Tabela_")) return new SignShape(72f, 88f, 8f, 3f);
            if (name.StartsWith("Levha_")) return new SignShape(38f, 32f, 5f, 4f);
            if (name.StartsWith("PanoK_")) return new SignShape(0f, 18f, 5f, 2f);
            return new SignShape(0f, 44f, 8f, 2f);   // Pano_
        }

        static readonly Dictionary<string, Texture2D> signTex = new Dictionary<string, Texture2D>();
        static GUIStyle signText;

        static Texture2D SignTex(string name)
        {
            if (!signTex.TryGetValue(name, out var t) || t == null) signTex[name] = t = Resources.Load<Texture2D>("UI/Tabela/" + name);
            return t;
        }

        /// <summary>uGUI için sprite; plain: dilimsiz (Madalyon, HaritaHalka).</summary>
        public static Sprite SignSprite(string name, bool plain = false)
        {
            string key = "tabela:" + name;
            if (sprites.TryGetValue(key, out var s) && s != null) return s;
            var tex = SignTex(name);
            if (tex == null) return FillSprite;
            SignShape h = ShapeOf(name);
            float b = plain ? 0f : h.cap * h.px, v = plain || h.height > 0f ? 0f : b;
            s = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, v, b, v));
            sprites[key] = s;
            return s;
        }

        // ------------------------------------------------------------------ OnGUI

        /// <summary>Dilim sınırları tam piksele oturur, yoksa birleşim yerinde ince çizgi görünür.</summary>
        static float Snap(float v) => Mathf.Round(v * GuiScale) / GuiScale;

        static void Slices(UnityEngine.Rect r, string name)
        {
            var tex = SignTex(name);
            if (tex == null) return;
            SignShape h = ShapeOf(name);
            bool three = h.height > 0f;
            float k = three ? r.height / h.height : 1f, c = Snap(h.cap * k);
            float x0 = Snap(r.x - h.pad * k), x3 = Snap(r.xMax + h.pad * k), y0 = Snap(r.y - h.pad * k), y3 = Snap(r.yMax + h.pad * k);
            float u = h.cap * h.px / tex.width, e = h.px / tex.width;
            for (int i = 0; i < 3; i++)
            {
                float xa = i == 0 ? x0 : i == 1 ? x0 + c : x3 - c, xb = i == 0 ? x0 + c : i == 1 ? x3 - c : x3;
                float ua = i == 0 ? 0f : i == 1 ? u + e : 1f - u, ub = i == 0 ? u : i == 1 ? 1f - u - e : 1f;
                if (three) { GUI.DrawTextureWithTexCoords(UnityEngine.Rect.MinMaxRect(xa, y0, xb, y3), tex, UnityEngine.Rect.MinMaxRect(ua, 0, ub, 1)); continue; }
                for (int j = 0; j < 3; j++)
                {
                    float ya = j == 0 ? y0 : j == 1 ? y0 + c : y3 - c, yb = j == 0 ? y0 + c : j == 1 ? y3 - c : y3;
                    float va = j == 0 ? 1f - u : j == 1 ? u + e : 0f, vb = j == 0 ? 1f : j == 1 ? 1f - u - e : u;
                    GUI.DrawTextureWithTexCoords(UnityEngine.Rect.MinMaxRect(xa, ya, xb, yb), tex, UnityEngine.Rect.MinMaxRect(ua, va, ub, vb));
                }
            }
        }

        /// <summary>Tabela (big) ya da levha zemini + ortada yaldızlı Cinzel yazı. color: Ceviz, Bordo.</summary>
        public static void GuiSign(UnityEngine.Rect r, string text, int fontSize, bool big, string color, bool enabled, bool bright)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = enabled ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.8f);
            Slices(r, (big ? "Tabela_" : "Levha_") + color);
            GUI.color = old;
            // kabartma yazı: altta koyu gölge, üst kenarda ışık
            var st = SignText(fontSize);
            float o = Mathf.Max(1f, fontSize * 0.05f);
            void Put(float dx, float dy, Color col) { st.normal.textColor = col; GUI.Label(new UnityEngine.Rect(r.x + dx, r.y + dy, r.width, r.height), text, st); }
            Put(o, o * 1.6f, new Color(0, 0, 0, 0.85f));
            Put(-o * 0.5f, o * 0.5f, new Color(0.1f, 0.05f, 0.02f, 0.8f));
            if (enabled) Put(0, -o * 0.6f, Hex("FFF0C4", bright ? 1f : 0.75f));
            Put(0, 0, !enabled ? Hex("A8967A") : bright ? Hex("FFE2A0") : SignGold);
        }

        static GUIStyle SignText(int fontSize)
        {
            signText ??= new GUIStyle { font = TitleBold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            signText.fontSize = fontSize;
            return signText;
        }

        public static float GuiSignTextWidth(string text, int fontSize) => SignText(fontSize).CalcSize(new GUIContent(text)).x;

        /// <summary>Büyük panel zemini (ceviz kenar, altın çizgi, koyu ceviz).</summary>
        public static void GuiPanel(UnityEngine.Rect r)
        {
            if (Event.current.type == EventType.Repaint) Slices(r, "Pano_Ceviz");
        }

        /// <summary>Dolu, çerçevesiz tuş zemini.</summary>
        public static void GuiKey(UnityEngine.Rect r, Color tint)
        {
            var tex = SignTex("Tus");
            if (tex == null || Event.current.type != EventType.Repaint) return;
            var old = GUI.color; GUI.color = tint; GUI.DrawTexture(r, tex); GUI.color = old;
        }

        /// <summary>Ana başlık tabelası, 800 x 160 (üstündeki tepelik 34 birim yukarı taşar).</summary>
        public static void GuiTitleSign(float x, float y)
        {
            var tex = SignTex("Baslik");
            if (tex != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(new UnityEngine.Rect(Snap(x - 12f), Snap(y - 46f), 824f, 218f), tex);
        }

        /// <summary>Dikey zincir (tabelaların arası).</summary>
        public static void GuiChain(float cx, float y0, float y1)
        {
            var tex = SignTex("Zincir");
            if (tex == null || Event.current.type != EventType.Repaint) return;
            for (float y = y0; y < y1 - 0.5f; y += 20f)
            {
                float h = Mathf.Min(20f, y1 - y);
                GUI.DrawTextureWithTexCoords(new UnityEngine.Rect(cx - 5f, y, 10f, h), tex, new UnityEngine.Rect(0, 1f - h / 20f, 1, h / 20f));
            }
        }
    }

    /// <summary>
    /// uGUI ekranlarının iki görünümü: tabela tarzı ve eski sade görünüm. Ekranlar kurulurken farkları buraya yazar;
    /// ayar değişince hepsi birden uygulanır (ekran yeniden kurulmaz).
    /// </summary>
    public class SignSkin : MonoBehaviour
    {
        readonly List<Action<bool>> changes = new List<Action<bool>>();
        bool? applied;

        public static bool On => GameSettings.SignButtons;

        static readonly System.Globalization.CultureInfo Tr = new System.Globalization.CultureInfo("tr-TR");

        /// <summary>Tabela yazısı için Türkçe büyük harf (Cinzel küçük i'yi noktasız çizer); sade görünümde yazı aynen kalır.</summary>
        public static string Upper(string s) => On ? s.ToUpper(Tr) : s;

        public static SignSkin Of(Component c) => c.TryGetComponent(out SignSkin s) ? s : c.gameObject.AddComponent<SignSkin>();

        void Update() { if (applied != On) Apply(); }

        public void Apply()
        {
            applied = On;
            foreach (var a in changes) a(On);
        }

        public void Add(Action<bool> change) { changes.Add(change); applied = null; }

        /// <summary>Zemin görseli; size görünen ölçüdür (gölge payı dışarıda kalır). Parent'ın en altına konur.</summary>
        public static Image Plate(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var i = UiTheme.Image(parent, "TabelaZemin", UiTheme.SignSprite(name), Color.white, anchor, pivot, Vector2.zero, Vector2.zero, true);
            i.transform.SetAsFirstSibling();
            Fit(i, name, pos, size);
            return i;
        }

        /// <summary>Zemini yeni ölçüye getirir.</summary>
        public static void Fit(Image i, string name, Vector2 pos, Vector2 size)
        {
            var h = UiTheme.ShapeOf(name);
            float k = h.height > 0f ? size.y / h.height : 1f;
            i.sprite = UiTheme.SignSprite(name);
            i.pixelsPerUnitMultiplier = h.px / k;
            var rt = i.rectTransform;
            rt.sizeDelta = size + Vector2.one * (2f * h.pad * k);
            rt.anchoredPosition = pos + (rt.pivot - new Vector2(0.5f, 0.5f)) * (2f * h.pad * k);
        }

        /// <summary>Yalnız tabela tarzında görünen zemin.</summary>
        public Image AddPlate(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var i = Plate(parent, name, anchor, pivot, pos, size);
            Add(on => i.enabled = on);
            return i;
        }

        /// <summary>Yalnız eski sade görünümde görünen parçalar (parent'ın doğrudan çocukları, adla).</summary>
        public void PlainOnly(Transform parent, params string[] names)
        {
            foreach (Transform t in parent)
                if (Array.IndexOf(names, t.name) >= 0 && t.TryGetComponent(out Graphic g)) Add(on => g.enabled = !on);
        }

        public void Style(Text t, Font font, int size, Color? color = null)
        {
            Font f0 = t.font; int s0 = t.fontSize; Color c0 = t.color;
            Add(on =>
            {
                t.font = on ? font : f0;
                t.fontSize = on ? size : s0;
                if (color.HasValue) t.color = on ? color.Value : c0;
            });
        }

        public void Place(RectTransform rt, Vector2 pos, Vector2? size = null)
        {
            Vector2 p0 = rt.anchoredPosition, s0 = rt.sizeDelta;
            Add(on => { rt.anchoredPosition = on ? pos : p0; if (size.HasValue) rt.sizeDelta = on ? size.Value : s0; });
        }

        /// <summary>Baklava tuşların hepsi (TusZemin / TusCerceve): dolu ceviz tuş, çerçevesiz.</summary>
        public void Keys(Transform root)
        {
            foreach (Image i in root.GetComponentsInChildren<Image>(true))
                if (i.name == "TusZemin") Key(i);
                else if (i.name == "TusCerceve") { Image frame = i; Add(on => frame.enabled = !on); }
        }

        /// <summary>parent'ın çocuğu olan tek baklava: zemini dolu tuş olur, çerçevesi gizlenir.</summary>
        public void Key(Transform parent, string fill, string frame, float k = 0.82f)
        {
            PlainOnly(parent, frame);
            Key(parent.Find(fill).GetComponent<Image>(), k);
        }

        void Key(Image i, float k = 0.82f)
        {
            Sprite s0 = i.sprite; Color c0 = i.color; Vector2 z0 = i.rectTransform.sizeDelta;
            Add(on =>
            {
                i.sprite = on ? UiTheme.SignSprite("Tus", true) : s0;
                i.color = on ? Color.white : c0;
                i.rectTransform.sizeDelta = on ? z0 * k : z0;   // kare, aynı boydaki baklavadan büyük görünür
            });
        }
    }
}
