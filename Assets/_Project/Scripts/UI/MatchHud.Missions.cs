using UnityEngine;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>MatchHud ekleri: solda, takım listesinin altında oyuncunun iki görevi; sağ altta tabanca / bıçak göstergesi.</summary>
    public partial class MatchHud
    {
        const float MissionRowH = 54f;

        class MissionRow
        {
            public RectTransform root;
            public Image frame;
            public Text icon, name, info;
            public MissionId shown;
            public int progress;
            public bool done;
            public float changedAt = -10f;
        }

        RectTransform missionRoot;
        readonly MissionRow[] missionRows = new MissionRow[GameManager.MissionSlots];
        PlayerIdentity missionOwner;

        Text weaponTitle, weaponKeyText, knifeHint;

        static string MissionIcon(MissionId id)
        {
            switch (id)
            {
                case MissionId.Revenge: return UiTheme.Icon.Swords;
                case MissionId.Cart: return UiTheme.Icon.Cart;
                case MissionId.Explorer: return UiTheme.Icon.Compass;
                case MissionId.Streak: return UiTheme.Icon.Target;
                case MissionId.Knife: return UiTheme.Icon.Knife;
                default: return "";
            }
        }

        void BuildMissions()
        {
            var tl = new Vector2(0f, 1f);
            var left = new Vector2(0f, 0.5f);
            var c = new Vector2(0.5f, 0.5f);
            missionRoot = UiTheme.Rect(canvas.transform, "Gorevler", tl, tl, new Vector2(0, -170), new Vector2(400, 30 + MissionRowH * missionRows.Length));
            Img(missionRoot, "Golge", "Serit", new Color(1, 1, 1, 0.85f), tl, tl, new Vector2(0, 12), new Vector2(400, 48 + MissionRowH * missionRows.Length));
            Img(missionRoot, "Golge2", "Serit", new Color(1, 1, 1, 0.7f), tl, tl, new Vector2(0, 12), new Vector2(400, 48 + MissionRowH * missionRows.Length));
            Txt(missionRoot, "Baslik", Spaced("GÖREVLER"), UiTheme.Semi, 12, Gold, tl, tl, new Vector2(26, 0), new Vector2(240, 18), TextAnchor.MiddleLeft);
            for (int i = 0; i < missionRows.Length; i++)
            {
                var r = missionRows[i] = new MissionRow();
                r.root = UiTheme.Rect(missionRoot, "Gorev", tl, new Vector2(0f, 0.5f), new Vector2(0, -26 - MissionRowH * (i + 0.5f)), new Vector2(400, MissionRowH));
                Img(r.root, "Zemin", "Baklava", new Color(0.08f, 0.06f, 0.05f, 0.75f), left, c, new Vector2(42, 0), new Vector2(36, 36));
                r.frame = Shadowed(Img(r.root, "Cerceve", "BaklavaCerceve", Gold, left, c, new Vector2(42, 0), new Vector2(36, 36)));
                r.icon = Txt(r.root, "Ikon", "", UiTheme.Icons, 15, Cream, left, c, new Vector2(42, 0), new Vector2(26, 26), TextAnchor.MiddleCenter);
                r.name = Txt(r.root, "Ad", "", UiTheme.Semi, 17, Cream, left, left, new Vector2(70, 10), new Vector2(320, 24), TextAnchor.MiddleLeft);
                r.info = Txt(r.root, "Aciklama", "", UiTheme.Medium, 14, new Color(Cream.r, Cream.g, Cream.b, 0.82f), left, left, new Vector2(70, -11), new Vector2(330, 20), TextAnchor.MiddleLeft);
                r.root.gameObject.SetActive(false);
            }
        }

        void UpdateMissions(PlayerIdentity me, int teamRows)
        {
            missionRoot.anchoredPosition = new Vector2(0, -22f - 12f - teamRows * RowStep - 34f);
            bool fresh = me != missionOwner;   // ilk gösterim: ses ve bildirim yok
            missionOwner = me;
            MissionState s = me != null ? me.Missions : default;
            bool any = false;
            for (int i = 0; i < missionRows.Length; i++)
            {
                MissionRow r = missionRows[i];
                MissionId id = s.Id(i);
                any |= id != MissionId.None;
                if (r.shown != id || r.progress != s.Progress(i) || r.done != s.Done(i))
                {
                    if (s.Done(i) && !r.done && !fresh)
                    {
                        Reward($"Görev tamam: {GameManager.MissionName(id)}", $"Takımına +{GameManager.MissionPoints(id)} puan");
                        Sfx.Play2D(Sfx.EsyaBulundu, 0.8f);
                    }
                    r.shown = id; r.progress = s.Progress(i); r.done = s.Done(i);
                    r.changedAt = Time.time;
                }
                string info = GameManager.MissionInfo(id);
                if (id == MissionId.Revenge && s.killer != 0)
                    foreach (PlayerIdentity p in PlayerIdentity.All)
                        if (p != null && p.IsSpawned && p.NetworkObjectId == s.killer) info = $"Seni öldüreni öldür: {p.DisplayName}";
                if (GameManager.MissionGoal(id) > 1 && !r.done) info += $"  ·  {r.progress}/{GameManager.MissionGoal(id)}";
                SetMission(r, id, info, r.done, Mathf.Clamp01(1f - (Time.time - r.changedAt) / 0.8f));
            }
            if (missionRoot.gameObject.activeSelf != any) missionRoot.gameObject.SetActive(any);
        }

        /// <summary>pulse 1 → 0: yeni gelen ya da ilerleyen görev kısa süre altın parlar.</summary>
        static void SetMission(MissionRow r, MissionId id, string info, bool done, float pulse)
        {
            bool on = id != MissionId.None;
            if (r.root.gameObject.activeSelf != on) r.root.gameObject.SetActive(on);
            if (!on) return;
            r.icon.text = done ? UiTheme.Icon.Check : MissionIcon(id);
            r.icon.color = done || SignSkin.On ? Gold : Color.Lerp(Cream, Gold, pulse);
            r.name.text = $"{SignSkin.Upper(GameManager.MissionName(id))}  <color=#{Hex(Gold)}>+{GameManager.MissionPoints(id)}</color>";
            r.name.color = done ? Gold : Color.Lerp(Cream, Gold, pulse);
            r.info.text = done ? "Tamamlandı" : info;
            r.frame.rectTransform.localScale = Vector3.one * (1f + 0.35f * pulse);
        }

        // ------------------------------------------------------------------ Tabanca / bıçak

        void BuildWeapon(Text title)
        {
            weaponTitle = title;
            var br = new Vector2(1f, 0f);
            var c = new Vector2(0.5f, 0.5f);
            // sol uçta F tuşu ve geçilecek silah
            Img(ammoRoot, "TusZemin", "Baklava", new Color(0.08f, 0.06f, 0.05f, 0.75f), br, c, new Vector2(-212, 75), new Vector2(26, 26));
            Shadowed(Img(ammoRoot, "TusCerceve", "BaklavaCerceve", Gold, br, c, new Vector2(-212, 75), new Vector2(26, 26)));
            Txt(ammoRoot, "Tus", "F", UiTheme.Semi, 12, Cream, br, c, new Vector2(-212, 76), new Vector2(20, 20), TextAnchor.MiddleCenter);
            weaponKeyText = Txt(ammoRoot, "Gecis", "", UiTheme.Semi, 11, new Color(Cream.r, Cream.g, Cream.b, 0.8f), br, new Vector2(0f, 0.5f), new Vector2(-194, 74), new Vector2(100, 18), TextAnchor.MiddleLeft);
            knifeHint = Txt(ammoRoot, "BicakIpucu", Spaced("SOL TIK  SAPLA"), UiTheme.Semi, 14, Cream, br, new Vector2(1f, 0.5f), new Vector2(-4, 30), new Vector2(260, 30), TextAnchor.MiddleRight);
            SetWeapon(false);
        }

        void SetWeapon(bool knife)
        {
            weaponTitle.text = Spaced(knife ? "BIÇAK" : "TABANCA");
            weaponKeyText.text = Spaced(knife ? "BIRAK" : "BIÇAK");
            knifeHint.enabled = knife;
            ammoText.enabled = !knife;
            foreach (var p in pips) p.enabled = !knife;
        }
    }
}
