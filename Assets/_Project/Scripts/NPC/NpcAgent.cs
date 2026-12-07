using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GrandBazaar
{
    /// <summary>
    /// Çarşıda gezen NPC. Oyuncuyla aynı boy ve yürüme hızında olmalı (taklit için).
    /// Davranış: rastgele bir noktaya yürür ya da bir dükkânın önüne gidip bir süre bakar.
    /// Bölgesi kapanırsa açık bir bölgeye yürür.
    /// Ağda: yapay zekâ sadece HOST'ta çalışır; konum NetworkTransform ile herkese aktarılır.
    /// Çığlık ve vurulup düşme herkese yayınlanır.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class NpcAgent : NetworkBehaviour
    {
        [Header("Hareket (oyuncuyla aynı tutulmalı)")]
        [SerializeField] float walkSpeed = 1.4f;
        [SerializeField] float speedJitter = 0.1f;

        [Header("Davranış (öneri)")]
        [SerializeField, Range(0f, 1f)] float shopVisitChance = 0.6f;
        [SerializeField] Vector2 browseSeconds = new Vector2(3.5f, 8f);
        [Tooltip("Tezgâh önünde yana kayıp tekrar bakma sayısı (en çok).")]
        [SerializeField] int maxBrowseSteps = 2;
        int browseStepsLeft;
        [SerializeField] Vector2 idleSeconds = new Vector2(0.5f, 2f);
        [SerializeField] float shopSearchRadius = 40f;

        [Header("Panik (yanlış atış yakında olunca bağırır ve biraz daha hızlı uzaklaşır)")]
        [Tooltip("Normal yürüyüşten biraz hızlı; koşmaz. Karakter renk değiştirmez, kırmızı sadece haritada.")]
        [SerializeField] float panicSpeed = 2.2f;
        [SerializeField] float panicDistance = 10f;
        [SerializeField] Vector2 panicSeconds = new Vector2(2.5f, 4f);

        [Header("Çığlık sesi")]
        [Tooltip("Boşsa geçici, kodla üretilmiş bir çığlık kullanılır. Gerçek bir ses dosyasıyla değiştirin.")]
        [SerializeField] AudioClip screamClip;
        [SerializeField] float screamVolume = 0.8f;
        [SerializeField] float screamMaxDistance = 30f;

        NavMeshAgent agent;
        ZoneManager zones;
        HideSpot currentShop;
        bool waiting;
        float waitUntil;
        float baseSpeed;
        bool panicking;
        float panicUntil;
        bool dead;
        bool aiRunning;
        AudioSource voice;
        static AudioClip placeholderScream;

        public bool IsDead => dead;
        public bool IsPanicking => panicking;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            baseSpeed = walkSpeed + Random.Range(-speedJitter, speedJitter);
            agent.speed = baseSpeed;
            agent.avoidancePriority = Random.Range(30, 70);

            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 2f;
            voice.maxDistance = screamMaxDistance;
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                // İstemcide sadece görüntü: konum host'tan gelir.
                agent.enabled = false;
                return;
            }
            zones = GameManager.Instance != null ? GameManager.Instance.Zones : FindAnyObjectByType<ZoneManager>();
            if (zones != null)
            {
                zones.ZoneWarning += OnZoneWarning;
                zones.ZoneClosed += OnZoneClosed;
            }
            aiRunning = true;
            PickNext();
        }

        public override void OnNetworkDespawn()
        {
            aiRunning = false;
            if (zones == null) return;
            zones.ZoneWarning -= OnZoneWarning;
            zones.ZoneClosed -= OnZoneClosed;
        }

        // ------------------------------------------------------------------ Host: panik ve vurulma

        /// <summary>Host: yakında yanlış atış. Bağır ve atıştan biraz daha hızlı uzaklaş (renk değişmez).</summary>
        public void Panic(Vector3 source)
        {
            if (!IsServer || dead) return;
            if (!panicking) ScreamRpc(Random.Range(0.85f, 1.25f), Random.Range(0f, 0.25f));
            panicking = true;
            panicUntil = Time.time + Random.Range(panicSeconds.x, panicSeconds.y);
            sidestepping = false;   // panik yana adımı iptal eder
            waiting = false;
            currentShop = null;
            agent.speed = panicSpeed;

            Vector3 away = transform.position - source;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
            Vector3 dest = transform.position + away.normalized * panicDistance;
            if (NavMesh.SamplePosition(dest, out NavMeshHit hit, 4f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ScreamRpc(float pitch, float delay)
        {
            AudioClip rec = screamClip != null ? screamClip : Sfx.RandomVariant("Ciglik");   // Resources/Ses/Ciglik_*
            voice.clip = rec != null ? rec : PlaceholderScream();
            voice.pitch = rec != null ? Mathf.Lerp(0.92f, 1.1f, Mathf.InverseLerp(0.85f, 1.25f, pitch)) : pitch;   // kayıt: hafif ton farkı
            voice.volume = screamVolume * GameSettings.Effects;
            voice.PlayDelayed(delay);
        }

        /// <summary>Host: vuruldu. Oyuncular gibi yıkılır, bir süre sonra kalabalıktan çıkarılır. from: vuranın yeri.</summary>
        public void ServerOnShot(Vector3 from)
        {
            if (!IsServer || dead) return;
            dead = true;
            panicking = false;
            if (agent.enabled)
            {
                agent.isStopped = true;
                agent.enabled = false;
            }
            Vector3 push = transform.position - from;
            push.y = 0f;
            DeathRpc(push.normalized);
            Invoke(nameof(RemoveCorpse), PlayerIdentity.RespawnDelay);   // bedeni oyuncununkiyle aynı süre yerde
        }

        [Rpc(SendTo.ClientsAndHost)]
        void DeathRpc(Vector3 push)
        {
            dead = true;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (DeathBody.Spawn(GetComponent<CharacterVisual>(), push, PlayerIdentity.RespawnDelay) == null) return;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;   // yerini yıkılan beden aldı
        }

        void RemoveCorpse()
        {
            if (NpcSpawner.Instance != null) NpcSpawner.Instance.Despawn(this);
            else if (IsSpawned) NetworkObject.Despawn(true);
        }

        /// <summary>Geçici çığlık: titreşimli, yükselip alçalan testere dalga + biraz gürültü (~0,7 sn).</summary>
        static AudioClip PlaceholderScream()
        {
            if (placeholderScream != null) return placeholderScream;
            const int rate = 22050;
            const float length = 0.7f;
            int n = (int)(rate * length);
            float[] data = new float[n];
            float phase = 0f;
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(520f, 880f, Mathf.Sin(t * Mathf.PI)) + Mathf.Sin(i * 2f * Mathf.PI * 7f / rate) * 30f;
                phase += freq / rate;
                float saw = 2f * (phase - Mathf.Floor(phase + 0.5f));
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.15f;
                float env = Mathf.Clamp01(t * 12f) * Mathf.Clamp01((1f - t) * 4f);
                data[i] = (saw * 0.5f + noise) * env * 0.6f;
            }
            placeholderScream = AudioClip.Create("GeciciCiglik", n, 1, rate, false);
            placeholderScream.SetData(data, 0);
            return placeholderScream;
        }

        // ------------------------------------------------------------------ Host: yapay zekâ

        void Update()
        {
            if (!aiRunning || dead) return;
            if (panicking)
            {
                if (Time.time < panicUntil) return;
                panicking = false;
                agent.speed = baseSpeed;
                PickNext();
                return;
            }

            if (waiting)
            {
                if (Time.time >= waitUntil)
                {
                    waiting = false;
                    // tezgâh boyunca birkaç adım yana kay ve yeniden incele (mal seçiyormuş gibi)
                    if (currentShop != null && browseStepsLeft > 0 && !currentShop.IsClosed && TryBrowseStep(currentShop, out Vector3 step))
                    {
                        browseStepsLeft--;
                        agent.SetDestination(step);
                        return;
                    }
                    PickNext();
                }
                return;
            }

            if (Sidestep()) return;   // önüne biri çıktıysa yana kayıyor

            if (agent.pathPending || agent.remainingDistance > agent.stoppingDistance + 0.15f) return;

            waiting = true;
            if (currentShop != null)
            {
                // Dükkâna dön ve bak (oyuncunun arama davranışıyla aynı görünmeli).
                Vector3 look = -currentShop.transform.forward;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
                waitUntil = Time.time + Random.Range(browseSeconds.x, browseSeconds.y);
            }
            else
            {
                waitUntil = Time.time + Random.Range(idleSeconds.x, idleSeconds.y);
            }
        }

        // ------------------------------------------------------------------ Yana adım
        // Önüne (0,9 m) bir oyuncu, bot ya da NPC çıkarsa üstüne yürüyüp itmek yerine boş olan yana (sağ/sol) bir adım kayar,
        // sonra asıl hedefine devam eder. Oyuncular ayrıca NavMeshObstacle ile kaçınmaya dahil (Player prefab).
        bool sidestepping;
        Vector3 resumeDestination;
        float sidestepUntil, nextProbe, blockedFor;
        static readonly RaycastHit[] probeHits = new RaycastHit[8];

        /// <summary>Yana adım sürüyorsa true (normal varış kontrolü atlanır).</summary>
        bool Sidestep()
        {
            if (sidestepping)
            {
                bool arrived = !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f;
                if (!arrived && Time.time < sidestepUntil) return true;
                sidestepping = false;
                agent.speed = baseSpeed;
                agent.SetDestination(resumeDestination);
                return true;
            }
            if (Time.time < nextProbe || !agent.hasPath || agent.remainingDistance < 1.2f) return false;
            nextProbe = Time.time + 0.2f;

            Vector3 fwd = agent.desiredVelocity; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) { fwd = transform.forward; fwd.y = 0f; }
            fwd.Normalize();
            Transform blocker = FindBlocker(fwd, 0.9f);
            blockedFor = blocker != null ? blockedFor + 0.2f : 0f;
            if (blocker == null || blockedFor < 0.2f) return false;

            // engel hangi taraftaysa öbür yana; o taraf doluysa diğerine
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 toB = blocker.position - transform.position;
            Vector3 side = Vector3.Dot(toB, right) > 0f ? -right : right;
            if (!SideFree(side)) side = -side;
            if (!SideFree(side)) return false;   // iki yan da dolu: kaçınma halletsin

            Vector3 target = transform.position + side * 1.1f + fwd * 0.9f;
            if (!NavMesh.SamplePosition(target, out NavMeshHit hit, 0.8f, NavMesh.AllAreas)) return false;
            resumeDestination = agent.destination;
            sidestepping = true;
            sidestepUntil = Time.time + 1.4f;
            blockedFor = 0f;
            agent.speed = baseSpeed * 0.85f;
            agent.SetDestination(hit.position);
            return true;
        }

        /// <summary>Önündeki karakter (oyuncu, bot ya da NPC; kendisi hariç).</summary>
        Transform FindBlocker(Vector3 dir, float dist)
        {
            int n = Physics.SphereCastNonAlloc(transform.position + Vector3.up * 1f, 0.3f, dir, probeHits, dist, ~0, QueryTriggerInteraction.Ignore);
            Transform best = null; float bd = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = probeHits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                var who = c.GetComponentInParent<PlayerIdentity>() != null ? c.GetComponentInParent<PlayerIdentity>().transform
                        : c.GetComponentInParent<NpcAgent>() != null ? c.GetComponentInParent<NpcAgent>().transform : null;
                if (who == null || who == transform) continue;
                if (probeHits[i].distance < bd) { bd = probeHits[i].distance; best = who; }
            }
            return best;
        }

        bool SideFree(Vector3 side) =>
            !Physics.SphereCast(transform.position + Vector3.up * 1f, 0.28f, side, out _, 1.2f, ~0, QueryTriggerInteraction.Ignore);

        void PickNext()
        {
            sidestepping = false;
            currentShop = null;
            if (Random.value < shopVisitChance && TryPickShop(out HideSpot shop, out Vector3 stand))
            {
                currentShop = shop;
                browseStepsLeft = Random.Range(0, maxBrowseSteps + 1);
                agent.SetDestination(stand);
                return;
            }
            if (NpcSpawner.Instance != null && NpcSpawner.Instance.TryGetWalkPoint(out Vector3 p))
                agent.SetDestination(p);
        }

        bool TryPickShop(out HideSpot shop, out Vector3 stand)
        {
            shop = null;
            stand = default;
            int count = HideSpot.All.Count;
            if (count == 0) return false;

            // tezgâhlar az: NPC'ler çoğunlukla tezgâhlara uğrar ki tezgâh arayan oyuncu kalabalıktan ayırt edilmesin
            bool counterOnly = Random.value < 0.65f;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                HideSpot candidate = HideSpot.All[Random.Range(0, count)];
                if (candidate == null || candidate.IsClosed) continue;
                if (counterOnly && attempt < 30 && !candidate.HasCounter) continue;
                if (zones != null && !zones.IsUsable(candidate.Zone)) continue;
                if ((candidate.transform.position - transform.position).sqrMagnitude > shopSearchRadius * shopSearchRadius) continue;

                Vector3 p = StandPoint(candidate);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
                shop = candidate;
                stand = hit.position;
                return true;
            }
            return false;
        }

        /// <summary>Aynı tezgâhın önünde, tezgâh boyunca rastgele başka bir duruş noktası.</summary>
        bool TryBrowseStep(HideSpot shop, out Vector3 point)
        {
            point = default;
            Transform t = shop.transform;
            Transform counter = t.Find("Tezgah");
            if (counter == null || !counter.gameObject.activeInHierarchy) return false;
            float half = Mathf.Max(0f, counter.localScale.x * 0.5f - 0.5f);
            if (half < 0.3f) return false;
            float x = counter.localPosition.x + Random.Range(-half, half);
            float depth = counter.localPosition.z + counter.localScale.z * 0.5f;
            Vector3 p = t.TransformPoint(new Vector3(x, 0f, depth + 0.7f));
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 0.8f, NavMesh.AllAreas)) return false;
            point = hit.position;
            return true;
        }

        /// <summary>Dükkânın (ve varsa tezgâhının) önünde durulacak nokta.</summary>
        public static Vector3 StandPoint(HideSpot shop)
        {
            Transform t = shop.transform;
            Transform counter = t.Find("Tezgah");
            float depth = counter != null && counter.gameObject.activeSelf ? counter.localPosition.z + counter.localScale.z * 0.5f : 0.2f;
            return t.position + t.forward * (depth + 0.7f);
        }

        /// <summary>Kapanma uyarısı: bölgedeysen ya da oraya gidiyorsan çık.</summary>
        void OnZoneWarning(ZoneId zone, float secondsLeft) => LeaveIfInvolved(zone);

        void OnZoneClosed(ZoneId closed)
        {
            if (zones == null || dead) return;
            // Kepenk indiğinde hâlâ içerideysen: bot (oyuncu) ise yeniden doğ, NPC ise kalabalıktan çıkarıl.
            if (zones.GetZoneAt(transform.position) == closed)
            {
                PlayerIdentity id = GetComponent<PlayerIdentity>();
                if (id != null)
                {
                    id.ServerRespawn();
                    PickNext();
                    return;
                }
                if (NpcSpawner.Instance != null) NpcSpawner.Instance.Despawn(this);
                else NetworkObject.Despawn(true);
                return;
            }
            LeaveIfInvolved(closed);
        }

        void LeaveIfInvolved(ZoneId zone)
        {
            if (zones == null || dead) return;
            bool here = zones.GetZoneAt(transform.position) == zone;
            bool target = agent.hasPath && zones.GetZoneAt(agent.destination) == zone;
            if (!here && !target) return;

            // Kullanılabilir bir bölgedeki noktaya yürü.
            waiting = false;
            currentShop = null;
            sidestepping = false;
            if (NpcSpawner.Instance != null && NpcSpawner.Instance.TryGetWalkPoint(out Vector3 p))
                agent.SetDestination(p);
        }
    }
}
