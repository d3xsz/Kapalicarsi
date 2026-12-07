using UnityEngine;
using UnityEngine.UI;

namespace GrandBazaar
{
    // Maç içi ekranların tabela tarzı görünümü (menülerle ve dükkân tabelalarıyla aynı dil). Yerleşim ve davranış ana dosyalarda;
    // burada yalnız zeminler, çerçeveler ve başlık yazıları var. Ayar kapalıyken eski sade görünüm aynen kalır (SignSkin).

    public partial class MatchHud
    {
        static readonly Color SignBright = UiTheme.Hex("FFE2A0");
        Image teamPlate, zonePlate, promptPlate;

        void SkinSigns()
        {
            var skin = SignSkin.Of(this);
            Vector2 c = new Vector2(0.5f, 0.5f), top = new Vector2(0.5f, 1f), tl = new Vector2(0f, 1f), right = new Vector2(1f, 0.5f), br = new Vector2(1f, 0f);

            // saat levhası
            Transform clock = timeText.transform.parent;
            skin.PlainOnly(clock, "Golge", "Cizgi", "Centik", "Baklava");
            skin.AddPlate(clock, "Levha_Ceviz", top, top, Vector2.zero, new Vector2(256, 84));
            skin.Style(timeText, UiTheme.TitleBold, 37);
            skin.Place(timeText.rectTransform, new Vector2(0, -8));
            skin.Style(phaseText, UiTheme.Title, 13);
            skin.Place(phaseText.rectTransform, new Vector2(0, -54));

            skin.PlainOnly(zoneLine, "Golge");
            zonePlate = skin.AddPlate(zoneLine, "Levha_Bordo", c, c, Vector2.zero, new Vector2(520, 40));

            // portre madalyonları
            foreach (Slot sl in slots)
            {
                skin.PlainOnly(sl.root, "Golge");
                var m = UiTheme.Image(sl.root, "Madalyon", UiTheme.SignSprite("Madalyon", true), Color.white, c, c, Vector2.zero, new Vector2(76, 76));
                m.transform.SetAsFirstSibling();
                skin.Add(on => m.enabled = on);
            }

            // sol sütun: takım ve görevler
            skin.Add(on => teamShade.enabled = !on);
            teamPlate = skin.AddPlate(teamList, "PanoK_Ceviz", tl, tl, new Vector2(9, -4), new Vector2(255, 50));
            skin.PlainOnly(missionRoot, "Golge", "Golge2");
            skin.AddPlate(missionRoot, "PanoK_Ceviz", tl, tl, new Vector2(9, 14), new Vector2(401, 160));
            skin.Style(missionRoot.Find("Baslik").GetComponent<Text>(), UiTheme.TitleBold, 14, UiTheme.SignGold);
            foreach (MissionRow r in missionRows)
            {
                skin.Style(r.name, UiTheme.TitleBold, 15);
                skin.PlainOnly(r.root, "Zemin", "Cerceve");   // simge çerçevesiz
                SignIcon.Attach(r.icon, 38);
            }
            foreach (RectTransform m in stashMarks)
            {
                skin.PlainOnly(m, "Zemin", "Cerceve");
                SignIcon.Attach(m.Find("Ikon").GetComponent<Text>(), 34);
            }

            // etkileşim
            promptPlate = skin.AddPlate(keyGroup, "Levha_Ceviz", c, c, Vector2.zero, new Vector2(400, 54));

            // sağ alt: silah ve kılık
            skin.PlainOnly(ammoRoot, "Golge");
            skin.AddPlate(ammoRoot, "PanoK_Ceviz", br, br, new Vector2(13, -8), new Vector2(261, 106));
            skin.Style(weaponTitle, UiTheme.TitleBold, 13, UiTheme.SignGold);
            skin.Style(weaponKeyText, UiTheme.Title, 11);
            skin.Style(knifeHint, UiTheme.Title, 14);
            skin.PlainOnly(disguiseRoot, "Golge");
            skin.AddPlate(disguiseRoot, "PanoK_Ceviz", right, right, new Vector2(13, 0), new Vector2(261, 37));
            skin.Style(disguiseText, UiTheme.TitleBold, 13);

            skin.Style(deadTitle, UiTheme.TitleBold, 72);
            skin.Keys(canvas.transform);
            skin.Apply();
        }

