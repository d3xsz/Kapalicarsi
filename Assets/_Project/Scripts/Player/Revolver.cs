using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GrandBazaar
{
    /// <summary>
    /// 6 mermili revolver. Sağ tık basılıyken nişan alınır (silah herkese görünür, kamera yaklaşır;
    /// bu da ele verir), sol tık ateş eder.
    /// Ağda: atıcı kendi ekranında ışın atar, isabet ettiği nesneyi host'a bildirir; host mermi, menzil
    /// ve sonucu belirler:
    /// - Rakip oyuncu: doğru vuruş, +5 puan, vurulan rastgele yerde yeniden doğar (çelik yelek ilk kurşunu durdurur).
    /// - NPC (ya da takım arkadaşı): yanlış vuruş, -2 puan. NPC düşer, yakındaki NPC'ler bağırır ve uzaklaşır,
    ///   haritada kırmızı daire yanar.
    /// - Para arabasının güvenliği: puan yok, iki can; ikisi de vurulunca araba durur. Gürültüsü yanlış atışla aynı.
    /// Mermi bitince sadece arama ve bilgi verme kalır.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public partial class Revolver : NetworkBehaviour
    {
        [Tooltip("Başlangıç mermisi ve taşınabilecek en fazla mermi (sehpa ve satıcı bunu aşamaz).")]
        [SerializeField] int maxAmmo = 6;
        [Tooltip("Öneri: yeniden doğunca mermi dolmaz.")]
        [SerializeField] bool refillOnRespawn;
        [SerializeField] float range = 50f;
        [SerializeField] float fireCooldown = 0.6f;
        [SerializeField] float panicRadius = 12f;
        [SerializeField] GameObject gunVisual;
        [SerializeField] float messageSeconds = 3f;

        readonly NetworkVariable<int> ammo = new NetworkVariable<int>(6);
        readonly NetworkVariable<bool> aiming = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        PlayerController player;
        InputAction attack;
        float nextFireTime;
        float serverNextFireTime;
        float messageUntil;

        public int Ammo => ammo.Value;
        public int MaxAmmo => maxAmmo;

        /// <summary>Bu makinedeki oyuncunun atışının sonucu (0 ıska, 1 yanlış kişi, 2 doğru kişi): isabet işareti ve ses için.</summary>
        public static event System.Action<int> LocalShotResult;
        /// <summary>Bu makinedeki oyuncu ateş etti (kamera tepmesi, arayüz).</summary>
        public static event System.Action LocalFired;

        /// <summary>Host: mermi ekler (kutudan). Eklenen adet.</summary>
        public int ServerAddAmmo(int count)
        {
            if (!IsServer) return 0;
            int add = Mathf.Clamp(maxAmmo - ammo.Value, 0, count);
            ammo.Value += add;
            return add;
        }
        public bool IsAiming => aiming.Value;
        /// <summary>Eldeki silah modeli (para arabası güvenlikleri de aynısını taşır).</summary>
        public GameObject GunVisual => gunVisual;
        /// <summary>Test: sahibinde nişanı zorla açar (autotest).</summary>
        public bool DebugForceAim { get; set; }
        public string Message { get; private set; }

        void Awake()
        {
            player = GetComponent<PlayerController>();
            attack = player.Actions.FindActionMap("Player", true).FindAction("Attack", true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                ammo.Value = maxAmmo;
                if (GameManager.Instance != null) GameManager.Instance.PhaseChanged += ServerOnPhaseChanged;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (GameManager.Instance != null) GameManager.Instance.PhaseChanged -= ServerOnPhaseChanged;
        }

        void ServerOnPhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Hide) ammo.Value = maxAmmo;   // yeni maç
        }

        public void ServerOnRespawned()
        {
            if (IsServer && refillOnRespawn) ammo.Value = maxAmmo;
        }

        void Update()
        {
            if (gunVisual != null && gunVisual.activeSelf != IsAiming) gunVisual.SetActive(IsAiming);
            UpdateKnifeVisual();
            if (Message != null && Time.time > messageUntil) Message = null;
            if (!player.IsLocal) return;

            GameManager gm = GameManager.Instance;
            bool canUse = gm != null && gm.Phase == GamePhase.Search && Cursor.lockState == CursorLockMode.Locked;
            Mouse mouse = Mouse.current;
            bool aim = (canUse && mouse != null && mouse.rightButton.isPressed) || (DebugForceAim && gm != null && gm.Phase == GamePhase.Search);
            if (aiming.Value != aim) aiming.Value = aim;

            // Nişan alırken gövde kameranın baktığı yöne döner.
            if (aim && Camera.main != null)
            {
                Vector3 f = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up);
                if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(f, Vector3.up);
            }

            if (aim && attack.WasPressedThisFrame()) TryFire();
            UpdateKnifeInput(canUse, aim);
        }

        /// <summary>Bu makinedeki oyuncu: ekranın ortasından ateş eder.</summary>
        public bool TryFire()
        {
            var selfId = GetComponent<PlayerIdentity>();
            if (selfId != null && selfId.IsDead) return false;
            if (!player.IsLocal || Time.time < nextFireTime) return false;
            if (Ammo <= 0)
            {
                Show("Mermi bitti. Sokaklarda mermi sehpası ara (üstünde altın mermi döner).");
                Sfx.Play2D(Sfx.BosTetik, 0.8f);
                nextFireTime = Time.time + 0.25f;
                return false;
            }
            Camera cam = Camera.main;
            if (cam == null) return false;

            nextFireTime = Time.time + fireCooldown;
            FireRay(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)));
            return true;
        }

        /// <summary>Işını atar ve sonucu host'a bildirir. Test için doğrudan da çağrılabilir.</summary>
        public void FireRay(Ray ray)
        {
            RaycastHit[] hits = Physics.RaycastAll(ray, range, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            Vector3 muzzle = MuzzlePoint();
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue;   // kendimiz
                CartGuard guard = hit.collider.GetComponentInParent<CartGuard>();
                if (guard != null)
                {
                    LocalShotFx(muzzle, hit.point, false);
                    FireRpc(0, false, hit.point, guard.index);
                    return;
                }
                NetworkObject target = hit.collider.GetComponentInParent<NetworkObject>();
                bool isCharacter = target != null &&
                                   (target.GetComponent<PlayerIdentity>() != null || target.GetComponent<NpcAgent>() != null);
                LocalShotFx(muzzle, hit.point, !isCharacter);
                FireRpc(isCharacter ? target.NetworkObjectId : 0, isCharacter, hit.point);
                return;
            }
            LocalShotFx(muzzle, ray.origin + ray.direction * range, false);
            FireRpc(0, false, ray.origin + ray.direction * range);
        }

        /// <summary>Namlu ucu: elde silah varsa onun önü, yoksa omuz hizası.</summary>
        Vector3 MuzzlePoint()
        {
            if (gunVisual != null && gunVisual.activeInHierarchy) return gunVisual.transform.position + gunVisual.transform.forward * 0.22f;
            return transform.position + Vector3.up * 1.35f + transform.forward * 0.5f;
        }

        /// <summary>Atıcının kendi ekranında hemen: ses, alev, iz, tepme (sunucuyu beklemeden).</summary>
        void LocalShotFx(Vector3 muzzle, Vector3 end, bool impact)
        {
            Sfx.Play2D(Sfx.Silah, 0.9f, Random.Range(0.95f, 1.05f));
            ShotFx.Spawn(muzzle, end, impact);
            ThirdPersonCamera.Kick(2.6f);
            LocalFired?.Invoke();
        }

        [Rpc(SendTo.Server)]
        void FireRpc(ulong targetId, bool hasTarget, Vector3 point, int guard = -1)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Phase != GamePhase.Search) return;
            if (Time.time < serverNextFireTime - 0.1f || ammo.Value <= 0) return;
            serverNextFireTime = Time.time + fireCooldown;
            ammo.Value--;

            NetworkObject target = null;
            if (hasTarget) NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(targetId, out target);
            if (target != null && Vector3.Distance(transform.position, target.transform.position) > range + 5f) target = null;

            string message = guard >= 0 ? ServerResolveGuard(guard, point) : ServerResolve(target, point);
            ShotResultRpc(message);
            int result = message == null ? 0 : message.StartsWith("Doğru") ? 2 : message.StartsWith("Iska") ? 0 : 1;
            Vector3 muzzle = transform.position + Vector3.up * 1.35f + transform.forward * 0.5f;
            ShotFxRpc(muzzle, point, result);
        }

        /// <summary>Herkes: silah sesi (3B), alev ve mermi izi. Atıcı kendi efektini zaten gördü; ona sadece isabet sonucu.</summary>
        [Rpc(SendTo.ClientsAndHost)]
        void ShotFxRpc(Vector3 muzzle, Vector3 end, int result)
        {
            if (IsOwner)
            {
                LocalShotResult?.Invoke(result);
                return;
            }
            if (gunVisual != null && gunVisual.activeInHierarchy) muzzle = MuzzlePoint();
            Sfx.Play3D(Sfx.Silah, muzzle, 1f, 60f, Random.Range(0.95f, 1.05f));
            ShotFx.Spawn(muzzle, end, result == 0);
        }

        string ServerResolveGuard(int guard, Vector3 point)
        {
            MoneyCart cart = MoneyCart.Instance;
            GameManager gm = GameManager.Instance;
            PlayerIdentity me = GetComponent<PlayerIdentity>();
            if (cart == null || gm == null || Vector3.Distance(transform.position, cart.Evaluate(gm.CartDistanceNow)) > range + 8f || !gm.ServerShootGuard(guard, me)) return "Iska.";
            Noise(point, null);
            if (gm.CartGuardAlive(guard)) return "Güvenlik yaralandı! Bir kurşun daha.";
            return gm.Cart == GameManager.CartPhase.Stopped ? "Güvenlik vuruldu! Araba durdu, git soy." : "Güvenlik vuruldu! Bir tane kaldı.";
        }

        /// <summary>Host: atışın sonucunu uygular, atıcıya gösterilecek mesajı döndürür.</summary>
        public string ServerResolve(NetworkObject target, Vector3 point)
        {
            if (!IsServer) return null;
            PlayerController shooter = player;
            PlayerIdentity victimPlayer = target != null ? target.GetComponent<PlayerIdentity>() : null;
            NpcAgent victimNpc = target != null ? target.GetComponent<NpcAgent>() : null;

            PlayerIdentity me = GetComponent<PlayerIdentity>();
            float dist = target != null ? Vector3.Distance(transform.position, target.transform.position) : Vector3.Distance(transform.position, point);
            string common = $"ammoLeft={ammo.Value};dist={dist.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}";

            if (victimPlayer != null && victimPlayer.IsDead) victimPlayer = null;   // ölü (görünmez) oyuncu vurulamaz
            if (victimPlayer != null && victimPlayer.Team != shooter.Team)
            {
                if (victimPlayer.HasVest)
                {
                    victimPlayer.ServerSetVest(false);
                    GameManager.Instance?.ServerMissionEvent(me, MissionId.Streak);   // yelek durdurdu ama isabetti
                    victimPlayer.NotifyOwner("Çelik yeleğin kurşunu durdurdu! Yelek gitti.");
                    Telemetry.Event("shot", me, transform.position, $"result=vest;victim={victimPlayer.NetworkObjectId};{common}");
                    return "Yelek! Rakibi buldun ama yeleği kurşunu durdurdu.";
                }
                Telemetry.Event("shot", me, transform.position, $"result=correct;victim={victimPlayer.NetworkObjectId};victimBot={(victimPlayer.IsBot ? 1 : 0)};{common}");
                Telemetry.Event("respawn", victimPlayer, victimPlayer.transform.position, "reason=shot");
                ServerScoreKill(me, victimPlayer, false);
                return $"Doğru kişi! Rakip vuruldu, +{ScoreBoard.HitPoints}";
            }

            if (victimPlayer != null || victimNpc != null)
            {
                // Takım arkadaşı ya da NPC: yanlış vuruş. Sadece gerçek NPC düşer.
                Telemetry.Event("shot", me, transform.position, $"result={(victimPlayer != null ? "wrong_teammate" : "wrong_npc")};{common}");
                Noise(point, victimPlayer == null ? victimNpc : null);
                GameManager.Instance?.ReportWrongHit(shooter.Team);
                return $"Yanlış kişi! {ScoreBoard.WrongHitPoints} puan, haritada yerin yandı.";
            }
            Telemetry.Event("shot", me, transform.position, $"result=miss;{common}");
            return "Iska.";
        }

        /// <summary>Host: rakip öldürüldü (tabanca ya da bıçak): puan, istatistik, görevler, 5 sn sonra yeniden doğma, bildirimler.</summary>
        static void ServerScoreKill(PlayerIdentity me, PlayerIdentity victim, bool knife)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            gm.ReportCorrectHit(me.Team);
            me.ServerAddKill();
            victim.ServerAddDeath();
            victim.ServerKill($"{me.DisplayName} seni {(knife ? "bıçakladı" : "vurdu")}", me.transform.position);
            gm.ServerMissionKill(me, victim, knife);
            gm.ServerTeamEvent(me.Team, GameManager.EventGood, $"{me.DisplayName} rakibi {(knife ? "bıçakladı" : "vurdu")}!", $"{victim.DisplayName} düştü · +{ScoreBoard.HitPoints}", me.OwnerClientId);
            gm.ServerTeamEvent(victim.Team, GameManager.EventBad, $"{victim.DisplayName} {(knife ? "bıçaklandı" : "vuruldu")}!", $"{PlayerIdentity.RespawnDelay:0} sn sonra yeniden doğacak.", victim.OwnerClientId);
        }

        /// <summary>Atışın gürültüsü: vurulan NPC düşer, yakındakiler kaçışır, haritada kırmızı daire yanar.</summary>
        void Noise(Vector3 point, NpcAgent victim)
        {
            Scare(point, victim, panicRadius, transform.position);

            ZoneManager zones = GameManager.Instance != null ? GameManager.Instance.Zones : FindAnyObjectByType<ZoneManager>();
            AlertCircles.Add(transform.position, zones);   // host'ta eklenir, istemcilere yayınlanır
        }

        /// <summary>Host: vurulan NPC düşer, çevredekiler bağırıp kaçar.</summary>
        static void Scare(Vector3 point, NpcAgent victim, float radius, Vector3 from)
        {
            if (victim != null) victim.ServerOnShot(from);
            if (NpcSpawner.Instance == null) return;
            foreach (NpcAgent n in NpcSpawner.Instance.Npcs)
            {
                if (n == null || n == victim) continue;
                if ((n.transform.position - point).sqrMagnitude <= radius * radius) n.Panic(point);
            }
        }

        [Rpc(SendTo.Owner)]
        void ShotResultRpc(string message)
        {
            if (!string.IsNullOrEmpty(message)) Show(message);
        }

        void Show(string text)
        {
            Message = text;
            messageUntil = Time.time + messageSeconds;
        }
    }
}
