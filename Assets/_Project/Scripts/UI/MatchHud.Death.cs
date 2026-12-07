using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace GrandBazaar
{
    /// <summary>
    /// MatchHud ekleri: ölüm ekranı (sadece ölen oyuncu). Vurulunca renkler solar, kenarlar kararır, sesler boğulur, kalp atışı
    /// yavaşlar; beden yere çarpınca "ÖLDÜN" ve seni kimin öldürdüğü çıkar. Doğmadan hemen önce ekran kararır, yeni yerde açılır.
    /// Kamera: ThirdPersonCamera, beden: DeathBody.
    /// </summary>
    public partial class MatchHud
    {
        const float BlackoutTime = 0.5f, WakeTime = 1.1f;
        static readonly float[] heartbeats = { 0.95f, 1.85f, 2.95f, 4.2f };   // gittikçe seyrekleşir

        RectTransform deadPanel, deadBar;
        CanvasGroup deadFade;
        Text deadTitle, deadBy, deadCount;
        Image blackout;
        Volume deathVolume;
        VolumeProfile deathProfile;
        AudioLowPassFilter muffle;
        PlayerIdentity deathOwner;
        bool wasDead;
        float diedAt, wokeAt = -10f;
        int beats;

        void BuildDeath()
        {
            var c = new Vector2(0.5f, 0.5f);
            blackout = Img(canvas.transform, "Kararma", null, new Color(0.01f, 0.008f, 0.006f, 0f), c, c, Vector2.zero, new Vector2(6000, 4000));
            blackout.raycastTarget = false;
            blackout.enabled = false;

            deadPanel = UiTheme.Rect(canvas.transform, "Olum", c, c, new Vector2(0, 215), new Vector2(900, 220));
            deadFade = deadPanel.gameObject.AddComponent<CanvasGroup>();
            deadFade.blocksRaycasts = false;
            Img(deadPanel, "Golge", "Golge", new Color(1, 1, 1, 0.9f), c, c, new Vector2(0, 0), new Vector2(980, 300));
            deadTitle = Txt(deadPanel, "Baslik", Spaced("ÖLDÜN"), UiTheme.Bold, 68, Red, c, c, new Vector2(0, 48), new Vector2(880, 90), TextAnchor.MiddleCenter);
            deadBar = Shadowed(Img(deadPanel, "Cizgi", "Cizgi", new Color(Cream.r, Cream.g, Cream.b, 0.85f), c, c, new Vector2(0, -8), new Vector2(460, 3))).rectTransform;
            Img(deadPanel, "Baklava", "Baklava", Red, c, c, new Vector2(0, -8), new Vector2(13, 13));
            deadBy = Txt(deadPanel, "Kim", "", UiTheme.Medium, 22, Cream, c, c, new Vector2(0, -38), new Vector2(880, 32), TextAnchor.MiddleCenter);
            deadCount = Txt(deadPanel, "Sayac", "", UiTheme.Semi, 15, new Color(Cream.r, Cream.g, Cream.b, 0.75f), c, c, new Vector2(0, -70), new Vector2(880, 24), TextAnchor.MiddleCenter);
            deadPanel.gameObject.SetActive(false);
        }

        void EnsureDeathEffects()
        {
            if (deathVolume == null)
            {
                deathProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                var ca = deathProfile.Add<ColorAdjustments>();
                ca.saturation.Override(-85f); ca.contrast.Override(10f); ca.postExposure.Override(1.35f);   // normalde 0,55: renk gidince karanlık kalmasın
                ca.colorFilter.Override(new Color(1f, 0.93f, 0.9f));
                var vig = deathProfile.Add<Vignette>();
                vig.intensity.Override(0.44f); vig.smoothness.Override(0.5f); vig.color.Override(new Color(0.06f, 0f, 0f));
                var go = new GameObject("OlumGoruntusu");
                go.transform.SetParent(transform, false);
                deathVolume = go.AddComponent<Volume>();
                deathVolume.isGlobal = true;
                deathVolume.priority = 50f;
                deathVolume.weight = 0f;
                deathVolume.sharedProfile = deathProfile;
            }
            if (muffle == null)
            {
                var ear = FindAnyObjectByType<AudioListener>();
                if (ear != null && !ear.TryGetComponent(out muffle)) muffle = ear.gameObject.AddComponent<AudioLowPassFilter>();
            }
        }

        void UpdateDeath(PlayerIdentity me)
        {
            bool dead = me != null && me.IsDead;
            if (me != deathOwner) { deathOwner = me; wasDead = false; wokeAt = -10f; }
            if (dead && !wasDead)
            {
                diedAt = Time.time;
                beats = 0;
                EnsureDeathEffects();
                Sfx.Play2D(Sfx.OlumDarbe, 0.85f);
            }
            if (!dead && wasDead) wokeAt = Time.time;
            wasDead = dead;

            float t = Time.time - diedAt, wake = Mathf.Clamp01((Time.time - wokeAt) / WakeTime);
            float drained = dead ? Mathf.Clamp01(t / 0.45f) : 1f - Mathf.SmoothStep(0f, 1f, wake);
            if (deathVolume != null)
            {
                deathVolume.weight = drained;
                deathVolume.enabled = drained > 0f;
            }
            if (muffle != null)
            {
                muffle.enabled = drained > 0f;
                muffle.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(20000f), Mathf.Log(620f), drained));
            }

            float left = dead ? me.RespawnSecondsLeft : 0f;
            float black = dead ? 1f - Mathf.Clamp01((left - 0.08f) / BlackoutTime) : 1f - Mathf.SmoothStep(0f, 1f, wake * 1.3f);
            blackout.enabled = black > 0.001f;
            blackout.color = new Color(0.01f, 0.008f, 0.006f, black);

            if (deadPanel.gameObject.activeSelf != dead) deadPanel.gameObject.SetActive(dead);
            if (!dead) return;

            float show = Mathf.Clamp01((t - DeathBody.ImpactTime) / 0.3f);   // beden yere çarpınca
            deadFade.alpha = show * (1f - black);
            deadTitle.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, 1f - (1f - show) * (1f - show));
            deadBy.text = me.DeathText;
            deadCount.text = Spaced($"{Mathf.CeilToInt(left)} SN SONRA YENİDEN DOĞACAKSIN");
            deadBar.sizeDelta = new Vector2(460f * Mathf.Clamp01(left / PlayerIdentity.RespawnDelay), 3f);
            if (beats < heartbeats.Length && t >= heartbeats[beats])
            {
                Sfx.Play2D(Sfx.Kalp, Mathf.Lerp(0.9f, 0.45f, beats / (heartbeats.Length - 1f)));
                beats++;
            }
        }

        void ClearDeath()
        {
            if (muffle != null) muffle.enabled = false;
            if (deathProfile != null) Destroy(deathProfile);
        }
    }
}