        /// <summary>Tabela tarzında bildirim zemini: yazı kadar geniş pano (sade görünümde yok).</summary>
        static void NotePlate(RectTransform rt, Text t1, Text t2, float h, bool bad)
        {
            float w = Mathf.Max(t1.preferredWidth, t2 != null ? t2.preferredWidth : 0f);
            var left = new Vector2(0f, 0.5f);
            SignSkin.Plate(rt, bad ? "PanoK_Bordo" : "PanoK_Ceviz", left, left, new Vector2(-5, 0), new Vector2(Mathf.Min(w, NoteW - 60f) + 81f, h + 10f));
        }
    }

    public partial class EconomyHud
    {
        void SkinSigns()
        {
            var skin = SignSkin.Of(this);
            var right = new Vector2(1f, 0.5f);
            foreach (Line l in new[] { moneyLine, trackerLine, trapLine, vestLine })
            {
                skin.PlainOnly(l.root, "Golge");
                skin.AddPlate(l.root, "PanoK_Ceviz", right, right, new Vector2(13, 0), new Vector2(261, 37));
                if (l == moneyLine) skin.Style(l.text, UiTheme.Semi, 21); else skin.Style(l.text, UiTheme.TitleBold, 12);
                if (l == trackerLine || l == trapLine) { skin.Key(l.root, "Zemin", "Cerceve"); continue; }
                skin.PlainOnly(l.root, "Zemin", "Cerceve");
                SignIcon.Attach(l.icon, 30);
            }

            skin.PlainOnly(prompt, "Golge");
            skin.AddPlate(prompt, "Levha_Ceviz", Mid, Mid, new Vector2(-50, 0), new Vector2(300, 54));
            skin.Place(prompt, new Vector2(50, 190));

            skin.PlainOnly(cartMark.root, "Zemin", "Cerceve");
            SignIcon.Attach(cartMark.icon, 44);
            foreach (Text t in rowIcon) SignIcon.Attach(t, 42);

            // satıcı: pano, sade başlık
            var size = shop.sizeDelta;
            skin.PlainOnly(shop, "Golge", "Golge2", "GolgeYan");
            var title = shop.Find("Baslik").GetComponent<Text>();
            skin.AddPlate(shop, "Pano_Ceviz", Mid, Mid, new Vector2(0, -2), new Vector2(size.x + 84, size.y + 64));
            skin.Style(title, UiTheme.TitleBold, 26, UiTheme.SignGold);
            skin.Add(on => title.text = on ? "KÖŞE SATICISI" : Spaced("KÖŞE SATICISI"));
            for (int i = 0; i < GadgetCount; i++)
            {
                Text t = rowName[i];
                string name = t.text;
                skin.Style(t, UiTheme.TitleBold, 18);
                skin.Add(on => t.text = SignSkin.Upper(name));
            }

            skin.PlainOnly(revealRoot, "Golge");
            skin.AddPlate(revealRoot, "Levha_Bordo", Mid, Mid, Vector2.zero, new Vector2(440, 42));
            skin.Style(revealText, UiTheme.TitleBold, 18, UiTheme.Hex("FFE2A0"));
            skin.Keys(canvas.transform);
            skin.Apply();
        }
    }

    public partial class Scoreboard
    {
        Image board;

        void SkinSigns()
        {
            var skin = SignSkin.Of(this);
            var c = new Vector2(0.5f, 0.5f);
            skin.Add(on => shade.enabled = !on);
            var title = panel.Find("Baslik").GetComponent<Text>();
            board = skin.AddPlate(panel, "Pano_Ceviz", c, c, Vector2.zero, new Vector2(PanelW + 100, 800));
            skin.Style(title, UiTheme.TitleBold, 27, UiTheme.SignGold);
            skin.Place(title.rectTransform, new Vector2(0, -4));
            skin.Add(on => title.text = on ? "PUAN TABLOSU" : Spaced("PUAN TABLOSU"));
            foreach (TeamBlock b in blocks) skin.Style(b.name, UiTheme.TitleBold, 23);
            skin.Apply();
        }

