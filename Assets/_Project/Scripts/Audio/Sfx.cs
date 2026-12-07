using System.Collections.Generic;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Oyun sesleri. Gerçek ses dosyası yoksa kodla üretilen geçici sesler çalınır.
    /// Gerçek kayıt eklemek için: Assets/_Project/Resources/Ses/&lt;ad&gt;.wav (ya da .ogg/.mp3), ad aşağıdaki sabitlerden biri.
    /// Örn. sesli anons: Resources/Ses/Anons_Ic_Uyari, Anons_Ic_Kapandi, Anons_Orta_Uyari ... (yoksa gong çalar).
    /// </summary>
    public static class Sfx
    {
        public const string Silah = "Silah", Gong = "Gong", Isabet = "Isabet", Vurus = "Vurus", Toplama = "Toplama",
                            EsyaBulundu = "EsyaBulundu", KotuHaber = "KotuHaber", Ipucu = "Ipucu", BosTetik = "BosTetik",
                            OlumDarbe = "OlumDarbe", Kalp = "Kalp", Dusme = "Dusme";

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static AudioSource ui;
        const int Rate = 44100;

        /// <summary>Kayıtlı (Resources/Ses) ya da üretilmiş ses.</summary>
        public static AudioClip Get(string name)
        {
            // birden fazla kayıt (ör. Silah_1..4): her çalışta rastgele biri
            var v = Variants(name);
            if (v.Length > 0) return v[Random.Range(0, v.Length)];
            if (clips.TryGetValue(name, out var c) && c != null) return c;
            c = Resources.Load<AudioClip>("Ses/" + name);
            if (c == null) c = Make(name);
            clips[name] = c;
            return c;
        }

        static readonly Dictionary<string, AudioClip[]> variants = new Dictionary<string, AudioClip[]>();

        // domain reload kapalıyken editörde önbellek Play'ler arasında kalıyordu (silinen kayıtlar): her açılışta sıfırla
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCaches()
        {
            clips.Clear();
            variants.Clear();
        }

        /// <summary>Resources/Ses altında adı öneklenen tüm kayıtlar (ör. "Adim" -> Adim_01..05). Yoksa boş dizi.</summary>
        public static AudioClip[] Variants(string prefix)
        {
            if (variants.TryGetValue(prefix, out var v)) return v;
            var list = new List<AudioClip>();
            foreach (var c in Resources.LoadAll<AudioClip>("Ses"))
                if (c != null && c.name.StartsWith(prefix + "_")) list.Add(c);
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            v = list.ToArray();
            variants[prefix] = v;
            return v;
        }

        /// <summary>Öneklenen kayıtlardan rastgele biri (yoksa null).</summary>
        public static AudioClip RandomVariant(string prefix)
        {
            var v = Variants(prefix);
            return v.Length == 0 ? null : v[Random.Range(0, v.Length)];
        }

        /// <summary>Kayıtlı ses dosyası varsa onu döndürür (üretilmiş yedek yok).</summary>
        public static AudioClip Recorded(string name) => Resources.Load<AudioClip>("Ses/" + name);

        /// <summary>Ekran sesi (2B): arayüz, anons.</summary>
        public static void Play2D(string name, float volume = 1f, float pitch = 1f) => Play2D(Get(name), volume, pitch);

        public static void Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            if (ui == null)
            {
                var go = new GameObject("ArayuzSesi");
                Object.DontDestroyOnLoad(go);
                ui = go.AddComponent<AudioSource>();
                ui.playOnAwake = false;
                ui.spatialBlend = 0f;
                ui.bypassListenerEffects = true;   // ölünce dünya boğuklaşır, ekran sesleri boğulmaz
            }
            ui.pitch = pitch;
            ui.PlayOneShot(clip, volume * GameSettings.Effects);
        }

        /// <summary>Dünyada konumlu ses (3B).</summary>
        public static void Play3D(string name, Vector3 position, float volume = 1f, float maxDistance = 45f, float pitch = 1f)
        {
            var clip = Get(name);
            if (clip == null) return;
            var go = new GameObject("Ses_" + name);
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume * GameSettings.Effects;
            src.pitch = pitch;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 3f;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }

        // ------------------------------------------------------------------ Üretilen sesler

        static AudioClip Make(string name)
        {
            switch (name)
            {
                case Silah: return Gunshot();
                case Gong: return Bells(new[] { 659.25f, 523.25f, 392f }, 0.42f, 2.2f);   // havaalanı anonsu gibi üç ton
                case Isabet: return Tone(1650f, 0.09f, 0.6f, 2400f);
                case Vurus: return Bells(new[] { 880f, 1318.5f }, 0.11f, 0.7f);           // doğru vuruş: yükselen iki ton
                case Toplama: return Sweep(520f, 1180f, 0.16f);
                case EsyaBulundu: return Bells(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.12f, 1.3f);
                case KotuHaber: return Bells(new[] { 392f, 311.13f }, 0.22f, 1.2f);
                case Ipucu: return Bells(new[] { 587.33f, 880f }, 0.16f, 1.0f);
                case BosTetik: return Tone(2600f, 0.03f, 0.35f, 0f);
                case OlumDarbe: return DeathHit();
                case Kalp: return Thumps(new[] { 0f, 0.2f }, 58f, 0.85f, 0.55f, 0f);
                case Dusme: return Thumps(new[] { 0f, 0.11f }, 74f, 0.8f, 0.45f, 0.5f);
                default: return null;
            }
        }

        /// <summary>Boğuk vuruşlar (kalp atışı, bedenin yere düşmesi): alçalan sinüs, isteğe bağlı kısa kuru gürültü.</summary>
        static AudioClip Thumps(float[] at, float freq, float first, float next, float dry)
        {
            int n = (int)(Rate * (at[at.Length - 1] + 0.35f));
            var d = new float[n];
            var rng = new System.Random(3);
            for (int k = 0; k < at.Length; k++)
            {
                float ph = 0f, lp = 0f, amp = k == 0 ? first : next;
                for (int i = (int)(Rate * at[k]); i < n; i++)
                {
                    float t = i / (float)Rate - at[k];
                    ph += 2f * Mathf.PI * freq * (0.65f + 0.7f * Mathf.Exp(-t * 30f)) / Rate;
                    lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.1f;
                    float env = Mathf.Min(1f, t / 0.008f) * Mathf.Exp(-t * 17f);
                    d[i] += (Mathf.Sin(ph) + lp * dry * 4f * Mathf.Exp(-t * 25f)) * env * amp;
                }
            }
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(d[i], -1f, 1f);
            return Clip("Vurus", d);
        }

        /// <summary>Ölüm anı: ağır, alçalan darbe ve sönen hafif kulak çınlaması.</summary>
        static AudioClip DeathHit()
        {
            int n = (int)(Rate * 2.6f);
            var d = new float[n];
            var rng = new System.Random(11);
            float ph = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                ph += 2f * Mathf.PI * (34f + 62f * Mathf.Exp(-t * 7f)) / Rate;
                lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.06f;
                float boom = (Mathf.Sin(ph) + lp * 3f * Mathf.Exp(-t * 9f)) * Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 3.4f) * 0.85f;
                float ring = Mathf.Sin(2f * Mathf.PI * 2960f * t) * Mathf.Clamp01(t / 0.12f) * Mathf.Exp(-t * 2.2f) * 0.035f;
                d[i] = Mathf.Clamp(boom + ring, -1f, 1f) * Mathf.Clamp01((2.6f - t) / 0.2f);
            }
            return Clip(OlumDarbe, d);
        }

        static AudioClip Clip(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        /// <summary>Revolver: kuru çatlama (gürültü) + alçak gövde (sinüs), hızlı sönüm, kapalı çarşıda kısa yankı.</summary>
        static AudioClip Gunshot()
        {
            int n = (int)(Rate * 0.9f);
            var d = new float[n];
            var rng = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                lp += (noise - lp) * Mathf.Lerp(0.9f, 0.12f, Mathf.Clamp01(t / 0.08f));   // başta parlak, sonra boğuk
                float crack = lp * Mathf.Exp(-t * 38f);
                float body = Mathf.Sin(2 * Mathf.PI * (95f - 40f * t) * t) * Mathf.Exp(-t * 14f) * 0.9f;
                float tail = lp * Mathf.Exp(-t * 5.5f) * 0.22f;   // tonozda yankı
                d[i] = Mathf.Clamp((crack * 1.2f + body + tail) * 0.75f, -1f, 1f);
            }
            // basit yankı: 70 ms ve 140 ms gecikme
            for (int i = n - 1; i >= 0; i--)
            {
                int a = i - (int)(Rate * 0.07f), b = i - (int)(Rate * 0.14f);
                if (a >= 0) d[i] += d[a] * 0.25f;
                if (b >= 0) d[i] += d[b] * 0.12f;
                d[i] = Mathf.Clamp(d[i], -1f, 1f);
            }
            return Clip(Silah, d);
        }

        /// <summary>Çan/gong benzeri tonlar art arda (her biri harmoniklerle, uzun sönüm).</summary>
        static AudioClip Bells(float[] freqs, float step, float decay)
        {
            float len = step * (freqs.Length - 1) + decay;
            int n = (int)(Rate * len);
            var d = new float[n];
            for (int k = 0; k < freqs.Length; k++)
            {
                int start = (int)(Rate * step * k);
                for (int i = start; i < n; i++)
                {
                    float t = (i - start) / (float)Rate;
                    float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 3.2f / decay);
                    float f = freqs[k];
                    float s = Mathf.Sin(2 * Mathf.PI * f * t) + 0.45f * Mathf.Sin(2 * Mathf.PI * f * 2.01f * t) * Mathf.Exp(-t * 4f)
                              + 0.2f * Mathf.Sin(2 * Mathf.PI * f * 3.0f * t) * Mathf.Exp(-t * 7f);
                    d[i] += s * env * 0.28f;
                }
            }
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(d[i], -1f, 1f);
            return Clip("Can", d);
        }

        static AudioClip Tone(float freq, float len, float vol, float noiseCut)
        {
            int n = (int)(Rate * len);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = Mathf.Sin(2 * Mathf.PI * freq * t) * Mathf.Exp(-t * 30f) * vol;
            }
            return Clip("Ton", d);
        }

        static AudioClip Sweep(float f0, float f1, float len)
        {
            int n = (int)(Rate * len);
            var d = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float x = i / (float)n;
                ph += 2 * Mathf.PI * Mathf.Lerp(f0, f1, x) / Rate;
                d[i] = (Mathf.Sin(ph) + 0.3f * Mathf.Sin(ph * 2f)) * Mathf.Sin(Mathf.PI * x) * 0.4f;
            }
            return Clip("Sweep", d);
        }
    }
}
