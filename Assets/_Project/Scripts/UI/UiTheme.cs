using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>
    /// Ortak arayüz teması (Kapalıçarşı UI kılavuzu):
    /// - Renkler (Cream = ana yazı): zemin #2B2B2B, panel #39312C (yarı saydam), ana yazı #F4E8D0, açıklama #D2B48C,
    ///   seçili/görev #D4A017, uyarı #8B1E2B, harita #1F2A44.
    /// - Şekil: 6 px yuvarlak köşe, 1,5 px altın/bej kenar, çok hafif gölge, köşelerde küçük geometrik süs.
    /// - Yazı: başlık Cinzel, metin Montserrat; ikonlar Lucide ikon fontu (Resources/Fonts).
    /// uGUI için sprite ve yardımcılar, OnGUI (bağlantı menüsü, bölge seçimi, bildirimler) için GUIStyle'lar.
    /// </summary>
    public static partial class UiTheme
    {
        // ------------------------------------------------------------------ Renkler
        public static readonly Color Bg = Hex("2B2B2B");
        public static readonly Color Panel = Hex("39312C", 0.9f);
        public static readonly Color PanelSolid = Hex("39312C");
        public static readonly Color Cream = Hex("F4E8D0");
        public static readonly Color Sub = Hex("D2B48C");
        public static readonly Color Gold = Hex("D4A017");
        public static readonly Color Warn = Hex("8B1E2B");
        public static readonly Color MapBlue = Hex("1F2A44");
        public static readonly Color Border = Hex("D2B48C", 0.75f);
        public static readonly Color Mate = Hex("7CD08A");
        public static readonly Color TeamA = Hex("2F5A8F");      // mavi sancak
        public static readonly Color TeamB = Hex("8B1E2B");      // kırmızı sancak
        public static readonly Color Online = Hex("4CC46A");
        public static readonly Color Ink = Hex("2B2B2B");

        public static Color TeamColor(TeamId t) => t == TeamId.A ? TeamA : TeamB;

        // ------------------------------------------------------------------ İkonlar (Lucide)
        public static class Icon
        {
            public const string Banknote = "\ue056", Cart = "\ue160", Radar = "\ue49c", Shield = "\ue15c",
                HandCoins = "\ue5bd", Mask = "\ue2aa", Bag = "\ue15f", Knife = "\ue2b3";
            public const string Clock = "", Search = "", Package = "", Map = "", MapPin = "",
                Crosshair = "", Target = "", User = "", Users = "", Eye = "",
                Alert = "", Info = "", Check = "", X = "", LogOut = "", Play = "",
                Copy = "", Globe = "", Monitor = "", Settings = "", Swords = "",
                Flag = "", Bell = "", CircleCheck = "", Store = "", Gem = "",
                Refresh = "", Trophy = "", Star = "", Navigation = "", DoorOpen = "",
                Landmark = "", Castle = "", Hourglass = "", DoorClosed = "", BellRing = "",
                Scroll = "", UserRound = "", Compass = "", PackageOpen = "";
        }

        // ------------------------------------------------------------------ Yazı tipleri
        static Font titleFont, titleBoldFont, bodyFont, mediumFont, semiFont, boldFont, iconFont;
        public static Font Title => titleFont ??= Load("Cinzel-SemiBold");
        public static Font TitleBold => titleBoldFont ??= Load("Cinzel-Bold");
        public static Font Body => bodyFont ??= Load("Montserrat-Regular");
        public static Font Medium => mediumFont ??= Load("Montserrat-Medium");
        public static Font Semi => semiFont ??= Load("Montserrat-SemiBold");
        public static Font Bold => boldFont ??= Load("Montserrat-Bold");
        public static Font Icons => iconFont ??= Load("Lucide");

        static Font Load(string name)
        {
            var f = Resources.Load<Font>("Fonts/" + name);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ------------------------------------------------------------------ Dokular / sprite'lar
        public const int Radius = 6;
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        /// <summary>Panel: koyu kahve dolgu + bej kenar.</summary>
        public static Sprite PanelSprite => Rounded("panel", Panel, Border, Radius, 1.5f);
        /// <summary>Altın kenarlı panel (seçili / önemli).</summary>
        public static Sprite PanelGoldSprite => Rounded("panelGold", Panel, Gold, Radius, 2f);
        /// <summary>Uyarı paneli (bordo kenar).</summary>
        public static Sprite PanelWarnSprite => Rounded("panelWarn", Hex("3A2224", 0.92f), Hex("B0283A"), Radius, 2f);
        /// <summary>Tuş kapağı (krem, koyu kenar).</summary>
        public static Sprite KeySprite => Rounded("key", Cream, Hex("8C7356"), 5, 1.5f);
        /// <summary>Düz dolgu (renk Image.color ile verilir).</summary>
        public static Sprite FillSprite => Rounded("fill", Color.white, Color.white, Radius, 0f);
        /// <summary>Gölge (yumuşak koyu dikdörtgen).</summary>
        public static Sprite ShadowSprite => MakeShadow();
        public static Sprite Disc => Circle("disc", 0f);
        public static Sprite Ring => Circle("ring", 0.09f);
        public static Sprite Diamond => DiamondSprite("diamond", false);
        public static Sprite DiamondOutline => DiamondSprite("diamondO", true);

        public static Sprite Rounded(string key, Color fill, Color border, int radius, float borderW)
        {
            if (sprites.TryGetValue(key, out var s) && s != null) return s;
            var tex = RoundedTexture(fill, border, radius, borderW);
            int b = radius + 2;
            s = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sprites[key] = s;
            return s;
        }

        public static Texture2D RoundedTexture(Color fill, Color border, int radius, float borderW)
        {
            int size = radius * 2 + 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - half) - (half - radius), py = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float outside = Mathf.Sqrt(Mathf.Max(px, 0) * Mathf.Max(px, 0) + Mathf.Max(py, 0) * Mathf.Max(py, 0)) + Mathf.Min(Mathf.Max(px, py), 0) - radius;
                    float a = Mathf.Clamp01(0.5f - outside);
                    float bm = borderW > 0 ? Mathf.Clamp01(outside + borderW + 0.5f) : 0f;   // kenar bandı
                    Color c = Color.Lerp(fill, border, bm);
                    c.a = Mathf.Lerp(fill.a, border.a, bm) * a;
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return tex;
        }

        static Sprite Circle(string key, float ring)
        {
            if (sprites.TryGetValue(key, out var s) && s != null) return s;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float a = Mathf.Clamp01(r - d);
                    if (ring > 0) a *= Mathf.Clamp01(d - (r - ring * size) + 0.5f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            s = Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            sprites[key] = s;
            return s;
        }

        static Sprite DiamondSprite(string key, bool outline)
        {
            if (sprites.TryGetValue(key, out var s) && s != null) return s;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Abs(x + 0.5f - r) + Mathf.Abs(y + 0.5f - r);
                    float a = Mathf.Clamp01(r - 1 - d);
                    if (outline) a *= Mathf.Clamp01(d - (r - 9) + 0.5f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            s = Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            sprites[key] = s;
            return s;
        }

        static Sprite MakeShadow()
        {
            if (sprites.TryGetValue("shadow", out var s) && s != null) return s;
            const int size = 48, pad = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(pad - x, x - (size - pad)));
                    float dy = Mathf.Max(0, Mathf.Max(pad - y, y - (size - pad)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / pad;
                    float a = Mathf.Clamp01(1 - d);
                    tex.SetPixel(x, y, new Color(0, 0, 0, a * a * 0.45f));
                }
            tex.Apply();
            s = Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(pad, pad, pad, pad));
            sprites["shadow"] = s;
            return s;
        }

        /// <summary>Resources/UI altındaki görsel (Tools/ui_textures.py); border > 0 ise 9 dilimli.</summary>
        public static Sprite UiSprite(string name, int border = 0)
        {
            string key = "ui:" + name;
            if (sprites.TryGetValue(key, out var s) && s != null) return s;
            var tex = Resources.Load<Texture2D>("UI/" + name);
            if (tex == null) return FillSprite;
            tex.wrapMode = TextureWrapMode.Clamp;
            s = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect,
                              new Vector4(border, border, border, border));
            sprites[key] = s;
            return s;
        }

        // ------------------------------------------------------------------ uGUI yardımcıları

        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(Transform parent, string name, Sprite sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool sliced = false)
        {
            var rt = Rect(parent, name, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sliced) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        /// <summary>Panel: hafif gölge + dolgu/kenar; isteğe bağlı köşe süsleri. İçerik bu panelin altına eklenir.</summary>
        public static RectTransform PanelBox(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
                                             Sprite sprite = null, bool ornaments = false)
        {
            var root = Rect(parent, name, anchor, pivot, pos, size);
            var sh = Image(root, "Golge", ShadowSprite, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -3), size + new Vector2(24, 24), true);
            var bg = Image(root, "Zemin", sprite ?? PanelSprite, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, true);
            Stretch(sh.rectTransform, -12); Stretch(bg.rectTransform, 0);
            sh.rectTransform.anchoredPosition = new Vector2(0, -3);
            if (ornaments) AddOrnaments(root);
            return root;
        }

        public static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>Çok az geometrik süs: sol üst ve sağ alt köşede küçük altın baklava.</summary>
        public static void AddOrnaments(RectTransform panel)
        {
            foreach (var a in new[] { new Vector2(0, 1), new Vector2(1, 0) })
            {
                var d = Image(panel, "Sus", Diamond, Gold, a, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11, 11));
                var o = Image(panel, "SusHalka", DiamondOutline, Gold, a, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(19, 19));
                o.color = new Color(Gold.r, Gold.g, Gold.b, 0.7f);
            }
        }

        public static UnityEngine.UI.Text Label(Transform parent, string name, string text, Font font, int size, Color color,
                                 Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var rt = Rect(parent, name, anchor, pivot, pos, box);
            var t = rt.gameObject.AddComponent<UnityEngine.UI.Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        public static UnityEngine.UI.Text IconLabel(Transform parent, string name, string icon, int size, Color color, Vector2 anchor, Vector2 pos)
            => Label(parent, name, icon, Icons, size, color, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size + 8, size + 8));

        /// <summary>Tuş kapağı ("E"): krem kare, koyu harf.</summary>
        public static RectTransform KeyCap(Transform parent, string key, int size, Vector2 anchor, Vector2 pos)
        {
            var img = Image(parent, "Tus", KeySprite, Color.white, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size), true);
            Label(img.rectTransform, "Harf", key, Bold, Mathf.RoundToInt(size * 0.55f), Ink, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(size, size));
            return img.rectTransform;
        }

        public static UnityEngine.UI.Shadow SoftShadow(Graphic g)
        {
            var s = g.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.6f);
            s.effectDistance = new Vector2(1.2f, -1.6f);
            return s;
        }

        public static Canvas MakeCanvas(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            return c;
        }

        // ------------------------------------------------------------------ OnGUI (IMGUI)
        // Ölçek: 1920x1080 referans; OnGUI başında Begin(), sonunda End() çağrılır.

        public static float GuiScale => Mathf.Max(0.5f, Screen.height / 1080f);
        public static float GuiWidth => Screen.width / GuiScale;
        public static float GuiHeight => Screen.height / GuiScale;
        static Matrix4x4 savedMatrix;

        public static void BeginGui()
        {
            savedMatrix = GUI.matrix;
            float s = GuiScale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        }

        public static void EndGui() => GUI.matrix = savedMatrix;

        static Dictionary<string, GUIStyle> styles;
        static Texture2D texPanel, texPanelGold, texPanelWarn, texBtn, texBtnHover, texBtnActive, texBtnSel, texField, texFieldFocus, texDiamond, texWhite;

        static void EnsureGui()
        {
            if (styles != null && texPanel != null) return;
            styles = new Dictionary<string, GUIStyle>();
            // sade dil: yarı saydam koyu zemin, ince krem/altın çizgi, köşeler hafif yuvarlak (kalın altın çerçeve yok)
            texPanel = RoundedTexture(Hex("120E0B", 0.8f), Hex("F4E8D0", 0.28f), 3, 1f);
            texPanelGold = RoundedTexture(Hex("120E0B", 0.84f), Hex("D6AC54", 0.6f), 3, 1f);
            texPanelWarn = RoundedTexture(Hex("1E0E0C", 0.86f), Hex("E26054", 0.7f), 3, 1f);
            texBtn = RoundedTexture(Hex("F4E8D0", 0.04f), Hex("F4E8D0", 0.4f), 3, 1f);
            texBtnHover = RoundedTexture(Hex("F4E8D0", 0.12f), Hex("D6AC54", 0.9f), 3, 1f);
            texBtnActive = RoundedTexture(Hex("D6AC54", 0.25f), Hex("D6AC54"), 3, 1.2f);
            texBtnSel = RoundedTexture(Hex("D6AC54", 0.2f), Hex("D6AC54"), 3, 1.2f);
            texField = RoundedTexture(Hex("0C0907", 0.6f), Hex("F4E8D0", 0.3f), 3, 1f);
            texFieldFocus = RoundedTexture(Hex("0C0907", 0.6f), Hex("D6AC54", 0.9f), 3, 1f);
            texWhite = Texture2D.whiteTexture;
            texDiamond = DiamondSprite("diamond", false).texture;
        }

        static RectOffset Off(int a) => new RectOffset(a, a, a, a);

        public static GUIStyle Style(string name)
        {
            EnsureGui();
            if (styles.TryGetValue(name, out var st)) return st;
            switch (name)
            {
                case "panel":
                    st = new GUIStyle { border = Off(Radius + 2), padding = Off(18) };
                    st.normal.background = texPanel; break;
                case "panelGold":
                    st = new GUIStyle { border = Off(Radius + 2), padding = Off(18) };
                    st.normal.background = texPanelGold; break;
                case "panelWarn":
                    st = new GUIStyle { border = Off(Radius + 2), padding = Off(14) };
                    st.normal.background = texPanelWarn; break;
                case "title":
                    st = new GUIStyle { font = TitleBold, fontSize = 34, alignment = TextAnchor.MiddleCenter, richText = true };
                    st.normal.textColor = Gold; break;
                case "heading":
                    st = new GUIStyle { font = Title, fontSize = 19, alignment = TextAnchor.MiddleLeft, richText = true };
                    st.normal.textColor = Sub; break;
                case "body":
                    st = new GUIStyle { font = Medium, fontSize = 16, alignment = TextAnchor.MiddleLeft, richText = true, wordWrap = true };
                    st.normal.textColor = Cream; break;
                case "bodyCenter":
                    st = new GUIStyle(Style("body")) { alignment = TextAnchor.MiddleCenter }; break;
                case "sub":
                    st = new GUIStyle { font = Body, fontSize = 14, alignment = TextAnchor.MiddleLeft, richText = true, wordWrap = true };
                    st.normal.textColor = Sub; break;
                case "subCenter":
                    st = new GUIStyle(Style("sub")) { alignment = TextAnchor.MiddleCenter }; break;
                case "icon":
                    st = new GUIStyle { font = Icons, fontSize = 20, alignment = TextAnchor.MiddleCenter };
                    st.normal.textColor = Gold; break;
                case "button":
                    st = new GUIStyle { font = Semi, fontSize = 16, alignment = TextAnchor.MiddleCenter, border = Off(Radius + 2), padding = new RectOffset(14, 14, 8, 8), richText = true };
                    st.normal.background = texBtn; st.normal.textColor = Cream;
                    st.hover.background = texBtnHover; st.hover.textColor = Hex("FFF3D6");
                    st.active.background = texBtnActive; st.active.textColor = Gold;
                    st.focused.background = texBtn; st.focused.textColor = Cream;
                    break;
                case "buttonPrimary":
                    st = new GUIStyle(Style("button"));
                    st.normal.background = texBtnSel; st.normal.textColor = Hex("E8C47A");
                    st.hover.background = RoundedTexture(Hex("D6AC54", 0.35f), Hex("F0D08A"), 3, 1.2f); st.hover.textColor = Hex("FFF3D6");
                    st.active.background = RoundedTexture(Hex("D6AC54", 0.5f), Hex("F0D08A"), 3, 1.4f); st.active.textColor = Hex("FFF3D6");
                    break;
                case "field":
                    st = new GUIStyle { font = Medium, fontSize = 16, alignment = TextAnchor.MiddleLeft, border = Off(6), padding = new RectOffset(10, 10, 6, 6), clipping = TextClipping.Clip };
                    st.normal.background = texField; st.normal.textColor = Cream;
                    st.hover.background = texField; st.hover.textColor = Cream;
                    st.focused.background = texFieldFocus; st.focused.textColor = Cream;
                    st.active.background = texFieldFocus; st.active.textColor = Cream;
                    break;
                case "toggle":
                    st = new GUIStyle(GUI.skin.toggle) { font = Medium, fontSize = 15 };
                    st.normal.textColor = Sub; st.hover.textColor = Cream; st.onNormal.textColor = Cream; st.onHover.textColor = Cream;
                    break;
                default:
                    st = new GUIStyle(); break;
            }
            styles[name] = st;
            return st;
        }

        /// <summary>OnGUI süsü (sade dil): üst kenarın ortasında küçük altın baklava.</summary>
        public static void GuiOrnaments(UnityEngine.Rect r)
        {
            EnsureGui();
            var old = GUI.color;
            GUI.color = Gold;
            GUI.DrawTexture(new UnityEngine.Rect(r.center.x - 5, r.y - 5, 10, 10), texDiamond);
            GUI.color = old;
        }

        static Texture2D sadeTex(string name) => Resources.Load<Texture2D>("UI/Sade/" + name);

        static GUIStyle outlineStyle;

        /// <summary>OnGUI: okunur yazı — etrafında ince koyu hat + aşağı gölge (açık zeminde de seçilir).</summary>
        public static void GuiOutlined(UnityEngine.Rect r, string text, GUIStyle st)
        {
            if (outlineStyle == null) outlineStyle = new GUIStyle();
            outlineStyle.font = st.font; outlineStyle.fontSize = st.fontSize; outlineStyle.alignment = st.alignment;
            outlineStyle.richText = false; outlineStyle.wordWrap = st.wordWrap; outlineStyle.clipping = TextClipping.Overflow;
            string plain = System.Text.RegularExpressions.Regex.Replace(text, "<.*?>", "");
            float o = Mathf.Max(1.5f, st.fontSize * 0.05f);
            outlineStyle.normal.textColor = new Color(0.02f, 0.015f, 0.01f, 0.6f);
            foreach (var d in new[] { new Vector2(-o, 0), new Vector2(o, 0), new Vector2(0, -o), new Vector2(0, o) })
                GUI.Label(new UnityEngine.Rect(r.x + d.x, r.y + d.y, r.width, r.height), plain, outlineStyle);
            outlineStyle.normal.textColor = new Color(0, 0, 0, 0.8f);
            GUI.Label(new UnityEngine.Rect(r.x + o * 0.6f, r.y + o * 1.6f, r.width, r.height), plain, outlineStyle);
            GUI.Label(r, text, st);
        }

        /// <summary>OnGUI: ortadan iki uca sönen ince çizgi + ortada altın baklava (başlık ayracı).</summary>
        public static void GuiDivider(float cx, float y, float halfWidth, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            var line = sadeTex("Cizgi");
            if (line != null) GUI.DrawTexture(new UnityEngine.Rect(cx - halfWidth, y - 2, halfWidth * 2, 4), line);
            GUI.color = Gold;
            var d = sadeTex("Baklava");
            if (d != null) GUI.DrawTexture(new UnityEngine.Rect(cx - 6, y - 6, 12, 12), d);
            GUI.color = old;
        }

        /// <summary>OnGUI: ince çizgi (ayraç).</summary>
        public static void GuiLine(UnityEngine.Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>OnGUI: tuş kapağı.</summary>
        public static void GuiKey(UnityEngine.Rect r, string key)
        {
            EnsureGui();
            // sade dil: tek harfli tuş baklava içinde, uzun tuşlar ince çerçeveli kutuda
            if (!styles.TryGetValue("keycap", out var st))
            {
                st = new GUIStyle { font = Semi, fontSize = Mathf.RoundToInt(r.height * 0.5f), alignment = TextAnchor.MiddleCenter, border = Off(5) };
                st.normal.textColor = Cream;
                styles["keycap"] = st;
            }
            if (key.Length == 1)
            {
                var old = GUI.color;
                float k = r.height * 1.35f;
                var dr = new UnityEngine.Rect(r.center.x - k / 2, r.center.y - k / 2, k, k);
                GUI.color = new Color(0.08f, 0.06f, 0.05f, 0.8f);
                var fill = sadeTex("Baklava"); if (fill != null) GUI.DrawTexture(dr, fill);
                GUI.color = Cream;
                var frame = sadeTex("BaklavaCerceve"); if (frame != null) GUI.DrawTexture(dr, frame);
                GUI.color = old;
                st.normal.background = null;
            }
            else st.normal.background = texBtn;
            GUI.Box(r, key, st);
        }

        public static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            c.a = alpha;
            return c;
        }
    }
}
