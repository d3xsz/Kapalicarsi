using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>
    /// İkon yazısının (Lucide) yerine oyunun kendi renkli simgesini gösterir (Tools/ui_simge.py -> Resources/UI/Tabela/Simge_*).
    /// Ekran kodu eskisi gibi yazıyı ve rengini değiştirir; simge onu izler. Sade görünümde ya da karşılığı yoksa yazı görünür.
    /// </summary>
    public class SignIcon : MonoBehaviour
    {
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { UiTheme.Icon.Banknote, "Para" }, { UiTheme.Icon.Cart, "Araba" }, { UiTheme.Icon.Radar, "Verici" }, { UiTheme.Icon.Shield, "Yelek" },
            { UiTheme.Icon.Mask, "Kilik" }, { UiTheme.Icon.Crosshair, "Mermi" }, { UiTheme.Icon.Bag, "Tuzak" }, { UiTheme.Icon.Knife, "Bicak" },
            { UiTheme.Icon.Swords, "Intikam" }, { UiTheme.Icon.Compass, "Pusula" }, { UiTheme.Icon.Target, "Hedef" }, { UiTheme.Icon.HandCoins, "Satici" },
            { UiTheme.Icon.Store, "Satici" }, { UiTheme.Icon.Alert, "Uyari" }, { UiTheme.Icon.Gem, "Kese" }, { UiTheme.Icon.BellRing, "Zil" },
            { UiTheme.Icon.Scroll, "Ferman" }, { UiTheme.Icon.Check, "Tamam" },
        };

        Text label;
        Image image;
        string shown;
        bool has;

        /// <summary>size: simgenin kenarı (arayüz birimi).</summary>
        public static void Attach(Text label, float size)
        {
            var s = label.gameObject.AddComponent<SignIcon>();
            s.label = label;
            var c = new Vector2(0.5f, 0.5f);
            s.image = UiTheme.Image(label.transform, "Simge", null, Color.white, c, c, Vector2.zero, new Vector2(size, size));
            s.image.raycastTarget = false;
            s.Sync();
        }

        void LateUpdate() => Sync();

        void Sync()
        {
            if (label == null) return;
            if (shown != label.text)
            {
                shown = label.text;
                has = Names.TryGetValue(shown ?? "", out string n);
                if (has) image.sprite = UiTheme.SignSprite("Simge_" + n, true);
            }
            bool on = has && SignSkin.On;
            if (image.enabled != (on && label.enabled)) image.enabled = on && label.enabled;
            label.canvasRenderer.SetAlpha(on ? 0f : 1f);
            if (!on) return;
            Color c = label.color;
            bool alarm = shown == UiTheme.Icon.Cart && c.r > c.g * 1.8f;   // araba durdu: kızarır
            image.color = alarm ? new Color(1f, 0.5f, 0.45f, c.a) : new Color(1f, 1f, 1f, c.a);
        }
    }
}
