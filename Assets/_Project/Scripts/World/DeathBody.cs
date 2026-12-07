using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// Vurulanın (oyuncu, NPC, güvenlik) yere yıkılan bedeni. Her makinede yerel kurulur (ağ nesnesi değil, çarpıştırıcısı yok: kurşunu, kamerayı,
    /// yürüyeni etkilemez). Dizler çözülür, beden kurşunun geldiği yönün tersine devrilir, kollar açılır, yere çarpıp durur.
    /// Süre dolunca zemine gömülüp kaybolur.
    /// </summary>
    public class DeathBody : MonoBehaviour
    {
        /// <summary>Bedenin yere çarptığı an (sn): ses ve ekran buna göre.</summary>
        public const float ImpactTime = 0.72f;
        const float BuckleTime = 0.3f, SinkTime = 0.7f, BodyLength = 1.7f;

        Transform model;
        Vector3 ground;             // ayak altı
        Quaternion yawFrom, yawTo;
        bool front;                 // yüzüstü mü düşüyor
        float startedAt, life;
        bool landed;
        Transform shadow;

        float shadowY;
        Vector3 shadowSize;

        struct Limb { public Transform bone, tip; public Vector3 buckle, rest; }
        readonly Limb[] limbs = new Limb[8];
        Transform hips, chest, head;
        Transform[] all;
        Quaternion[] basePose;
        Transform[] touch;          // yere değebilecek noktalar
        float[] touchRadius;

        /// <summary>Bedenin yatacağı yön (dünya, yatay): ölüm kamerası ortasına bakar.</summary>
        public Vector3 FallDirection { get; private set; }

        public static DeathBody Spawn(CharacterVisual visual, Vector3 push, float life)
        {
            if (visual == null || visual.Model == null) return null;
            Transform owner = visual.transform;
            var root = new GameObject("Beden").AddComponent<DeathBody>();
            root.Init(visual, owner, push, life);
            return root;
        }

        void Init(CharacterVisual visual, Transform owner, Vector3 push, float lifeSeconds)
        {
            startedAt = Time.time;
            life = lifeSeconds;
            ground = owner.position;
            if (GameManager.Ground(owner.position + Vector3.up * 0.3f, out float y)) ground.y = y;
            transform.SetPositionAndRotation(ground, owner.rotation);

            model = Instantiate(visual.Model, visual.Model.transform.position, visual.Model.transform.rotation, transform).transform;
            model.gameObject.SetActive(true);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.enabled = true;   // oyuncunun kendisi o an gizlenmiş olabilir
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);

            var anim = model.GetComponent<Animator>();
            if (anim != null && anim.isHuman)
            {
                Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
                hips = B(HumanBodyBones.Hips); chest = B(HumanBodyBones.Chest) ?? B(HumanBodyBones.Spine); head = B(HumanBodyBones.Head);
                // yönler beden uzayında (x sağ, y baş, z ön): dizler çözülürken ve yerde yatarken
                limbs[0] = new Limb { bone = B(HumanBodyBones.RightUpperLeg), tip = B(HumanBodyBones.RightLowerLeg), buckle = new Vector3(0.12f, -1f, 0.75f), rest = new Vector3(0.2f, -1f, 0.04f) };
                limbs[1] = new Limb { bone = B(HumanBodyBones.RightLowerLeg), tip = B(HumanBodyBones.RightFoot), buckle = new Vector3(0.05f, -1f, -0.8f), rest = new Vector3(0.12f, -1f, 0f) };
                limbs[2] = new Limb { bone = B(HumanBodyBones.LeftUpperLeg), tip = B(HumanBodyBones.LeftLowerLeg), buckle = new Vector3(-0.2f, -1f, 0.6f), rest = new Vector3(-0.62f, -1f, 0.1f) };
                limbs[3] = new Limb { bone = B(HumanBodyBones.LeftLowerLeg), tip = B(HumanBodyBones.LeftFoot), buckle = new Vector3(-0.05f, -1f, -0.7f), rest = new Vector3(0.45f, -1f, 0f) };
                limbs[4] = new Limb { bone = B(HumanBodyBones.RightUpperArm), tip = B(HumanBodyBones.RightLowerArm), buckle = new Vector3(0.9f, -0.1f, 0.55f), rest = new Vector3(1f, 0.15f, 0f) };
                limbs[5] = new Limb { bone = B(HumanBodyBones.RightLowerArm), tip = B(HumanBodyBones.RightHand), buckle = new Vector3(0.5f, 0.6f, 0.6f), rest = new Vector3(0.55f, 0.85f, 0f) };
                limbs[6] = new Limb { bone = B(HumanBodyBones.LeftUpperArm), tip = B(HumanBodyBones.LeftLowerArm), buckle = new Vector3(-0.9f, 0.2f, 0.4f), rest = new Vector3(-1f, -0.45f, 0f) };
                limbs[7] = new Limb { bone = B(HumanBodyBones.LeftLowerArm), tip = B(HumanBodyBones.LeftHand), buckle = new Vector3(-0.5f, 0.5f, 0.7f), rest = new Vector3(-0.75f, -0.65f, 0f) };
                touch = new[] { hips, chest, head, B(HumanBodyBones.RightHand), B(HumanBodyBones.LeftHand), B(HumanBodyBones.RightFoot), B(HumanBodyBones.LeftFoot) };
                touchRadius = new[] { 0.15f, 0.16f, 0.17f, 0.04f, 0.04f, 0.07f, 0.07f };
            }
            if (anim != null) { anim.enabled = false; Destroy(anim); }
            all = model.GetComponentsInChildren<Transform>(true);
            basePose = new Quaternion[all.Length];
            for (int i = 0; i < all.Length; i++) basePose[i] = all[i].localRotation;

            // temas gölgesi: beden yattıkça altında uzar (ayak altındakinin kopyası)
            Transform blob = owner.Find("TemasGolgesi");
            if (blob != null)
            {
                shadow = Instantiate(blob.gameObject).transform;
                shadow.name = "BedenGolgesi";
                shadow.GetComponent<Renderer>().enabled = true;
                shadowY = blob.position.y;
                shadowSize = blob.localScale;
            }

            push = Vector3.ProjectOnPlane(push, Vector3.up);
            FallDirection = ClearDirection(push.sqrMagnitude > 0.01f ? push.normalized : -owner.forward);
            front = Vector3.Dot(FallDirection, owner.forward) > 0.1f;
            yawFrom = owner.rotation;
            yawTo = Quaternion.LookRotation(front ? FallDirection : -FallDirection, Vector3.up);
        }

        /// <summary>Bedenin duvara ya da tezgâha girmeden yatabileceği, istenene en yakın yön.</summary>
        Vector3 ClearDirection(Vector3 want)
        {
            Vector3 best = want;
            float bestRoom = -1f;
            foreach (float a in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 130f, -130f, 180f })
            {
                Vector3 d = Quaternion.AngleAxis(a, Vector3.up) * want;
                float room = BodyLength + 0.2f;
                foreach (var h in Physics.SphereCastAll(ground + Vector3.up * 0.45f, 0.25f, d, room, ~0, QueryTriggerInteraction.Ignore))
                    if (h.distance > 0f && h.collider.GetComponentInParent<PlayerIdentity>() == null && h.collider.GetComponentInParent<NpcAgent>() == null && h.collider.GetComponentInParent<CartGuard>() == null)
                        room = Mathf.Min(room, h.distance);
                if (room > BodyLength) return d;
                if (room > bestRoom) { bestRoom = room; best = d; }
            }
            return best;
        }

        void OnDestroy() { if (shadow != null) Destroy(shadow.gameObject); }

        void LateUpdate()
        {
            float t = Time.time - startedAt;
            if (t > life + SinkTime || model == null) { Destroy(gameObject); return; }

            // devrilme: yavaş başlar, yere hızla çarpar, hafif seker
            float fall = Mathf.Clamp01((t - 0.12f) / (ImpactTime - 0.12f));
            float tilt = 90f * fall * fall * (0.35f + 0.65f * fall);
            float after = t - ImpactTime;
            if (after > 0f) tilt = 90f - 7f * Mathf.Abs(Mathf.Sin(after * 13f)) * Mathf.Exp(-after * 9f);
            float buckle = Mathf.SmoothStep(0f, 1f, t / BuckleTime) * (1f - Mathf.SmoothStep(0f, 1f, (t - BuckleTime) / (ImpactTime - BuckleTime)));
            float rest = Mathf.SmoothStep(0f, 1f, (t - 0.25f) / (ImpactTime + 0.12f - 0.25f));

            Quaternion yaw = Quaternion.Slerp(yawFrom, yawTo, Mathf.SmoothStep(0f, 1f, t / 0.5f));
            transform.rotation = yaw * Quaternion.AngleAxis(front ? tilt : -tilt, Vector3.right);

            for (int i = 0; i < all.Length; i++) if (all[i] != null && all[i] != model) all[i].localRotation = basePose[i];
            if (hips != null)
            {
                Quaternion body = transform.rotation;
                // gövde önce sarsılıp öne kapanır, sonra gevşer; baş yana düşer
                if (chest != null) chest.rotation = Quaternion.AngleAxis((front ? 14f : 26f) * buckle, body * Vector3.right) * chest.rotation;
                for (int i = 0; i < limbs.Length; i++)
                {
                    Limb l = limbs[i];
                    if (l.bone == null || l.tip == null) continue;
                    Vector3 now = (l.tip.position - l.bone.position).normalized;
                    Vector3 goal = Vector3.Slerp(now, body * l.buckle.normalized, buckle);
                    Vector3 lie = l.rest;
                    lie.z += (i >= 4 ? 0.22f : 0.13f) * (front ? 1f : -1f);   // omuz ve kalça yerden yüksek: kol ve bacak zemine insin
                    goal = Vector3.Slerp(goal, body * lie.normalized, rest);
                    l.bone.rotation = Quaternion.FromToRotation(now, goal) * l.bone.rotation;
                }
                if (head != null) head.rotation = Quaternion.AngleAxis((front ? 62f : 38f) * rest, body * Vector3.up) * head.rotation;
            }

            // en alçak nokta zeminde olsun
            transform.position = ground;
            float lowest = float.MaxValue;
            if (touch != null)
                for (int i = 0; i < touch.Length; i++)
                {
                    if (touch[i] == null) continue;
                    Vector3 p = touch[i].position;
                    if (touch[i] == head) p += transform.up * 0.12f;
                    lowest = Mathf.Min(lowest, p.y - touchRadius[i]);
                }
            float lift = lowest < float.MaxValue ? ground.y - lowest : 0.15f * fall;
            if (t > life) lift -= 0.55f * Mathf.SmoothStep(0f, 1f, (t - life) / SinkTime);
            transform.position = ground + Vector3.up * lift;

            if (shadow != null)
            {
                float lying = Mathf.Sin(tilt * Mathf.Deg2Rad), gone = t > life ? 1f - Mathf.SmoothStep(0f, 1f, (t - life) / SinkTime) : 1f;
                Vector3 mid = ground + FallDirection * (0.85f * lying);
                shadow.SetPositionAndRotation(new Vector3(mid.x, shadowY, mid.z), Quaternion.LookRotation(FallDirection, Vector3.up));
                shadow.localScale = new Vector3(Mathf.Lerp(shadowSize.x, 1.15f, lying), 1f, Mathf.Lerp(shadowSize.z, 2.5f, lying)) * Mathf.Max(0.01f, gone);
            }

            if (!landed && t >= ImpactTime)
            {
                landed = true;
                Sfx.Play3D(Sfx.Dusme, transform.position, 0.8f, 16f);
            }
        }
    }
}
