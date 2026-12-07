using System.Collections.Generic;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Dilenci: kepenkli bir dükkânın önünde, kilim üstünde bakır kâsesiyle bekler. Arama fazında yanına gelip E'ye basan
    /// oyuncunun takımına, rakibin eşyasının saklandığı dükkân türünü söyler (GameManager.RequestHint). Her oyuncuya bir kez.
    /// Sahnede editör aracıyla yerleştirilir (GrandBazaar/World/Dilencileri Yerleştir); görünüm oyunda kurulur.
    /// </summary>
    public class BeggarSpot : MonoBehaviour
    {
        public static readonly List<BeggarSpot> All = new List<BeggarSpot>();
        static List<BeggarSpot> sorted;

        [SerializeField] CharacterSet set;
        [SerializeField] int modelIndex;

        public int Id
        {
            get { EnsureSorted(); return sorted.IndexOf(this); }
        }

        public static BeggarSpot ById(int id)
        {
            EnsureSorted();
            return id >= 0 && id < sorted.Count ? sorted[id] : null;
        }

        static void EnsureSorted()
        {
            if (sorted != null) return;
            All.RemoveAll(b => b == null);
            sorted = new List<BeggarSpot>(All);
            sorted.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        void OnEnable() { All.Add(this); sorted = null; }
        void OnDisable() { All.Remove(this); sorted = null; }

        /// <summary>Bu makinedeki oyuncuya en yakın, konuşma mesafesindeki dilenci (yoksa null).</summary>
        public static BeggarSpot NearestTo(Vector3 p, float range)
        {
            BeggarSpot best = null;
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

        void Start()
        {
            BuildLook();
        }

        void BuildLook()
        {
            Prim(PrimitiveType.Cube, new Vector3(0, 0.012f, 0.15f), new Vector3(1.1f, 0.02f, 0.75f), "M_DilenciKilim");
            Prim(PrimitiveType.Cube, new Vector3(0, 0.024f, 0.15f), new Vector3(0.9f, 0.006f, 0.55f), "M_DilenciKilimIc");
            Prim(PrimitiveType.Cylinder, new Vector3(0.18f, 0.06f, 0.55f), new Vector3(0.22f, 0.04f, 0.22f), "M_DilenciKase");   // bakır kâse
            Prim(PrimitiveType.Cylinder, new Vector3(-0.42f, 0.75f, 0.05f), new Vector3(0.04f, 0.75f, 0.04f), "M_DilenciAsa");   // asa
            if (set != null && set.models != null && set.models.Length > 0)
            {
                var m = Instantiate(set.models[Mathf.Abs(modelIndex) % set.models.Length], transform);
                m.name = "Dilenci";
                m.transform.localPosition = new Vector3(0, set.yOffset, 0);
                m.transform.localRotation = Quaternion.identity;
                m.transform.localScale = Vector3.one * set.scale;
                var anim = m.GetComponent<Animator>();
                if (anim == null) anim = m.AddComponent<Animator>();
                anim.runtimeAnimatorController = set.controller;
                anim.applyRootMotion = false;
                model = m.transform;
            }
        }

        GameObject Prim(PrimitiveType type, Vector3 pos, Vector3 scale, string material)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            var mat = Resources.Load<Material>("Malzeme/" + material);   // build'de mor görünmesin: hazır malzeme
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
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
                {
                    Quaternion look = Quaternion.Inverse(transform.rotation) * Quaternion.LookRotation(d);
                    want = Quaternion.RotateTowards(Quaternion.identity, look, 70f);
                }
            }
            model.localRotation = Quaternion.Slerp(model.localRotation, want, 1f - Mathf.Exp(-3f * Time.deltaTime));
        }
    }
}
