using System.Collections.Generic;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Köşe satıcısı: sokak köşesinde masasının başında durur. Arama fazında yanına gelip E'ye basan oyuncu parasıyla cihaz alır
    /// (GameManager.RequestBuy). Sahnede editör aracıyla yerleştirilir (GrandBazaar/World/Satıcı ve Para Arabası); görünüm oyunda kurulur.
    /// </summary>
    public class SellerSpot : MonoBehaviour
    {
        public static readonly List<SellerSpot> All = new List<SellerSpot>();
        static List<SellerSpot> sorted;
        public const float TalkRange = 2.6f;

        [SerializeField] CharacterSet set;
        [SerializeField] int modelIndex;

        public int Id { get { EnsureSorted(); return sorted.IndexOf(this); } }

        public static SellerSpot ById(int id)
        {
            EnsureSorted();
            return id >= 0 && id < sorted.Count ? sorted[id] : null;
        }

        static void EnsureSorted()
        {
            if (sorted != null) return;
            All.RemoveAll(b => b == null);
            sorted = new List<SellerSpot>(All);
            sorted.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        void OnEnable() { All.Add(this); sorted = null; }
        void OnDisable() { All.Remove(this); sorted = null; }

        public static SellerSpot NearestTo(Vector3 p, float range)
        {
            SellerSpot best = null;
            float bd = range * range;
            foreach (var b in All)
            {
                if (b == null) continue;
                Vector3 d = b.transform.position - p; d.y = 0f;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = b; }
            }
            return best;
        }

        Transform model;

        void Start() => BuildLook();

        /// <summary>Masa (sedef kakmalı, üstünde sattıkları ve fener; SellerModelBuilder kurar) ve başında duran adam.</summary>
        public void BuildLook()
        {
            var t = Instantiate(Resources.Load<GameObject>("Model/SaticiMasasi"), transform).transform;
            t.name = "Masa";
            t.localPosition = new Vector3(0.72f, 0f, 0.12f);

            // içinden geçilmesin: NPC'ler çevresinden dolanır, oyuncu çarpar
            if (Application.isPlaying)
            {
                var box = gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0.72f, 0.5f, 0.12f);
                box.size = new Vector3(0.86f, 1f, 0.58f);
                var body = gameObject.AddComponent<CapsuleCollider>();
                body.center = new Vector3(0, 0.9f, 0);
                body.height = 1.8f;
                body.radius = 0.28f;
                var ob = gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                ob.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                ob.center = new Vector3(0.42f, 0.7f, 0.08f);
                ob.size = new Vector3(1.5f, 1.4f, 0.75f);
                ob.carving = true;
            }

            if (set == null || set.models == null || set.models.Length == 0) return;
            var m = Instantiate(set.models[Mathf.Abs(modelIndex) % set.models.Length], transform);
            m.name = "Satici";
            m.transform.localPosition = new Vector3(0, set.yOffset, 0);
            m.transform.localRotation = Quaternion.identity;
            m.transform.localScale = Vector3.one * set.scale;
            var anim = m.GetComponent<Animator>();
            if (anim == null) anim = m.AddComponent<Animator>();
            anim.runtimeAnimatorController = set.controller;
            anim.applyRootMotion = false;
            model = m.transform;
        }

        void LateUpdate()
        {
            // yakındaki oyuncuya döner (yavaşça); uzaktayken sokağa bakar
            if (model == null) return;
            var me = PlayerIdentity.Local;
            Quaternion want = Quaternion.identity;
            if (me != null)
            {
                Vector3 d = me.transform.position - transform.position; d.y = 0f;
                if (d.sqrMagnitude < 25f && d.sqrMagnitude > 0.01f)
                    want = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Inverse(transform.rotation) * Quaternion.LookRotation(d), 70f);
            }
            model.localRotation = Quaternion.Slerp(model.localRotation, want, 1f - Mathf.Exp(-3f * Time.deltaTime));
        }
    }

    /// <summary>Oyun içinde kurulan basit low-poly parçalar (malzemeler Resources/Malzeme'den: build'de mor olmasın).</summary>
    public static class SimpleProp
    {
        public static GameObject Add(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, string material, Quaternion? rot = null)
        {
            var g = GameObject.CreatePrimitive(type);
            var col = g.GetComponent<Collider>();
            if (Application.isPlaying) { col.enabled = false; Object.Destroy(col); } else Object.DestroyImmediate(col);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot ?? Quaternion.identity;
            g.transform.localScale = scale;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = Resources.Load<Material>("Malzeme/" + material);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
    }
}
