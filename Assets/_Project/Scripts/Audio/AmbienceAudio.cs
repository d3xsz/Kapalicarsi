using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Arka plan sesleri:
    /// - Çarşı uğultusu (Resources/Ses/Kalabalik): kapalı mekânda konuşan kalabalık, kısık. Arama fazında (herkes doğunca)
    ///   biraz daha belirgin, saklama fazında daha kısık, menü/lobide yok denecek kadar az.
    /// - Ana menü müziği (Resources/Ses/MenuMuzik, varsa): menü, lobi ve maç sonunda çalar; maça girince yumuşakça kısılır.
    /// </summary>
    public class AmbienceAudio : MonoBehaviour
    {
        [SerializeField] float searchVolume = 0.16f;
        [SerializeField] float hideVolume = 0f;   // saklama fazında NPC yok: uğultu da yok
        [SerializeField] float menuCrowdVolume = 0f;
        [SerializeField] float musicVolume = 0.45f;
        AudioSource crowd, music;

        void Start()
        {
            var c = Sfx.Recorded("Kalabalik");
            if (c != null) crowd = Loop(c, Random.Range(0f, c.length * 0.9f));
            var m = Sfx.Recorded("MenuMuzik");
            if (m != null) music = Loop(m, 0f);
        }

        AudioSource Loop(AudioClip clip, float startTime)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.spatialBlend = 0f;
            src.playOnAwake = false;
            src.volume = 0f;
            src.time = startTime;
            src.Play();
            return src;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool hide = gm != null && gm.Phase == GamePhase.Hide;
            bool search = gm != null && gm.Phase == GamePhase.Search;
            if (crowd != null)
            {
                float target = (search && gm.Deployed ? searchVolume : hide || search ? hideVolume : menuCrowdVolume) * GameSettings.Ambience;
                crowd.volume = Mathf.MoveTowards(crowd.volume, target, Time.deltaTime * 0.1f);
            }
            if (music != null)
            {
                float target = hide || search ? 0f : musicVolume * GameSettings.Music;
                music.volume = Mathf.MoveTowards(music.volume, target, Time.deltaTime * (target > music.volume ? 0.25f : 0.35f));
            }
        }
    }
}
