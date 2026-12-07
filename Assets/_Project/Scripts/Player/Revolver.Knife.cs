using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GrandBazaar
{
    /// <summary>
    /// Bıçak: F ile ele alınır / bırakılır, eldeyken sol tık yakındakine saplar. Elde durduğu sürece herkes görür.
    /// Sessizdir: kırmızı daire yanmaz, sadece yakındaki NPC'ler kaçışır. Çelik yelek kurşun içindir, bıçağı durdurmaz.
    /// Hedefi sahibi seçer (önündeki en yakın kişi), host mesafeyi doğrular ve sonucu uygular. Duruş: CharacterVisual.
    /// </summary>
    public partial class Revolver
    {
        // Öneri değerler
        const float KnifeRange = 1.9f;        // iki kişinin merkezleri arası (m)
        const float KnifeAngle = 55f;         // baktığı yönün iki yanı (derece)
        const float KnifeCooldown = 0.8f;
        const float KnifeHitDelay = 0.14f;    // savuruşun hedefe ulaşması (sn)
        const float KnifePanic = 5f;          // yanlış kişide kaçışan NPC'lerin uzaklığı (m)
        public const float StabSeconds = 0.42f;

        readonly NetworkVariable<bool> knifeOut = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        static readonly Collider[] knifeHits = new Collider[32];
        static readonly RaycastHit[] knifeRay = new RaycastHit[16];
        float stabAt = -10f, nextStab, serverNextStab;
        bool stabPending;
        Transform knifeVisual;

        /// <summary>Bıçak elde mi? (herkes görür)</summary>
        public bool KnifeOut => knifeOut.Value;
        /// <summary>Son savuruştan bu yana geçen süre (duruş için).</summary>
        public float SinceStab => Time.time - stabAt;
        public Transform KnifeVisual => knifeVisual;
        /// <summary>Bu makinedeki oyuncu: bıçağın yetiştiği biri var mı? (nişan noktası; kim olduğunu söylemez)</summary>
        public bool KnifeTargetInReach { get; private set; }
        /// <summary>Test: bıçağı tuşsuz eline alır.</summary>
        public void DebugKnife(bool on) { if (IsOwner) knifeOut.Value = on; }

        void UpdateKnifeVisual()
        {
            if (knifeVisual == null)
            {
                if (!KnifeOut) return;
                var prefab = Resources.Load<GameObject>("Model/Bicak");
                if (prefab == null) return;
                knifeVisual = Instantiate(prefab, transform).transform;
                knifeVisual.name = "Bicak";
                knifeVisual.gameObject.SetActive(false);
            }
            bool show = KnifeOut && !IsAiming;
            if (knifeVisual.gameObject.activeSelf == show) return;
            knifeVisual.gameObject.SetActive(show);
            if (show && IsOwner) Sfx.Play2D("BicakCek", 0.55f);   // sadece kendisi duyar: yeri sesten belli olmasın
        }

        /// <summary>Bu makinedeki oyuncu: F ve sol tık.</summary>
        void UpdateKnifeInput(bool canUse, bool aim)
        {
            var id = GetComponent<PlayerIdentity>();
            bool dead = id != null && id.IsDead;
            bool want = knifeOut.Value;
            if (canUse && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame && !LocalMatchFlow.IsChoosingZone) want = !want;
            GameManager gm = GameManager.Instance;
            if (dead || aim || gm == null || gm.Phase != GamePhase.Search) want = false;   // nişan alınca tabancaya geçer
            if (knifeOut.Value != want) knifeOut.Value = want;
            if (!want) { KnifeTargetInReach = false; stabPending = false; return; }

            if (canUse && attack.WasPressedThisFrame()) TryStab();
            // savururken gövde kameranın baktığı yöne döner
            if (SinceStab < StabSeconds) FaceCamera();
            if (stabPending)
            {
                if (SinceStab < KnifeHitDelay) return;
                stabPending = false;
                ulong target = FindStabTarget(transform.forward, out int guard);
                StabHitRpc(target, guard);
            }
            else if (Time.frameCount % 4 == 0)
            {
                Camera cam = Camera.main;
                Vector3 f = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : transform.forward;
                KnifeTargetInReach = FindStabTarget(f, out int g) != 0 || g >= 0;
            }
        }

        void FaceCamera()
        {
            if (Camera.main == null) return;
            Vector3 f = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up);
            if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(f, Vector3.up);
        }

        /// <summary>Bu makinedeki oyuncu: bıçağı savurur.</summary>
        public bool TryStab()
        {
            if (!player.IsLocal || !KnifeOut || Time.time < nextStab) return false;
            nextStab = Time.time + KnifeCooldown;
            stabAt = Time.time;
            stabPending = true;
            FaceCamera();
            Sfx.Play2D("BicakSavur", 0.7f, Random.Range(0.95f, 1.08f));
            StabSwingRpc();
            return true;
        }

        [Rpc(SendTo.NotMe)]
        void StabSwingRpc()
        {
            stabAt = Time.time;
            Sfx.Play3D("BicakSavur", transform.position + Vector3.up * 1.2f, 0.6f, 9f, Random.Range(0.95f, 1.08f));
        }

        /// <summary>Verilen yönde, bıçağın yetiştiği en yakın kişi. 0: yok; güvenlikse guard ≥ 0.</summary>
        ulong FindStabTarget(Vector3 forward, out int guard)
        {
            guard = -1;
            ulong best = 0;
            float bestScore = float.MaxValue;
            Vector3 chest = transform.position + Vector3.up * 1.1f;
            int n = Physics.OverlapSphereNonAlloc(chest, KnifeRange + 0.4f, knifeHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = knifeHits[i];
                if (c.transform.IsChildOf(transform)) continue;
                CartGuard g = c.GetComponentInParent<CartGuard>();
                NetworkObject no = g == null ? c.GetComponentInParent<NetworkObject>() : null;
                if (g == null)
                {
                    if (no == null) continue;
                    PlayerIdentity p = no.GetComponent<PlayerIdentity>();
                    if (p != null ? p.IsDead : no.GetComponent<NpcAgent>() == null) continue;
                }
                Vector3 at = g != null ? c.bounds.center : no.transform.position;
                Vector3 to = at - transform.position;
                to.y = 0f;
                float dist = to.magnitude, angle = dist > 0.05f ? Vector3.Angle(forward, to) : 0f;
                if (dist > KnifeRange || angle > KnifeAngle) continue;
                float score = dist + angle / 45f;
                if (score >= bestScore || Blocked(chest, new Vector3(at.x, chest.y, at.z))) continue;
                bestScore = score;
                best = no != null ? no.NetworkObjectId : 0;
                guard = g != null ? g.index : -1;
            }
            return best;
        }

        /// <summary>Arada duvar, kepenk var mı? (insanlar kapatmaz)</summary>
        static bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            int n = Physics.RaycastNonAlloc(from, d.normalized, knifeRay, d.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = knifeRay[i].collider;
                if (c.GetComponentInParent<PlayerIdentity>() == null && c.GetComponentInParent<NpcAgent>() == null && c.GetComponentInParent<CartGuard>() == null) return true;
            }
            return false;
        }

        [Rpc(SendTo.Server)]
        void StabHitRpc(ulong targetId, int guard)
        {
            GameManager gm = GameManager.Instance;
            PlayerIdentity me = GetComponent<PlayerIdentity>();
            if (gm == null || gm.Phase != GamePhase.Search || me == null || me.IsDead || Time.time < serverNextStab - 0.1f) return;
            serverNextStab = Time.time + KnifeCooldown;
            if (targetId == 0 && guard < 0) return;   // boşa savurdu

            string message;
            if (guard >= 0)
            {
                MoneyCart cart = MoneyCart.Instance;
                if (cart == null || guard > 1) return;
                cart.GuardPose(guard, gm.CartDistanceNow, out Vector3 at, out _);
                if (Vector3.Distance(transform.position, at) > KnifeRange + 1.5f || !gm.ServerShootGuard(guard, me)) return;
                message = gm.CartGuardAlive(guard) ? "Güvenlik yaralandı! Bir darbe daha."
                    : gm.Cart == GameManager.CartPhase.Stopped ? "Güvenlik düştü! Araba durdu, git soy." : "Güvenlik düştü! Bir tane kaldı.";
            }
            else
            {
                if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(targetId, out NetworkObject target)) return;
                if (Vector3.Distance(transform.position, target.transform.position) > KnifeRange + 1.5f) return;
                message = ServerResolveStab(me, target);
                if (message == null) return;
            }
            ShotResultRpc(message);
            StabFxRpc(message.StartsWith("Doğru") ? 2 : 1);
        }

        string ServerResolveStab(PlayerIdentity me, NetworkObject target)
        {
            PlayerIdentity victim = target.GetComponent<PlayerIdentity>();
            NpcAgent npc = target.GetComponent<NpcAgent>();
            if (victim != null && victim.IsDead) return null;
            if (victim != null && victim.Team != me.Team)
            {
                Telemetry.Event("stab", me, transform.position, $"result=correct;victim={victim.NetworkObjectId}");
                ServerScoreKill(me, victim, true);
                return $"Doğru kişi! Rakip bıçaklandı, +{ScoreBoard.HitPoints}";
            }
            if (victim == null && npc == null) return null;
            Telemetry.Event("stab", me, transform.position, $"result={(victim != null ? "wrong_teammate" : "wrong_npc")}");
            Scare(transform.position, victim == null ? npc : null, KnifePanic, me.transform.position);
            GameManager.Instance.ReportWrongHit(me.Team);
            return $"Yanlış kişi! {ScoreBoard.WrongHitPoints} puan.";
        }

        [Rpc(SendTo.ClientsAndHost)]
        void StabFxRpc(int result)
        {
            if (IsOwner)
            {
                Sfx.Play2D("BicakIsabet", 0.8f);
                LocalShotResult?.Invoke(result);
            }
            else Sfx.Play3D("BicakIsabet", transform.position + transform.forward + Vector3.up, 0.8f, 14f);
        }
    }
}
