using UnityEngine;
using UnityEngine.InputSystem;

namespace GrandBazaar
{
    /// <summary>Omuz üstü üçüncü şahıs kamera. Fare ile döner, duvara çarpınca yaklaşır.</summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] InputActionAsset actions;
        [SerializeField] float distance = 4f;
        [SerializeField] float height = 1.6f;
        [SerializeField] float shoulderOffset = 0.5f;
        [SerializeField] float sensitivity = 0.12f;
        [SerializeField] Vector2 pitchLimits = new Vector2(-30f, 60f);
        [SerializeField] LayerMask collisionMask = ~0;
        [SerializeField] bool lockCursor = true;

        [Header("Nişan (revolver)")]
        [SerializeField] float aimDistance = 2.2f;
        [SerializeField] float aimShoulderOffset = 0.7f;
        [SerializeField] float aimSensitivityScale = 0.6f;

        float yaw;
        float pitch = 15f;
        // atış tepmesi: bakış hızla yukarı kalkar, yumuşakça geri iner (yaw'a hafif rastgele sapma)
        static float kickPitch, kickYaw;

        /// <summary>Atış tepmesi (derece).</summary>
        public static void Kick(float degrees)
        {
            kickPitch += degrees;
            kickYaw += Random.Range(-0.35f, 0.35f) * degrees;
        }
        float currentDistance;
        float currentShoulder;
        InputAction look;
        Revolver gun;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        void Awake()
        {
            look = actions.FindActionMap("Player", true).FindAction("Look", true);
        }

        // İmleç kilidini NetSession yönetir (menü/lobide serbest, maçta kilitli).
        // lockCursor sadece NetSession olmayan test sahneleri içindir.
        void OnEnable()
        {
            if (!lockCursor || FindAnyObjectByType<NetSession>() != null) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>Kamerayı hedefin arkasına alır (ör. ışınlandıktan sonra).</summary>
        public void SnapBehindTarget()
        {
            if (target != null) yaw = target.eulerAngles.y;
        }

        // ölüm: kamera bedenin üstüne yükselir, çevresinde yavaşça döner (fare çalışmaz)
        static DeathBody deathBody;
        static float deathAt;
        bool inDeath;
        float deathTurn;            // açık yöne dönmek için toplam açı
        const float DeathPitch = 44f, DeathDistance = 4.2f;
        static readonly RaycastHit[] hits = new RaycastHit[32];
        PlayerIdentity identity;

        /// <summary>Bu makinedeki oyuncu öldü: kamera bedenini izler, yeniden doğunca normale döner.</summary>
        public static void BeginDeath(DeathBody body) { deathBody = body; deathAt = Time.time; }

        /// <summary>Ölüyken kamerayı yönetir; canlıyken false.</summary>
        bool DeathView()
        {
            if (identity == null || identity.transform != target) identity = target.GetComponent<PlayerIdentity>();
            bool dead = identity != null && identity.IsDead && deathBody != null;
            if (!dead)
            {
                if (inDeath) { pitch = 15f; kickPitch = kickYaw = 0f; currentDistance = 0f; SnapBehindTarget(); }   // yeni yerde, sırtından başla
                inDeath = false;
                return false;
            }
            float t = Time.time - deathAt, rise = Mathf.SmoothStep(0f, 1f, t / 2.4f);
            Vector3 feet = deathBody.transform.position;
            Vector3 over = new Vector3(feet.x, target.position.y, feet.z) + deathBody.FallDirection * 0.85f + Vector3.up * 0.75f;
            if (!inDeath)
            {
                // bedeni uzaktan görebileceği, şimdiki bakışa en yakın yön
                inDeath = true;
                float bestRoom = -1f;
                foreach (float a in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 125f, -125f, 160f, -160f })
                {
                    float room = Mathf.Min(Room(over, Quaternion.Euler(DeathPitch, yaw + a, 0f) * Vector3.back, DeathDistance, true),
                                           Room(over, Quaternion.Euler(DeathPitch, yaw + a + 22f, 0f) * Vector3.back, DeathDistance, true));
                    if (room <= bestRoom + 0.3f) continue;
                    bestRoom = room;
                    deathTurn = a;
                    if (room >= DeathDistance - 0.1f) break;
                }
            }
            float turn = yaw + deathTurn * rise + 5f * Mathf.Max(0f, t - 0.6f);
            // darbe sarsıntısı: vurulunca ve beden yere çarpınca
            float shake = Mathf.Exp(-t * 7f) * 2.2f + (t > DeathBody.ImpactTime ? Mathf.Exp(-(t - DeathBody.ImpactTime) * 9f) * 1.1f : 0f);
            Vector3 pivot = Vector3.Lerp(target.position + Vector3.up * height, over, rise);
            Quaternion look = Quaternion.Euler(Mathf.LerpAngle(pitch, DeathPitch, rise) + Mathf.Sin(t * 47f) * shake, turn + Mathf.Sin(t * 39f) * shake * 0.6f, Mathf.Sin(t * 31f) * shake);
            Place(pivot, look, Mathf.Lerp(currentShoulder, 0f, rise), Mathf.Lerp(currentDistance, DeathDistance, rise), true);
            return true;
        }

