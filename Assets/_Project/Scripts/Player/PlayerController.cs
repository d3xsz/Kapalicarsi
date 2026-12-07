using UnityEngine;
using UnityEngine.InputSystem;

namespace GrandBazaar
{
    /// <summary>
    /// Üçüncü şahıs oyuncu hareketi. Yürüme hızı NPC ile aynıdır (taklit için).
    /// Koşmak mümkündür ama NPC'ler koşmadığı için oyuncuyu ele verir.
    /// Ağda sadece bu makinedeki oyuncunun karakteri girdiye tepki verir; konum NetworkTransform
    /// (sahip yetkili) ile diğerlerine aktarılır.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;

        [Header("Hareket (yürüme NPC ile aynı olmalı)")]
        [SerializeField] float walkSpeed = 1.4f;
        [SerializeField] float runSpeed = 3.6f;
        [SerializeField] float turnSpeed = 720f;
        [SerializeField] float gravity = -20f;
        // Zıplama: Boşluk, "Running Jump" animasyonuyla (kapsül yükselmez)
        float nextJump, jumpEnds;
        [SerializeField] Transform cameraTransform;

        CharacterController cc;
        PlayerIdentity identity;
        InputAction move;
        InputAction sprint;
        InputAction jump;
        float verticalSpeed;

        public TeamId Team => identity != null ? identity.Team : TeamId.A;
        public PlayerIdentity Identity => identity;
        public bool IsLocal => identity != null && identity.IsLocal;
        public bool IsRunning { get; private set; }
        public InputActionAsset Actions => actions;
        /// <summary>Hareket kapalı (ör. arama başında bölge seçerken).</summary>
        public bool Frozen { get; set; }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            identity = GetComponent<PlayerIdentity>();
            InputActionMap map = actions.FindActionMap("Player", true);
            move = map.FindAction("Move", true);
            sprint = map.FindAction("Sprint", true);
            jump = map.FindAction("Jump", false);
            // Not: girdi haritası ortak bir varlık; diğer oyuncuların kopyaları onu kapatmamalı.
            map.Enable();
        }

        void Update()
        {
            if (!IsLocal) return;

            Vector2 input = move.ReadValue<Vector2>();
            Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            Vector3 forward = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 dir = forward * input.y + right * input.x;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            bool canAct = !(Cursor.lockState != CursorLockMode.Locked || Frozen || (identity != null && identity.IsDead));
            if (!canAct) dir = Vector3.zero;   // ölüyken de   // menü açıkken / bölge seçerken yürüme

            bool jumping = Time.time < jumpEnds;
            IsRunning = sprint.IsPressed() && dir.sqrMagnitude > 0.01f && !jumping;   // zıplarken koşu yok (Hodaart: yerinde zıplama)
            float speed = IsRunning ? runSpeed : walkSpeed;

            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
            }

            verticalSpeed = cc.isGrounded ? -2f : verticalSpeed + gravity * Time.deltaTime;
            // zıplama (Boşluk): Hodaart Jump animasyonu kendi içinde yükseliyor; kapsülü ayrıca kaldırmak iki kat
            // yükseklik ve bozuk görüntü veriyordu. Animasyon herkese ağ olayıyla gider.
            // Boşluk: her durumda "Running Jump" animasyonu (ayakta, yürürken, koşarken)
            if (canAct && cc.isGrounded && jump != null && jump.WasPressedThisFrame() && Time.time >= nextJump && identity != null)
            {
                nextJump = Time.time + 0.95f;
                identity.LocalJump();
            }
            cc.Move((dir * speed + Vector3.up * verticalSpeed) * Time.deltaTime);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = true;
            verticalSpeed = 0f;
        }
    }
}
