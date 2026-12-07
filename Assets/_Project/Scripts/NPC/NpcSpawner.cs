using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GrandBazaar
{
    /// <summary>
    /// NPC kalabalığını yönetir (sadece HOST). Saklama fazında NPC yoktur; arama fazı başlayınca
    /// bölgelere dağıtılarak ağ üzerinden doğarlar, bitince kaldırılırlar.
    /// Az kişiyle test için: hiç oyuncusu olmayan takım için botlar doğar (NPC'den ayırt edilemez).
    /// Yürüme noktaları ilk doğuşta NavMesh üzerinden bir kez hesaplanır
    /// (sadece Cevahir Bedesteni'nden yürüyerek ulaşılabilen, çarşı içindeki noktalar).
    /// </summary>
    public class NpcSpawner : MonoBehaviour
    {
        public static NpcSpawner Instance { get; private set; }

        [SerializeField] NpcAgent npcPrefab;
        [SerializeField] ZoneManager zoneManager;

        [Header("Bölge başına NPC sayısı (öneri, playtest'te ayarlanır)")]
        [SerializeField] int innerCount = 58;
        [SerializeField] int middleCount = 58;
        [SerializeField] int outerCount = 84;   // toplam 200

        [Header("Botlar (az kişiyle test için)")]
        [Tooltip("Bot prefabı (NPC + PlayerIdentity, isBot işaretli).")]
        [SerializeField] PlayerIdentity botPrefab;
        [Tooltip("Hiç oyuncusu olmayan takım için bot doğsun mu?")]
        [SerializeField] bool fillEmptyTeamWithBots = true;
        [SerializeField] int botsPerEmptyTeam = 3;

        [Header("Yürüme noktaları")]
        [SerializeField] int walkPointSamples = 2500;
        [Tooltip("Ulaşılabilirlik bu noktadan kontrol edilir (Cevahir Bedesteni avlusu).")]
        [SerializeField] Vector3 reachabilityOrigin = new Vector3(-15f, 0f, -0.5f);
        [SerializeField] Vector2 mapMin = new Vector2(-100f, -91.5f);
        [SerializeField] Vector2 mapMax = new Vector2(100f, 91.5f);

        readonly List<Vector3>[] walkPoints = { new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
        readonly List<NpcAgent> npcs = new List<NpcAgent>();
        readonly List<PlayerIdentity> bots = new List<PlayerIdentity>();
        bool walkPointsBuilt;

        public IReadOnlyList<NpcAgent> Npcs => npcs;
        public IReadOnlyList<PlayerIdentity> Bots => bots;
        public ZoneManager Zones => zoneManager;

        public bool FillEmptyTeamWithBots
        {
            get => fillEmptyTeamWithBots;
            set => fillEmptyTeamWithBots = value;
        }

        static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        void Awake()
        {
            Instance = this;
            if (zoneManager == null) zoneManager = FindAnyObjectByType<ZoneManager>();
        }

        void Start()
        {
            if (GameManager.Instance != null) GameManager.Instance.PhaseChanged += OnPhaseChanged;
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.PhaseChanged -= OnPhaseChanged;
            if (Instance == this) Instance = null;
        }

        void OnPhaseChanged(GamePhase phase)
        {
            if (!IsHost) return;
            if (phase == GamePhase.Search)
            {
                // NPC ve botlar arama başında değil, oyuncular bölgesini seçip hep birlikte yerleştirildiğinde doğar (SpawnForDeploy)
            }
            else
            {
                DespawnAll();
            }
        }

        /// <summary>Host: toplu doğuş anı (GameManager.ServerDeploy) — NPC'ler ve botlar oyuncularla aynı anda doğar.</summary>
        public void SpawnForDeploy()
        {
            if (!IsHost) return;
            SpawnAll();
            SpawnBots();
        }

        void BuildWalkPoints()
        {
            walkPointsBuilt = true;
            foreach (var list in walkPoints) list.Clear();
            if (zoneManager == null) return;
            if (!NavMesh.SamplePosition(reachabilityOrigin, out NavMeshHit origin, 5f, NavMesh.AllAreas))
            {
                Debug.LogError("[NpcSpawner] Başlangıç noktası NavMesh üzerinde değil. NavMesh pişirildi mi?");
                return;
            }

            Random.State saved = Random.state;
            Random.InitState(12345);
            var path = new NavMeshPath();
            for (int i = 0; i < walkPointSamples; i++)
            {
                Vector3 p = new Vector3(Random.Range(mapMin.x, mapMax.x), 0f, Random.Range(mapMin.y, mapMax.y));
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
                ZoneId? zone = zoneManager.GetZoneAt(hit.position);
                if (!zone.HasValue) continue;
                if (!NavMesh.CalculatePath(origin.position, hit.position, NavMesh.AllAreas, path)) continue;
                if (path.status != NavMeshPathStatus.PathComplete) continue;
                walkPoints[(int)zone.Value].Add(hit.position);
            }
            Random.state = saved;
            Debug.Log($"[NpcSpawner] Yürüme noktaları: İç {walkPoints[0].Count}, Orta {walkPoints[1].Count}, Dış {walkPoints[2].Count}");
        }

        /// <summary>Kullanılabilir (açık, kapanma uyarısı olmayan) bölgelerden rastgele bir yürüme noktası.</summary>
        public bool TryGetWalkPoint(out Vector3 point)
        {
            if (!walkPointsBuilt) BuildWalkPoints();
            int total = 0;
            for (int z = 0; z < 3; z++)
                if (zoneManager.IsUsable((ZoneId)z)) total += walkPoints[z].Count;
            point = default;
            if (total == 0) return false;

            int pick = Random.Range(0, total);
            for (int z = 0; z < 3; z++)
            {
                if (!zoneManager.IsUsable((ZoneId)z)) continue;
                if (pick < walkPoints[z].Count)
                {
                    point = walkPoints[z][pick];
                    return true;
                }
                pick -= walkPoints[z].Count;
            }
            return false;
        }

        public bool TryGetWalkPointIn(ZoneId zone, out Vector3 point)
        {
            if (!walkPointsBuilt) BuildWalkPoints();
            List<Vector3> list = walkPoints[(int)zone];
            point = default;
            if (list.Count == 0 || !zoneManager.IsUsable(zone)) return false;
            point = list[Random.Range(0, list.Count)];
            return true;
        }

        public void SpawnAll()
        {
            if (!IsHost) return;
            DespawnNpcs();
            if (npcPrefab == null)
            {
                Debug.LogError("[NpcSpawner] NPC prefab atanmamış.");
                return;
            }
            if (!walkPointsBuilt) BuildWalkPoints();
            Spawn(ZoneId.Inner, innerCount);
            Spawn(ZoneId.Middle, middleCount);
            Spawn(ZoneId.Outer, outerCount);
            Debug.Log($"[NpcSpawner] {npcs.Count} NPC doğdu.");
        }

        void Spawn(ZoneId zone, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (!TryGetWalkPointIn(zone, out Vector3 p)) return;
                NpcAgent npc = Instantiate(npcPrefab, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                npc.name = $"NPC_{npcs.Count:000}";
                npc.NetworkObject.Spawn(true);
                npcs.Add(npc);
            }
        }

        void SpawnBots()
        {
            DespawnBots();
            if (!fillEmptyTeamWithBots || botPrefab == null) return;

            int humansA = 0, humansB = 0;
            foreach (PlayerIdentity p in PlayerIdentity.All)
            {
                if (p == null || p.IsBot) continue;
                if (p.Team == TeamId.A) humansA++; else humansB++;
            }
            foreach (TeamId team in new[] { TeamId.A, TeamId.B })
            {
                if ((team == TeamId.A ? humansA : humansB) > 0) continue;
                for (int i = 0; i < botsPerEmptyTeam; i++)
                {
                    if (!SpawnUtil.TryRandomSearchSpawn(out Vector3 pos, out Quaternion rot)) break;
                    PlayerIdentity bot = Instantiate(botPrefab, pos, rot);
                    bot.name = $"Bot_{team}_{i + 1}";
                    bot.NetworkObject.Spawn(true);
                    bot.ServerSetTeam(team, i);
                    bots.Add(bot);
                }
            }
            if (bots.Count > 0) Debug.Log($"[NpcSpawner] {bots.Count} test botu doğdu.");
        }

        /// <summary>Host: tek bir NPC'yi kaldırır (ör. bölge kapanırken içeride kaldıysa ya da vurulduysa).</summary>
        public void Despawn(NpcAgent npc)
        {
            if (npc == null) return;
            npcs.Remove(npc);
            if (npc.IsSpawned) npc.NetworkObject.Despawn(true);
            else Destroy(npc.gameObject);
        }

        public void DespawnAll()
        {
            DespawnNpcs();
            DespawnBots();
        }

        void DespawnNpcs()
        {
            foreach (NpcAgent npc in npcs)
                if (npc != null && npc.IsSpawned) npc.NetworkObject.Despawn(true);
            npcs.Clear();
        }

        void DespawnBots()
        {
            foreach (PlayerIdentity b in bots)
                if (b != null && b.IsSpawned) b.NetworkObject.Despawn(true);
            bots.Clear();
        }
    }
}
