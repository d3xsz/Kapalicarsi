using Unity.Netcode;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Kapsül yerine insan modeli: setten bir model seçer (ağ kimliğine göre, her makinede aynı),
    /// kapsül görselini gizler ve Animator'ı gerçek hareket hızıyla sürer (bekleme / yürüme / koşma).
    /// Hız konum değişiminden hesaplandığı için ağ üzerinden ek veri gerekmez; NPC, bot ve oyuncu için aynı.
    /// Çarpıştırıcılar değişmez (kapsül oynanışta aynen durur).
    /// </summary>
    public class CharacterVisual : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AirId = Animator.StringToHash("Havada");
        static readonly int JumpId = Animator.StringToHash("Zipla");
        float jumpUntil, jumpTriggerAt = -1f;

        /// <summary>Zıplama animasyonu (Hodaart Jump, tam klip). Bu süre boyunca adım sesi çalmaz.</summary>
        public void PlayJump()
        {
            if (anim == null || !anim.isActiveAndEnabled) return;
            bool has = false;
            foreach (var p in anim.parameters) if (p.nameHash == JumpId) { has = true; break; }
            if (!has) return;
            anim.ResetTrigger(JumpId);
            anim.SetTrigger(JumpId);
            jumpTriggerAt = Time.time;
            jumpUntil = Time.time + 0.75f;   // koşarak zıplama
        }

        [SerializeField] CharacterSet set;
        [SerializeField] Renderer[] placeholder;   // gizlenecek kapsül görselleri
        [SerializeField] float speedSmoothing = 10f;

        [Header("Nişan (sadece Revolver olan oyuncu)")]
        [SerializeField] Transform gunVisual;
        [SerializeField] float aimBlendSpeed = 10f;

        Animator anim;
        Vector3 lastPos;
        float speed;
        NpcAgent npc;
        Revolver revolver;
        Transform upperArmR, forearmR;
        float aimWeight;
        readonly System.Collections.Generic.List<Transform> footEnds = new System.Collections.Generic.List<Transform>();
        static readonly RaycastHit[] groundHits = new RaycastHit[8];

        public GameObject Model { get; private set; }
        /// <summary>Seçilen modelin adı (HUD portresi: Resources/UI/Portre/&lt;ad&gt;). Model kurulmadan null.</summary>
        public string ModelName => modelName;

        /// <summary>Kodla eklenen karakter için (ör. ana menüdeki yerel NPC'ler): Start'tan önce çağrılır.</summary>
        public void Configure(CharacterSet characterSet, int fixedModel = -1)
        {
            fixedIndex = fixedModel;
            set = characterSet;
            placeholder ??= new Renderer[0];
        }
        public Transform RightHand { get; private set; }

        /// <summary>Revolver'ı olmayan karakter için nişan (para arabası güvenliği).</summary>
        public bool ForceAim { get; set; }
        public void SetGun(Transform gun) => gunVisual = gun;
        bool Aiming => revolver != null ? revolver.IsAiming : ForceAim;

        int defaultIndex = -1, fixedIndex = -1;
        PlayerIdentity identity;
        public int ModelIndex { get; private set; } = -1;
        public int ModelCount => set != null && set.models != null ? set.models.Length : 0;

        void Start()
        {
            if (set == null || set.models == null || set.models.Length == 0) return;
            var no = GetComponent<NetworkObject>();
            ulong key = no != null && no.IsSpawned ? no.NetworkObjectId : (ulong)(uint)(transform.position.GetHashCode() ^ gameObject.name.GetHashCode());
            defaultIndex = (int)(Hash(key) % (uint)set.models.Length);
            if (fixedIndex >= 0) defaultIndex = fixedIndex % set.models.Length;
            identity = GetComponent<PlayerIdentity>();
            // oyuncu/bot: host'un rastgele seçtiği model (her oyunda farklı); NPC: ağ kimliğinden
            if (identity != null && identity.BaseModel >= 0) defaultIndex = identity.BaseModel % set.models.Length;
            int index = identity != null && identity.DisguiseModel >= 0 ? identity.DisguiseModel % set.models.Length : defaultIndex;
            if (identity != null)
            {
                identity.DisguiseChanged += OnDisguiseChanged;
                identity.BaseModelChanged += OnBaseModelChanged;
            }
            BuildModel(index, key);
            MakeContactShadow();
            revolver = GetComponent<Revolver>();
            if (placeholder != null) foreach (var r in placeholder) if (r != null) r.enabled = false;
            npc = GetComponent<NpcAgent>();
            lastPos = transform.position;
        }

        void OnDestroy()
        {
            if (identity != null)
            {
                identity.DisguiseChanged -= OnDisguiseChanged;
                identity.BaseModelChanged -= OnBaseModelChanged;
            }
        }

        /// <summary>Host yeni bir karakter modeli seçti (oyuna giriş / yeni maç). Kılık değiştirmişse kılık kalır.</summary>
        void OnBaseModelChanged(int model)
        {
            if (set == null || set.models == null || set.models.Length == 0 || model < 0) return;
            defaultIndex = model % set.models.Length;
            if (identity != null && identity.DisguiseModel >= 0) return;
            if (defaultIndex == ModelIndex) return;
            BuildModel(defaultIndex, (ulong)defaultIndex * 7919UL);
        }

        /// <summary>Kılık değişti: modeli yenisiyle değiştir (-1: kendi modeline dön).</summary>
        void OnDisguiseChanged(int model)
        {
            if (set == null || set.models == null || set.models.Length == 0) return;
            int index = model >= 0 ? model % set.models.Length : defaultIndex;
            if (index == ModelIndex) return;
            BuildModel(index, (ulong)index * 7919UL);
        }

        void BuildModel(int index, ulong key)
        {
            bool hidden = Model != null && !Model.activeSelf;
            if (Model != null) Destroy(Model);
            ModelIndex = index;
            footEnds.Clear();
            RightHand = upperArmR = forearmR = null;
            spine = chest = head = neck = null;
            for (int i = 0; i < fingers.Length; i++) fingers[i] = null;
            fingersCurled = false;
            handOffsetReady = false;

            Model = Instantiate(set.models[index], transform);
            Model.name = "Model";
            modelName = set.models[index].name;
            // Oyuncunun CharacterController'ı zeminden skinWidth kadar yukarıda durur; model o kadar aşağı.
            // Klipler ayağı kök noktasına oturtur; kökün zeminden farkı LateUpdate'te ışınla düzeltilir.
            baseLift = set.yOffset + (set.modelLift != null && index < set.modelLift.Length ? set.modelLift[index] : 0f);
            Model.transform.localPosition = new Vector3(0, baseLift + modelLift, 0);
            Model.transform.localRotation = Quaternion.identity;
            Model.transform.localScale = Vector3.one * set.scale;
            anim = Model.GetComponent<Animator>();
            if (anim == null) anim = Model.AddComponent<Animator>();
            anim.runtimeAnimatorController = set.controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            // her karakter farklı fazda yürüsün
            anim.Play(0, 0, (Hash(key + 7) % 1000) / 1000f);

            if (anim.isHuman)
            {
                // Humanoid (Hodaart/Mixamo): kemikler avatar eşlemesinden
                RightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                upperArmR = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                forearmR = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                spine = anim.GetBoneTransform(HumanBodyBones.Spine);
                chest = anim.GetBoneTransform(HumanBodyBones.Chest);
                head = anim.GetBoneTransform(HumanBodyBones.Head);
                neck = anim.GetBoneTransform(HumanBodyBones.Neck);
                foreach (var b in new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                {
                    var t = anim.GetBoneTransform(b);
                    if (t != null) footEnds.Add(t);
                }
            }
            else
            {
                foreach (var t in Model.GetComponentsInChildren<Transform>())
                {
                    if (t.name == "hand.R") RightHand = t;
                    else if (t.name == "upper_arm.R") upperArmR = t;
                    else if (t.name == "forearm.R") forearmR = t;
                    else if (t.name == "heel.02.L_end" || t.name == "heel.02.R_end" || t.name == "toe.L_end" || t.name == "toe.R_end") footEnds.Add(t);
                }
            }
            // sağ elin parmak zinciri (bıçağı kavrarken kıvrılır)
            Transform bone = RightHand;
            for (int i = 0; i < fingers.Length && bone != null; i++)
            {
                Transform next = null;
                foreach (Transform child in bone) if (child.name.EndsWith(fingerNames[i])) next = child;
                fingers[i] = bone = next;
            }
            // gizli oyuncunun (saklama fazında rakip / ölü) yeni modeli de gizli kalsın
            if (identity != null && identity.IsDead) foreach (var r in Model.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            if (hidden) Model.SetActive(false);
        }

        void Update()
        {
            if (anim == null) return;
            if (npc != null && npc.IsDead) { anim.enabled = false; return; }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 d = transform.position - lastPos;
            d.y = 0;
            lastPos = transform.position;
            float target = d.magnitude / dt;
            if (target > 8f) target = 0f;   // ışınlanma / yeniden doğma
            speed = Mathf.Lerp(speed, target, 1f - Mathf.Exp(-speedSmoothing * dt));
            anim.SetFloat(SpeedId, speed);
            // kullanılmayan zıplama tetiği (ör. koşarken gelen) sonradan beklenmedik anda zıplatmasın
            if (jumpTriggerAt >= 0f && Time.time - jumpTriggerAt > 0.3f) { anim.ResetTrigger(JumpId); jumpTriggerAt = -1f; }
            UpdateAirborne(dt);
            Footsteps(d.magnitude);
        }

        // ------------------------------------------------------------------ Zıplama
        // Havada mı: konumun zemine göre yüksekliğinden (ağdaki diğer oyuncular için de aynı; ek veri gerekmez).
        bool airborne, hasAirParam;
        float lastY, groundedSince = -1f;
        Animator airAnim;

        void UpdateAirborne(float dt)
        {
            if (airAnim != anim)
            {
                airAnim = anim;
                hasAirParam = false;
                if (anim != null)
                    foreach (var p in anim.parameters) if (p.nameHash == AirId) hasAirParam = true;
                lastY = transform.position.y;
            }
            float vy = (transform.position.y - lastY) / dt;
            lastY = transform.position.y;
            if (Mathf.Abs(vy) > 12f) vy = 0f;   // ışınlanma
            // zemine bakmak pahalı: sadece dikey hareket varken ya da havadayken
            if (Mathf.Abs(vy) > 0.4f || airborne)
            {
                float h = transform.position.y - CastGroundFrom(1.8f);
                if (h > 0.22f) { airborne = true; groundedSince = -1f; }
                else if (airborne)
                {
                    // iniş: 0,05 sn yerde kalınca (zemin ışınındaki tek karelik titreme zıplatmasın)
                    if (groundedSince < 0f) groundedSince = Time.time;
                    else if (Time.time - groundedSince >= 0.05f) { airborne = false; groundedSince = -1f; }
                }
            }
            if (hasAirParam) anim.SetBool(AirId, airborne);
        }

        /// <summary>Kök noktasının altındaki zemin (karakterin kendisi hariç), daha uzun ışınla.</summary>
        float CastGroundFrom(float down)
        {
            Vector3 o = transform.position + Vector3.up * 0.3f;
            int n = Physics.RaycastNonAlloc(o, Vector3.down, groundHits, down + 0.3f, ~0, QueryTriggerInteraction.Ignore);
            float best = transform.position.y - down, bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = groundHits[i];
                if (h.collider.transform.IsChildOf(transform) || h.normal.y < 0.7f) continue;
                if (h.distance < bestDist) { bestDist = h.distance; best = h.point.y; }
            }
            return best;
        }

        // ------------------------------------------------------------------ Ayak sesleri
        // Herkes için aynı (oyuncu NPC'den sesle ayırt edilmesin). Sadece dinleyiciye 16 m'den yakın karakterler çalar;
        // adım aralığı hıza göre (yürürken ~0,75 m, koşarken ~1,3 m). Resources/Ses/Adim_* kayıtları.
        AudioSource stepSource;
        float stepDist;
        static Transform listener;
        static int listenerFrame = -1;
        const float StepHearDistance = 16f;

        void Footsteps(float moved)
        {
            if (moved <= 0.0001f || moved > 1f || speed < 0.4f || airborne || Time.time < jumpUntil) { stepDist = 0f; return; }   // zıplarken adım sesi yok
            // ana menü ve lobide (menü arka planındaki yürüyen NPC'ler) ayak sesi yok: sadece maç içinde
            var gmF = GameManager.Instance;
            if (gmF == null || (gmF.Phase != GamePhase.Hide && gmF.Phase != GamePhase.Search)) { stepDist = 0f; return; }
            if (listenerFrame != Time.frameCount)
            {
                listenerFrame = Time.frameCount;
                var al = FindAnyObjectByType<AudioListener>();
                listener = al != null ? al.transform : null;
            }
            if (listener == null || (listener.position - transform.position).sqrMagnitude > StepHearDistance * StepHearDistance) { stepDist = 0f; return; }
            stepDist += moved;
            float stride = speed > 2.5f ? 1.3f : 0.75f;
            if (stepDist < stride) return;
            stepDist = 0f;
            var clip = Sfx.RandomVariant("Adim");
            if (clip == null) return;
            if (stepSource == null)
            {
                stepSource = gameObject.AddComponent<AudioSource>();
                stepSource.playOnAwake = false;
                stepSource.spatialBlend = 1f;
                stepSource.rolloffMode = AudioRolloffMode.Linear;
                stepSource.minDistance = 1.5f;
                stepSource.maxDistance = StepHearDistance;
                stepSource.dopplerLevel = 0f;
            }
            stepSource.pitch = Random.Range(0.9f, 1.08f) * (speed > 2.5f ? 1.05f : 1f);
            stepSource.PlayOneShot(clip, (speed > 2.5f ? 0.55f : 0.32f) * GameSettings.Effects);
        }

        /// <summary>Animator'dan sonra: ayakları zemine oturt, sonra nişan pozu.</summary>
        [Tooltip("Karede kemiklerle ayak oturtma. Kapalı: oturtma kliplerde; model yalnızca ışınla bulunan zemine kaydırılır.")]
        [SerializeField] bool runtimeGrounding = false;
        float modelLift, baseLift;
        string modelName;
        Transform shadow;
        static UnityEngine.Mesh shadowMesh;

        /// <summary>Ayak altına yumuşak koyu daire: çarşı içinde gerçek gölge olmadığından ayak yere bassa da havada görünür.</summary>
        void MakeContactShadow()
        {
            if (set.contactShadow == null) return;
            if (shadowMesh == null)
            {
                shadowMesh = new UnityEngine.Mesh { name = "TemasGolgesi" };
                shadowMesh.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) };
                shadowMesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                shadowMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                shadowMesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                shadowMesh.RecalculateBounds();
            }
            var go = new GameObject("TemasGolgesi");
            shadow = go.transform;
            shadow.SetParent(transform, false);
            shadow.localPosition = new Vector3(0, 0.015f, 0);
            shadow.localScale = new Vector3(set.contactShadowSize.x, 1, set.contactShadowSize.y);
            go.AddComponent<MeshFilter>().sharedMesh = shadowMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = set.contactShadow;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        static int groundTestLogged;
        static readonly bool groundTest = System.Environment.CommandLine.Contains("-gbAutotest");

        void LateUpdate()
        {
            // Test (autotest): birkaç karakterin ayak tabanı ile zemin arasındaki farkı bir kez yazar.
            if (groundTest && groundTestLogged < 8 && Time.time > 20f && footEnds.Count > 0 && speed > 0.5f == (groundTestLogged % 2 == 0) && Model != null)
            {
                float minY = float.MaxValue;
                foreach (var t in footEnds) minY = Mathf.Min(minY, t.position.y);
                float sole = minY + set.soleBelowBoneEnds * set.scale;
                Debug.Log($"[ZeminTest] {modelName} hız={speed:0.0} kök-zemin={(transform.position.y - CastGround()) * 100:0.0}cm taban-zemin={(sole - CastGround()) * 100:0.0}cm");
                groundTestLogged++;
                footEnds.Clear();   // bu karakter bir kez
            }
            if (runtimeGrounding) GroundFeet();
            else SnapModelToGround();
            InspectPose();
            AimPose();
            KnifePose();
        }

        // ------------------------------------------------------------------ Tezgâh başında inceleme
        // Duran ve önünde (açık dükkânın) tezgâhı olan herkes mallara eğilip bakar: baş gezinir, sağ el tezgâha uzanır,
        // arada bir eşyayı kaldırıp bakar. Her makinede yerel hesaplanır (konumdan); NPC ve tezgâhta arayan oyuncu aynı görünür.
        Transform spine, chest, head, neck;
        float inspectWeight, stillTime, nextCounterCheck;
        bool counterAhead;
        Vector3 counterPoint;   // tezgâh üstünde, karakterin önündeki nokta
        float inspectSeed = -1f;

        void InspectPose()
        {
            if (Model == null || head == null || (npc != null && npc.IsDead)) return;
            if (inspectSeed < 0f) inspectSeed = (Hash((ulong)(uint)(transform.position.GetHashCode() ^ gameObject.name.GetHashCode())) % 1000) / 10f;
            float dt = Time.deltaTime;
            stillTime = speed < 0.2f ? stillTime + dt : 0f;
            bool aiming = Aiming || (revolver != null && revolver.KnifeOut);

            if (stillTime > 0.35f && Time.time >= nextCounterCheck)
            {
                nextCounterCheck = Time.time + 0.4f;
                counterAhead = FindCounter(out counterPoint);
            }
            if (stillTime <= 0.35f) counterAhead = false;

            float target = counterAhead && !aiming ? 1f : 0f;
            inspectWeight = Mathf.MoveTowards(inspectWeight, target, dt / 0.45f);
            if (inspectWeight <= 0f) return;
            float w = inspectWeight * inspectWeight * (3f - 2f * inspectWeight);

            // döngü ~7 sn: önce tezgâha uzanıp gezinme, sonra eşyayı kaldırıp bakma, sonra bırakma
            float t = Time.time + inspectSeed;
            float cyc = Mathf.Repeat(t, 7f);
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.0f, 4.6f, cyc)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6.1f, 6.8f, cyc)));
            float sweep = Mathf.Sin(t * 0.9f) * 0.6f + Mathf.Sin(t * 0.37f + 1.3f) * 0.4f;   // -1..1 yavaş gezinme

            Vector3 fwd = transform.forward, right = transform.right;
            // gövde öne eğilir (kaldırınca biraz doğrulur)
            float bend = Mathf.Lerp(14f, 6f, lift) * w;
            if (spine != null) spine.rotation = Quaternion.AngleAxis(bend * 0.45f, right) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(bend * 0.55f, right) * chest.rotation;

            // sağ el: tezgâhın üstünde gezinen nokta ya da göğüs önü (kaldırılmış eşya)
            Vector3 reach = counterPoint + right * (0.12f + sweep * 0.25f) + Vector3.up * 0.06f;
            Vector3 held = (chest != null ? chest.position : head.position - Vector3.up * 0.35f) + fwd * 0.32f + right * 0.08f - Vector3.up * 0.05f;
            Vector3 handTarget = Vector3.Lerp(reach, held, lift);
            if (upperArmR != null && forearmR != null && RightHand != null)
            {
                float aw = w * 0.85f;
                Vector3 toT = (handTarget - upperArmR.position).normalized;
                Vector3 upperDir = (forearmR.position - upperArmR.position).normalized;
                // dirsek hafif bükük: üst kol hedefin biraz altına
                Vector3 upperGoal = (toT - Vector3.up * 0.25f * (1f + lift)).normalized;
                upperArmR.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(upperDir, upperGoal), aw) * upperArmR.rotation;
                Vector3 foreDir = (RightHand.position - forearmR.position).normalized;
                Vector3 foreGoal = (handTarget - forearmR.position).normalized;
                forearmR.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(foreDir, foreGoal), aw) * forearmR.rotation;
            }

            // baş: kaldırınca eline, değilse tezgâhta gezinen noktaya bakar
            Vector3 lookAt = Vector3.Lerp(counterPoint + right * sweep * 0.45f, handTarget + Vector3.up * 0.05f, lift);
            Vector3 want = (lookAt - head.position).normalized;
            Quaternion look = Quaternion.FromToRotation(Model.transform.forward, want);
            look = Quaternion.RotateTowards(Quaternion.identity, look, 45f);   // aşırı dönmesin
            // bu modellerde baş ağı boyun kemiğine bağlı (Head'i döndürmek sadece gözleri kaydırıyor)
            Transform hb = neck != null ? neck : head;
            hb.rotation = Quaternion.Slerp(Quaternion.identity, look, w * 0.8f) * hb.rotation;
        }

        static readonly RaycastHit[] counterHits = new RaycastHit[6];

        /// <summary>Önde 1,5 m içinde etkin bir tezgâh var mı? Varsa üst yüzeyinde, karakterin hizasındaki nokta.</summary>
        bool FindCounter(out Vector3 point)
        {
            point = default;
            Vector3 o = transform.position + Vector3.up * 0.7f;
            int n = Physics.RaycastNonAlloc(o, transform.forward, counterHits, 1.5f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = counterHits[i].collider;
                if (c == null || c.name != "Tezgah" || c.transform.IsChildOf(transform)) continue;
                Vector3 p = counterHits[i].point + transform.forward * 0.25f;
                point = new Vector3(p.x, c.bounds.max.y, p.z);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Kök noktası zeminde olmayabilir (NavMesh yüzeyi zeminden biraz yukarıda, oyuncu skinWidth kadar havada).
        /// Klipler ayağı köke oturttuğu için modeli kökün zemine uzaklığı kadar kaydırmak yeter (10 karede bir ışın).
        /// </summary>
        void SnapModelToGround()
        {
            if (Model == null || (npc != null && npc.IsDead)) return;
            float target = airborne ? 0f : Mathf.Clamp(GroundHeight() - transform.position.y, -0.4f, 0.4f);   // zıplarken zemine çekme
            modelLift = Mathf.Abs(target - modelLift) > 0.25f ? target : Mathf.Lerp(modelLift, target, 1f - Mathf.Exp(-15f * Time.deltaTime));
            var lp = Model.transform.localPosition;
            lp.y = baseLift + modelLift;
            Model.transform.localPosition = lp;
            if (shadow != null) shadow.localPosition = new Vector3(0, modelLift + 0.015f, 0);
        }

        /// <summary>En alttaki ayak noktası zemine değecek şekilde modeli yukarı/aşağı kaydırır.</summary>
        void GroundFeet()
        {
            if (Model == null || footEnds.Count == 0 || (npc != null && npc.IsDead)) return;
            float minY = float.MaxValue;
            foreach (var t in footEnds) minY = Mathf.Min(minY, t.position.y);
            float sole = minY + set.soleBelowBoneEnds * set.scale;
            float ground = GroundHeight();
            float delta = Mathf.Clamp(ground - sole, -0.4f, 0.4f);
            var lp = Model.transform.localPosition;
            lp.y += delta;
            Model.transform.localPosition = lp;
        }

        float cachedGround;
        int groundFrame = -1000;

        /// <summary>Zemin yüksekliği (ışınla). Zemin karede karede değişmez: her karakter 10 karede bir atar.</summary>
        float GroundHeight()
        {
            if (Time.frameCount - groundFrame < 10) return cachedGround;
            groundFrame = Time.frameCount + (int)(Hash((ulong)Mathf.Abs(transform.position.GetHashCode())) % 10) - 10;
            cachedGround = CastGround();
            return cachedGround;
        }

        float CastGround()
        {
            Vector3 o = transform.position + Vector3.up * 0.6f;
            int n = Physics.RaycastNonAlloc(o, Vector3.down, groundHits, 1.6f, ~0, QueryTriggerInteraction.Ignore);
            float best = transform.position.y;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = groundHits[i];
                if (h.collider.transform.IsChildOf(transform)) continue;   // kendi çarpıştırıcısı
                if (h.normal.y < 0.7f) continue;                            // duvar/tezgâh yanı değil
                if (h.distance < bestDist) { bestDist = h.distance; best = h.point.y; }
            }
            return best;
        }

        /// <summary>Nişan: sağ kolu ileri kaldırır, silahı ele yerleştirir.</summary>
        Quaternion handAimOffset = Quaternion.identity;
        bool handOffsetReady;

        void AimPose()
        {
            if (!handOffsetReady && RightHand != null)
            {
                // elin yerel yönleri modele göre değişir: ön kol yönüne göre elin kendi dönüşü (bir kez, bekleme pozunda)
                handOffsetReady = true;
                if (forearmR != null)
                {
                    Vector3 fwd = (RightHand.position - forearmR.position).normalized;
                    handAimOffset = Quaternion.Inverse(Quaternion.LookRotation(fwd, transform.up)) * RightHand.rotation;
                }
            }
            if ((revolver == null && gunVisual == null) || upperArmR == null || forearmR == null || RightHand == null) return;
            float target = Aiming ? 1f : 0f;
            aimWeight = Mathf.MoveTowards(aimWeight, target, aimBlendSpeed * Time.deltaTime);
            if (aimWeight <= 0f) return;
            Vector3 aimDir = (transform.forward + Vector3.down * 0.05f).normalized;
            Vector3 upperDir = (forearmR.position - upperArmR.position).normalized;
            upperArmR.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(upperDir, aimDir), aimWeight) * upperArmR.rotation;
            Vector3 foreDir = (RightHand.position - forearmR.position).normalized;
            forearmR.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(foreDir, aimDir), aimWeight) * forearmR.rotation;
            if (gunVisual != null && gunVisual.gameObject.activeSelf)
            {
                // kabza tam avuçta: silah elin önünde süzülmesin, koşarken de elle birlikte hareket etsin
                gunVisual.SetPositionAndRotation(RightHand.position + aimDir * 0.035f - Vector3.up * 0.015f, Quaternion.LookRotation(aimDir, Vector3.up));
                // el bileği namluyla aynı yöne: koşu animasyonunun el sallaması silahı yamultmasın
                RightHand.rotation = Quaternion.Slerp(RightHand.rotation, Quaternion.LookRotation(aimDir, Vector3.up) * handAimOffset, aimWeight);
            }
        }

        // ------------------------------------------------------------------ Bıçak
        float knifeWeight;
        static readonly string[] fingerNames = { "RightHandIndex1", "RightHandIndex2", "RightHandIndex3" };
        static readonly float[] fingerCurl = { 30f, 90f, 90f };
        readonly Transform[] fingers = new Transform[3];
        readonly Quaternion[] fingerBase = new Quaternion[3], fingerSet = new Quaternion[3];
        bool fingersCurled;

        /// <summary>Parmakları eksen çevresinde kıvırır. Animasyon parmaklara yazmıyorsa önceki karenin kıvrımı geri alınır, birikmez.</summary>
        void CurlFingers(Vector3 axis, float weight)
        {
            for (int i = 0; i < fingers.Length; i++)
            {
                Transform f = fingers[i];
                if (f == null) return;
                if (fingersCurled && Quaternion.Angle(f.localRotation, fingerSet[i]) < 0.1f) f.localRotation = fingerBase[i];
                fingerBase[i] = f.localRotation;
            }
            for (int i = 0; i < fingers.Length && weight > 0f; i++)
            {
                fingers[i].rotation = Quaternion.AngleAxis(-fingerCurl[i] * weight, axis) * fingers[i].rotation;
                fingerSet[i] = fingers[i].localRotation;
            }
            fingersCurled = weight > 0f;
        }

        /// <summary>Bıçak eldeyken ön kol ileride, hazır; savururken kol geri çekilip ileri saplar, gövde de döner.</summary>
        void KnifePose()
        {
            if (revolver == null || upperArmR == null || forearmR == null || RightHand == null) return;
            knifeWeight = Mathf.MoveTowards(knifeWeight, revolver.KnifeOut && !revolver.IsAiming ? 1f : 0f, aimBlendSpeed * Time.deltaTime);
            if (knifeWeight <= 0f)
            {
                if (fingersCurled) CurlFingers(Vector3.up, 0f);
                return;
            }
            Vector3 fwd = transform.forward, right = transform.right, up = Vector3.up;

            // -1: kol geride (gerilme), 0: hazır duruş, 1: tam uzanmış
            float t = revolver.SinceStab, s = 0f;
            if (t < Revolver.StabSeconds)
                s = t < 0.06f ? -Mathf.SmoothStep(0f, 1f, t / 0.06f)
                  : t < 0.15f ? Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.06f) / 0.09f))
                  : t < 0.22f ? 1f
                  : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.22f) / (Revolver.StabSeconds - 0.22f));
            Vector3 upperReady = -up * 0.85f + fwd * 0.22f + right * 0.45f, foreReady = fwd * 0.95f + up * 0.2f + right * 0.16f;
            Vector3 upperGoal = s < 0f ? Vector3.Slerp(upperReady, -up * 0.6f - fwd * 0.75f + right * 0.3f, -s) : Vector3.Slerp(upperReady, fwd - up * 0.22f, s);
            Vector3 foreGoal = s < 0f ? Vector3.Slerp(foreReady, fwd * 0.9f + up * 0.35f, -s) : Vector3.Slerp(foreReady, fwd - right * 0.12f - up * 0.02f, s);

            Transform twist = chest != null ? chest : spine;
            if (twist != null) twist.rotation = Quaternion.AngleAxis(-24f * s * knifeWeight, up) * twist.rotation;
            Vector3 upperDir = (forearmR.position - upperArmR.position).normalized;
            upperArmR.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(upperDir, upperGoal.normalized), knifeWeight) * upperArmR.rotation;
            Vector3 foreDir = (RightHand.position - forearmR.position).normalized;
            forearmR.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(foreDir, foreGoal.normalized), knifeWeight) * forearmR.rotation;

            // Başparmak üstte, avuç içe dönük; sap yumruğun içinde, namlu yukarı eğik. Saplarken bilek öne kırılır.
            Vector3 arm = (RightHand.position - forearmR.position).normalized;
            forearmR.rotation = Quaternion.AngleAxis(-40f * knifeWeight, arm) * forearmR.rotation;
            Quaternion fist = Quaternion.LookRotation(arm, up) * Quaternion.Euler(32f * Mathf.Max(0f, s), 0f, 0f);
            RightHand.rotation = Quaternion.Slerp(RightHand.rotation, fist * Quaternion.Euler(0f, 0f, -80f) * handAimOffset, knifeWeight);
            CurlFingers(fist * Vector3.up, knifeWeight);
            Transform knife = revolver.KnifeVisual;
            if (knife != null && knife.gameObject.activeSelf)
                knife.SetPositionAndRotation(RightHand.position + fist * new Vector3(-0.04f, 0.02f, 0.065f), fist * Quaternion.Euler(-45f, 0f, 0f));
        }

        static uint Hash(ulong v)
        {
            unchecked
            {
                ulong x = v * 0x9E3779B97F4A7C15UL;
                x ^= x >> 31;
                x *= 0xBF58476D1CE4E5B9UL;
                x ^= x >> 29;
                return (uint)x;
            }
        }
    }
}
