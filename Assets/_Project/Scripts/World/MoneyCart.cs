using UnityEngine;
using UnityEngine.AI;

namespace GrandBazaar
{
    /// <summary>
    /// Para arabası: sahnede kayıtlı kapalı rota üzerinde, önünde ve arkasında birer güvenlikle gezer. Durumu GameManager'da
    /// (Cart, CartDistanceNow); konum her makinede rotadan hesaplanır. Rota editör aracıyla çizilir
    /// (GrandBazaar/World/Satıcı ve Para Arabası). Görünüm oyunda kurulur.
    /// </summary>
    public class MoneyCart : MonoBehaviour
    {
        public static MoneyCart Instance { get; private set; }

        [SerializeField] CharacterSet set;
        [SerializeField] int guardModel = 4;
        [Tooltip("Rotanın noktaları (dünya, eşit aralıklı, kapalı halka).")]
        [SerializeField] Vector3[] route;
        [SerializeField] float spacing = 1f;

        const float FrontGap = 2.1f, BackGap = 1.75f;   // güvenliklerin araba merkezine uzaklığı (m)

        public bool HasRoute => route != null && route.Length > 10;
        public float RouteLength => HasRoute ? route.Length * spacing : 0f;
        public Vector3[] Route => route;

        /// <summary>Arabanın şu anki yeri (görünmüyorsa false).</summary>
        public bool TryGetPosition(out Vector3 p)
        {
            p = root != null ? root.position : default;
            return root != null && root.gameObject.activeSelf;
        }

        Transform root, lid, load;
        readonly Transform[] wheels = new Transform[4];
        readonly GameObject[] guards = new GameObject[2];
        GameManager.CartPhase shown = GameManager.CartPhase.None;
        float lastDistance, lidAngle;

        readonly Transform[] guardGun = new Transform[2], guardMark = new Transform[2];

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        // ------------------------------------------------------------------ Rota

        Vector3 Raw(float d)
        {
            float f = Mathf.Repeat(d / spacing, route.Length);
            int i = Mathf.Min((int)f, route.Length - 1);
            return Vector3.Lerp(route[i], route[(i + 1) % route.Length], f - i);
        }

        /// <summary>Rotanın d metresindeki nokta (köşeler yumuşatılmış).</summary>
        public Vector3 Evaluate(float d) => HasRoute ? (Raw(d - 0.7f) + Raw(d) * 2f + Raw(d + 0.7f)) * 0.25f : transform.position;

        public Quaternion Facing(float d)
        {
            Vector3 f = Evaluate(d + 0.8f) - Evaluate(d - 0.8f);
            f.y = 0f;
            return f.sqrMagnitude > 0.001f ? Quaternion.LookRotation(f) : Quaternion.identity;
        }

        /// <summary>Güvenliğin yürüyüşteki yeri ve baktığı yön (araba d metredeyken).</summary>
        public void GuardPose(int i, float d, out Vector3 pos, out Quaternion facing)
        {
            float gd = d + (i == 0 ? FrontGap : -BackGap);
            pos = Evaluate(gd);
            facing = Facing(gd);
        }

        // ------------------------------------------------------------------ Görünüm

        public Transform BuildLook()
        {
            // model: Resources/Model/ParaArabasi (CartModelBuilder kurar)
            root = Instantiate(Resources.Load<GameObject>("Model/ParaArabasi"), transform).transform;
            root.name = "Araba";
            lid = root.Find("Kapak");
            load = root.Find("Yuk");
            for (int i = 0; i < 4; i++) wheels[i] = root.Find("Teker" + i);

            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 0.65f, -0.08f);
            box.size = new Vector3(1.08f, 1.15f, 1.8f);
            root.gameObject.AddComponent<Rigidbody>().isKinematic = true;
            var ob = root.gameObject.AddComponent<NavMeshObstacle>();   // NPC'ler çevresinden dolanır
            ob.shape = NavMeshObstacleShape.Box;
            ob.center = box.center;
            ob.size = box.size;
            ob.carving = false;
            return root;
        }

        public GameObject BuildGuard(int i)
        {
            var g = new GameObject("Guvenlik_" + i);
            g.transform.SetParent(transform, false);
            float gd = (i == 0 ? FrontGap : -BackGap) + lastDistance;
            g.transform.SetPositionAndRotation(Evaluate(gd), Facing(gd));
            var cap = g.AddComponent<CapsuleCollider>();
            cap.height = 1.8f; cap.radius = 0.35f; cap.center = new Vector3(0, 0.9f, 0);
            g.AddComponent<Rigidbody>().isKinematic = true;
            g.AddComponent<CartGuard>().index = i;
            var vis = g.AddComponent<CharacterVisual>();
            vis.Configure(set, guardModel);
            guardGun[i] = CloneGun(g.transform);
            vis.SetGun(guardGun[i]);
            guardMark[i] = BuildMark(g.transform);
            return g;
        }

        /// <summary>Oyuncunun silah modelinin kopyası (kapalı; nişan alınca görünür).</summary>
        static Transform CloneGun(Transform parent)
        {
            foreach (PlayerIdentity p in PlayerIdentity.All)
            {
                Revolver r = p != null ? p.GetComponent<Revolver>() : null;
                if (r == null || r.GunVisual == null) continue;
                var gun = Instantiate(r.GunVisual, parent);
                foreach (Renderer rend in gun.GetComponentsInChildren<Renderer>(true)) rend.enabled = true;
                gun.SetActive(false);
                return gun.transform;
            }
            return null;
        }