        void LateUpdate()
        {
            if (target == null || DeathView()) return;
            if (gun == null || gun.transform != target) gun = target.GetComponent<Revolver>();
            bool aiming = gun != null && gun.IsAiming;
            if (currentDistance <= 0f) { currentDistance = distance; currentShoulder = shoulderOffset; }
            float k = 1f - Mathf.Exp(-12f * Time.deltaTime);
            currentDistance = Mathf.Lerp(currentDistance, aiming ? aimDistance : distance, k);
            currentShoulder = Mathf.Lerp(currentShoulder, aiming ? aimShoulderOffset : shoulderOffset, k);

            Vector2 delta = Cursor.lockState == CursorLockMode.Locked ? look.ReadValue<Vector2>() : Vector2.zero;
            float sens = sensitivity * GameSettings.MouseSensitivity * (aiming ? aimSensitivityScale : 1f);
            yaw += delta.x * sens;
            pitch = Mathf.Clamp(pitch - delta.y * sens, pitchLimits.x, pitchLimits.y);

            // tepme: kalıcı olarak bakışı da biraz kaldırır (gerçek geri tepme), görüntü sarsıntısı söner
            float kp = kickPitch * (1f - Mathf.Exp(-22f * Time.deltaTime));
            float ky = kickYaw * (1f - Mathf.Exp(-22f * Time.deltaTime));
            kickPitch -= kp; kickYaw -= ky;
            pitch = Mathf.Clamp(pitch - kp * 0.35f, pitchLimits.x, pitchLimits.y);
            yaw += ky * 0.35f;
            Quaternion rot = Quaternion.Euler(pitch - kickPitch * 0.65f, yaw + kickYaw * 0.65f, 0f);
            Vector3 pivot = target.position + Vector3.up * height;
            Place(pivot, rot, currentShoulder, currentDistance, false);
        }

        /// <summary>Kameranın verilen yönde engele takılmadan gidebileceği mesafe (ölüm görüntüsünde insanlar engel sayılmaz).</summary>
        float Room(Vector3 from, Vector3 dir, float max, bool ignorePeople)
        {
            if (!ignorePeople)
                return Physics.SphereCast(from, 0.2f, dir, out RaycastHit hit, max, collisionMask, QueryTriggerInteraction.Ignore) ? Mathf.Max(0.3f, hit.distance - 0.1f) : max;
            float room = max;
            int n = Physics.SphereCastNonAlloc(from, 0.2f, dir, hits, max, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].distance > 0f && hits[i].collider.GetComponentInParent<PlayerIdentity>() == null && hits[i].collider.GetComponentInParent<NpcAgent>() == null)
                    room = Mathf.Min(room, Mathf.Max(0.3f, hits[i].distance - 0.1f));
            return room;
        }

        void Place(Vector3 pivot, Quaternion rot, float shoulder, float back, bool ignorePeople)
        {
            Vector3 desired = pivot + rot * new Vector3(shoulder, 0f, -back);

            // Pivot oyuncunun kapsülünün içinde olduğu için kendi çarpıştırıcısına takılmaz.
            Vector3 dir = desired - pivot;
            float dist = dir.magnitude;
            if (dist > 0.001f) desired = pivot + dir / dist * Room(pivot, dir / dist, dist, ignorePeople);

            transform.SetPositionAndRotation(desired, rot);
        }
    }
}