        void FitBoard(float total) => SignSkin.Fit(board, "Pano_Ceviz", new Vector2(0, 12), new Vector2(PanelW + 100, total + 60));
    }

    public partial class MatchFeedback
    {
        Image bannerPlate;

        void SkinSigns()
        {
            var skin = SignSkin.Of(this);
            var mid = new Vector2(0.5f, 0.5f);

            // anons: sade pano
            skin.PlainOnly(banner, "Golge", "Cizgi", "Baklava");
            bannerPlate = skin.AddPlate(banner, "Pano_Bordo", mid, mid, Vector2.zero, new Vector2(800, 108));
            skin.Style(bannerTitle, UiTheme.TitleBold, 29);
            skin.Place(bannerTitle.rectTransform, new Vector2(0, 14), new Vector2(690, 40));
            skin.Style(bannerSub, UiTheme.Semi, 18);
            skin.Place(bannerSub.rectTransform, new Vector2(0, -21), new Vector2(690, 26));
            foreach (var (t, max) in new[] { (bannerTitle, 29), (bannerSub, 18) })   // uzun anons tabelaya sığsın
                skin.Add(on =>
                {
                    t.resizeTextForBestFit = on;
                    t.resizeTextMinSize = 11; t.resizeTextMaxSize = max;
                    t.horizontalOverflow = on ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
                    t.verticalOverflow = on ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
                });

            skin.PlainOnly(beggarPrompt, "Golge");
            skin.AddPlate(beggarPrompt, "Levha_Ceviz", mid, mid, new Vector2(-15, 0), new Vector2(350, 54));

            skin.PlainOnly(dialog, "Golge", "Serit", "SeritAlt", "Baklava");
            skin.AddPlate(dialog, "Pano_Ceviz", mid, mid, new Vector2(0, -4), new Vector2(1140, 146));
            skin.Style(dialogName, UiTheme.TitleBold, 17, UiTheme.SignGold);
            skin.Keys(canvas.transform);
            skin.Apply();
        }
    }

    public partial class MapUI
    {
        void SkinMini(View view)
        {
            var skin = SignSkin.Of(this);
            var c = new Vector2(0.5f, 0.5f);
            skin.PlainOnly(view.root, "Golge", "Halka");
            var ring = UiTheme.Image(view.root, "HaritaHalka", UiTheme.SignSprite("HaritaHalka", true), Color.white, c, c, Vector2.zero, new Vector2(270, 270));
            ring.transform.SetSiblingIndex(view.root.Find("Halka").GetSiblingIndex() + 1);
            skin.Add(on => ring.enabled = on);
            skin.Key(view.root, "KuzeyZemin", "KuzeyCerceve", 1f);
            foreach (string n in new[] { "KuzeyZemin", "Kuzey" })
            {
                var rt = (RectTransform)view.root.Find(n);
                skin.Place(rt, rt.anchoredPosition + new Vector2(0, 6.5f), n == "Kuzey" ? rt.sizeDelta : new Vector2(26, 26));
            }
        }

        void SkinLegend(View view, float width)
        {
            var bottom = new Vector2(0.5f, 0f);
            SignSkin.Of(this).AddPlate(view.legend, "PanoK_Ceviz", bottom, new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(width + 40, 72));
        }

        void SkinHide()
        {
            var skin = SignSkin.Of(this);
            var left = new Vector2(0f, 0.5f);
            var c = new Vector2(0.5f, 0.5f);
            var title = hidePanel.Find("Baslik").GetComponent<Text>();
            skin.AddPlate(hidePanel, "Pano_Ceviz", left, c, new Vector2(232, 62), new Vector2(548, 656));
            skin.Style(title, UiTheme.TitleBold, 42, UiTheme.SignGold);
            skin.Style(hideTime, UiTheme.TitleBold, 60);
            skin.PlainOnly(tip, "Golge");
            skin.AddPlate(tip, "Levha_Ceviz", c, c, Vector2.zero, new Vector2(350, 40));
        }
    }
}
