using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Oyuncu ayarları (PlayerPrefs'te saklanır): ses seviyeleri, fare hassasiyeti, görüntü.
    /// Ana menüde ve oyun içinde Esc menüsünde (NetSession) değiştirilir.
    /// </summary>
    public static class GameSettings
    {
        public static float Master { get; private set; } = 0.9f;
        public static float Music { get; private set; } = 0.7f;
        public static float Effects { get; private set; } = 1f;
        /// <summary>Kalabalık uğultusu da ses efektlerinde (ayrı ayar yok).</summary>
        public static float Ambience => Effects;
        public static float MouseSensitivity { get; private set; } = 1f;
        public static bool Fullscreen { get; private set; } = true;
        public static bool VSync { get; private set; } = true;
        public static int Quality { get; private set; } = -1;
        /// <summary>Menü düğmeleri dükkân tabelası gibi (kapalı: eski sade yazılar).</summary>
        public static bool SignButtons { get; private set; } = true;

        static bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { loaded = false; Load(); Apply(); }

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            Master = PlayerPrefs.GetFloat("ayar_ana", 0.9f);
            Music = PlayerPrefs.GetFloat("ayar_muzik", 0.7f);
            Effects = PlayerPrefs.GetFloat("ayar_efekt", 1f);
            MouseSensitivity = PlayerPrefs.GetFloat("ayar_fare", 1f);
            // varsayılan tam ekran (eski anahtar pencereli kalmış olabilir: yeni anahtar)
            Fullscreen = PlayerPrefs.GetInt("ayar_tamekran2", 1) == 1;
            VSync = PlayerPrefs.GetInt("ayar_vsync", 1) == 1;
            Quality = PlayerPrefs.GetInt("ayar_kalite", QualitySettings.GetQualityLevel());
            SignButtons = PlayerPrefs.GetInt("ayar_tabela", 1) == 1;
        }

        public static void Set(float master, float music, float effects, float mouse)
        {
            Master = Mathf.Clamp01(master); Music = Mathf.Clamp01(music); Effects = Mathf.Clamp01(effects);
            MouseSensitivity = Mathf.Clamp(mouse, 0.2f, 3f);
            Apply();
        }

        public static void SetDisplay(bool fullscreen, bool vsync, int quality)
        {
            Fullscreen = fullscreen; VSync = vsync;
            Quality = Mathf.Clamp(quality, 0, QualitySettings.names.Length - 1);
            Apply();
        }

        public static void SetSignButtons(bool on) => SignButtons = on;

        public static void ResetDefaults()
        {
            Set(0.9f, 0.7f, 1f, 1f);
            SetDisplay(true, true, QualitySettings.names.Length - 1);
            Save();
        }

        public static void Apply()
        {
            AudioListener.volume = Master;
            if (Application.isPlaying && !Application.isEditor)
            {
                var mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                if (Screen.fullScreenMode != mode)
                {
                    if (Fullscreen) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, mode);
                    else Screen.fullScreenMode = mode;
                }
            }
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            if (Quality >= 0 && Quality < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != Quality)
                QualitySettings.SetQualityLevel(Quality, true);
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("ayar_ana", Master);
            PlayerPrefs.SetFloat("ayar_muzik", Music);
            PlayerPrefs.SetFloat("ayar_efekt", Effects);
            PlayerPrefs.SetFloat("ayar_fare", MouseSensitivity);
            PlayerPrefs.SetInt("ayar_tamekran2", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt("ayar_vsync", VSync ? 1 : 0);
            PlayerPrefs.SetInt("ayar_kalite", Quality);
            PlayerPrefs.SetInt("ayar_tabela", SignButtons ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