        /// <summary>Başının üstünde altın ünlem: seni fark etti.</summary>
        static Transform BuildMark(Transform parent)
        {
            var m = new GameObject("Unlem").transform;
            m.SetParent(parent, false);
            m.localPosition = new Vector3(0, 2.12f, 0);
            SimpleProp.Add(m, PrimitiveType.Cube, new Vector3(0, 0.22f, 0), new Vector3(0.065f, 0.2f, 0.065f), "M_SandikIsaret");
            SimpleProp.Add(m, PrimitiveType.Cube, Vector3.zero, new Vector3(0.065f, 0.065f, 0.065f), "M_SandikIsaret");
            m.gameObject.SetActive(false);
            return m;
        }

        /// <summary>Her makinede: güvenliğin atışı (ses, alev, iz).</summary>
        public void PlayGuardShot(int i, Vector3 end, bool impact)
        {
            if (i < 0 || i > 1 || guards[i] == null) return;
            Transform g = guards[i].transform, gun = guardGun[i];
            Vector3 muzzle = gun != null && gun.gameObject.activeInHierarchy ? gun.position + gun.forward * 0.22f : g.position + Vector3.up * 1.35f + g.forward * 0.5f;
            Sfx.Play3D(Sfx.Silah, muzzle, 1f, 60f, Random.Range(0.85f, 0.92f));
            ShotFx.Spawn(muzzle, end, impact);
        }

        // ------------------------------------------------------------------ Güncelleme

        void Update()
        {
            var gm = GameManager.Instance;
            var phase = gm != null && HasRoute ? gm.Cart : GameManager.CartPhase.None;
            if (root == null)
            {
                if (phase == GameManager.CartPhase.None) return;
                BuildLook();
            }
            float d = gm != null ? gm.CartDistanceNow : 0f;
            if (phase != shown)
            {
                if (phase == GameManager.CartPhase.Moving)
                {
                    lastDistance = d;
                    for (int i = 0; i < 2; i++)
                    {
                        if (guards[i] != null) Destroy(guards[i]);
                        guards[i] = gm.CartGuardAlive(i) ? BuildGuard(i) : null;
                    }
                }
                if (phase == GameManager.CartPhase.None)
                    for (int i = 0; i < 2; i++) if (guards[i] != null) Destroy(guards[i]);
                if (phase == GameManager.CartPhase.Robbed) Sfx.Play3D(Sfx.Toplama, root.position, 1f, 30f);
                shown = phase;
            }
            bool on = phase != GameManager.CartPhase.None;
            if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
            if (!on) return;

            root.SetPositionAndRotation(Evaluate(d), Facing(d));
            float moved = d - lastDistance;
            lastDistance = d;
            if (Mathf.Abs(moved) < 2f) foreach (var w in wheels) w.Rotate(moved / 0.3f * Mathf.Rad2Deg, 0f, 0f, Space.Self);

            bool robbed = phase == GameManager.CartPhase.Robbed;
            if (load.gameObject.activeSelf == robbed) load.gameObject.SetActive(!robbed);
            lidAngle = Mathf.MoveTowards(lidAngle, robbed ? -68f : 0f, Time.deltaTime * 220f);
            lid.localRotation = Quaternion.Euler(lidAngle, 0, 0);

            for (int i = 0; i < 2; i++)
            {
                var g = guards[i];
                if (g == null) continue;
                GuardPose(i, d, out Vector3 at, out Quaternion look);
                PlayerIdentity target = gm.CartGuardTarget(i);
                if (target != null)
                {
                    Vector3 to = target.transform.position - at;
                    to.y = 0f;
                    if (to.sqrMagnitude > 0.01f) look = Quaternion.LookRotation(to);
                }
                // hedefe hızla döner, bitince yürüyüş yönüne yumuşakça
                g.transform.SetPositionAndRotation(at, Quaternion.RotateTowards(g.transform.rotation, look, (target != null ? 420f : 200f) * Time.deltaTime));
                SetAlert(i, target != null);
                if (!gm.CartGuardAlive(i)) DropGuard(i, -g.transform.forward);   // düşme haberi kaçtıysa
            }
        }

        void SetAlert(int i, bool on)
        {
            var vis = guards[i].GetComponent<CharacterVisual>();
            if (vis != null) vis.ForceAim = on;
            if (guardGun[i] != null && guardGun[i].gameObject.activeSelf != on) guardGun[i].gameObject.SetActive(on);
            if (guardMark[i] != null && guardMark[i].gameObject.activeSelf != on) guardMark[i].gameObject.SetActive(on);
        }

        /// <summary>Vurulan güvenlik oyuncular gibi yıkılır (push: kurşunun gittiği yön).</summary>
        public void DropGuard(int i, Vector3 push)
        {
            if (i < 0 || i > 1 || guards[i] == null) return;
            SetAlert(i, false);
            foreach (var c in guards[i].GetComponentsInChildren<Collider>()) c.enabled = false;   // beden zemini ararken kendi gövdesini bulmasın
            DeathBody.Spawn(guards[i].GetComponent<CharacterVisual>(), push, PlayerIdentity.RespawnDelay);
            guards[i].SetActive(false);
            Destroy(guards[i]);
            guards[i] = null;
        }
    }
}
