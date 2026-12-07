using System.Collections.Generic;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Verici açıkken rakipler duvar arkasından kırmızı parlar (haritada göründükleri süre kadar, sadece vericiyi açan takımda).
    /// Gövde mesh'inin aynı kemiklere bağlı bir kopyası çizilir; kopya oyuncunun altında durmaz,
    /// böylece gizleme, kılık değiştirme ve yıkılan beden kodları onu görmez.
    /// </summary>
    public class RevealGlow : MonoBehaviour
    {
        const float FadeIn = 0.25f, FadeOut = 0.5f;
        static readonly int FadeId = Shader.PropertyToID("_RevealFade");

        class Glow
        {
            public GameObject model;              // kopyanın bağlı olduğu model (kılık değişince yenilenir)
            public SkinnedMeshRenderer source, copy;
            public Animator anim;
            public AnimatorCullingMode culling;
            public bool on;
        }

        readonly Dictionary<PlayerIdentity, Glow> glows = new Dictionary<PlayerIdentity, Glow>();
        readonly List<PlayerIdentity> gone = new List<PlayerIdentity>();
        GameManager gm;
        Material[] materials;
        float shownAt;
        bool active;

        void Awake()
        {
            gm = GetComponent<GameManager>();
            materials = new[]
            {
                Resources.Load<Material>("Malzeme/M_VericiDolgu"),
                Resources.Load<Material>("Malzeme/M_VericiKenar"),
                Resources.Load<Material>("Malzeme/M_VericiHale"),
            };
        }

        void OnDestroy() => Clear();

        void LateUpdate()
        {
            PlayerIdentity me = PlayerIdentity.Local;
            bool reveal = me != null && gm.RevealActive;
            if (!reveal)
            {
                if (active) Clear();
                active = false;
                return;
            }
            if (!active) { active = true; shownAt = Time.time; }
            float fade = Mathf.Clamp01(Mathf.Min((Time.time - shownAt) / FadeIn, gm.RevealSecondsLeft / FadeOut));
            Shader.SetGlobalFloat(FadeId, fade * (0.88f + 0.12f * Mathf.Sin(Time.time * 5f)));

            foreach (PlayerIdentity p in PlayerIdentity.All)
                if (p != null && p.Team != me.Team && !glows.ContainsKey(p)) glows.Add(p, new Glow());
            foreach (var kv in glows)
            {
                PlayerIdentity p = kv.Key;
                if (p == null) { gone.Add(p); continue; }
                Bind(p, kv.Value);
                Glow g = kv.Value;
                Set(g, p.Team != me.Team && !p.IsDead && g.source != null && g.source.enabled && g.source.gameObject.activeInHierarchy);
            }
            foreach (PlayerIdentity p in gone) { Release(glows[p]); glows.Remove(p); }
            gone.Clear();
        }

        void Bind(PlayerIdentity p, Glow g)
        {
            var visual = p.GetComponent<CharacterVisual>();
            GameObject model = visual != null ? visual.Model : null;
            if (model == g.model && (model == null || g.copy != null)) return;
            Release(g);
            g.model = model;
            g.source = model != null ? model.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (g.source == null) return;
            g.anim = model.GetComponent<Animator>();
            var go = new GameObject("VericiParlama");
            go.transform.SetPositionAndRotation(g.source.transform.position, g.source.transform.rotation);
            g.copy = go.AddComponent<SkinnedMeshRenderer>();
            g.copy.sharedMesh = g.source.sharedMesh;
            g.copy.bones = g.source.bones;
            g.copy.rootBone = g.source.rootBone;
            g.copy.localBounds = g.source.localBounds;
            g.copy.sharedMaterials = materials;
            g.copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.copy.receiveShadows = false;
            g.copy.allowOcclusionWhenDynamic = false;   // duvar arkasındayken de çizilsin
            g.copy.enabled = false;
        }

        static void Set(Glow g, bool on)
        {
            if (g.copy == null || g.on == on) return;
            g.on = on;
            g.copy.enabled = on;
            if (g.anim == null) return;
            // görünmeyen karakterin kemikleri durur; parlarken yürüyüşü duvar arkasında da sürsün
            if (on) { g.culling = g.anim.cullingMode; g.anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
            else g.anim.cullingMode = g.culling;
        }

        static void Release(Glow g)
        {
            Set(g, false);
            if (g.copy != null) Destroy(g.copy.gameObject);
            g.copy = null; g.source = null; g.anim = null; g.model = null; g.on = false;
        }

        void Clear()
        {
            foreach (Glow g in glows.Values) Release(g);
            glows.Clear();
        }
    }
}
