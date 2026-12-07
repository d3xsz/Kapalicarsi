using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace GrandBazaar
{
    public enum MissionId : byte { None, Revenge, Cart, Explorer, Streak, Knife }

    /// <summary>Bir oyuncunun iki görevi (sadece sahibi görür).</summary>
    public struct MissionState : INetworkSerializeByMemcpy, IEquatable<MissionState>
    {
        public MissionId idA, idB;
        public byte progressA, progressB;
        public byte doneA, doneB;         // 1: tamamlandı, yenisi gelene kadar ekranda kalır
        public byte completed;            // bu maçta tamamlananlar
        public ulong killer;              // öcü alınmamış son katil (İntikam görevinde adı yazar)

        public MissionId Id(int slot) => slot == 0 ? idA : idB;
        public int Progress(int slot) => slot == 0 ? progressA : progressB;
        public bool Done(int slot) => (slot == 0 ? doneA : doneB) != 0;

        public void Set(int slot, MissionId id, int progress, bool done)
        {
            byte p = (byte)progress, d = (byte)(done ? 1 : 0);
            if (slot == 0) { idA = id; progressA = p; doneA = d; }
            else { idB = id; progressB = p; doneB = d; }
        }

        public bool Equals(MissionState o) => idA == o.idA && idB == o.idB && progressA == o.progressA && progressB == o.progressB &&
                                              doneA == o.doneA && doneB == o.doneB && completed == o.completed && killer == o.killer;
    }

    /// <summary>
    /// GameManager ekleri: görevler (host yetkili). Yerleştirmeden sonra her oyuncuya rastgele iki görev verilir (takım
    /// arkadaşlarına mümkünse farklı). Tamamlanan görev takıma puan kazandırır, yerine yenisi gelir. Aynı görev aynı
    /// oyuncuya maçta bir kez çıkar.
    /// </summary>
    public partial class GameManager
    {
        public const int MissionSlots = 2;
        const float MissionNextDelay = 6f;   // tamamlanan görev bu kadar ekranda kalır (sn)
        static readonly MissionId[] AllMissions = { MissionId.Revenge, MissionId.Cart, MissionId.Explorer, MissionId.Streak, MissionId.Knife };

        // Hepsi öldürmeden (ScoreBoard.HitPoints = 5) fazla; zor ve riskli olan daha çok. Öneri, playtest'te ayarlanır.
        public static int MissionPoints(MissionId id)
        {
            switch (id)
            {
                case MissionId.Cart:
                case MissionId.Streak: return 10;
                case MissionId.Explorer: return 7;
                default: return 8;   // İntikam, Sessiz Bıçak
            }
        }
        public static int MissionGoal(MissionId id) => id == MissionId.Streak ? 3 : 1;

        public static string MissionName(MissionId id)
        {
            switch (id)
            {
                case MissionId.Revenge: return "İntikam";
                case MissionId.Cart: return "Soygun";
                case MissionId.Explorer: return "Kaşif";
                case MissionId.Streak: return "İsabet Serisi";
                case MissionId.Knife: return "Sessiz Bıçak";
                default: return "";
            }
        }

        public static string MissionInfo(MissionId id)
        {
            switch (id)
            {
                case MissionId.Revenge: return "Seni öldüren rakibi öldür";
                case MissionId.Cart: return "Para arabasını ele geçir";
                case MissionId.Explorer: return "Rakibin para sakladığı tezgâhı bul";
                case MissionId.Streak: return "3 başarılı isabet kaydet";
                case MissionId.Knife: return "Bir rakibi bıçakla";
                default: return "";
            }
        }

        // Host: oyuncunun maç boyu kayıtları
        class MissionLog
        {
            public readonly HashSet<MissionId> given = new HashSet<MissionId>();
            public readonly HashSet<ulong> killers = new HashSet<ulong>();   // öcü alınmamış rakipler
            public readonly float[] refillAt = new float[MissionSlots];
        }
        readonly Dictionary<ulong, MissionLog> missionLogs = new Dictionary<ulong, MissionLog>();
        float nextMissionTick;

        MissionLog LogOf(PlayerIdentity p)
        {
            if (!missionLogs.TryGetValue(p.NetworkObjectId, out MissionLog log)) missionLogs[p.NetworkObjectId] = log = new MissionLog();
            return log;
        }

        void ServerResetMissions() => missionLogs.Clear();   // görünen durum: PlayerIdentity.ServerResetStats

        void ServerTickMissions()
        {
            if (Phase != GamePhase.Search || !deployed.Value || Time.time < nextMissionTick) return;
            nextMissionTick = Time.time + 0.5f;
            foreach (PlayerIdentity p in PlayerIdentity.All)
            {
                if (p == null || p.IsBot || !p.IsSpawned) continue;
                MissionLog log = LogOf(p);
                for (int i = 0; i < MissionSlots; i++)
                {
                    MissionState s = p.Missions;
                    if ((s.Id(i) != MissionId.None && !s.Done(i)) || Time.time < log.refillAt[i]) continue;
                    MissionId next = PickMission(p, log);
                    if (next == s.Id(i)) continue;   // ikisi de boş: görev kalmadı
                    if (next != MissionId.None) log.given.Add(next);
                    s.Set(i, next, 0, false);
                    p.ServerSetMissions(s);
                }
            }
        }

        /// <summary>Daha önce verilmemişlerden rastgele; takımda en az bulunanlar önceliklidir.</summary>
        static MissionId PickMission(PlayerIdentity p, MissionLog log)
        {
            var best = new List<MissionId>();
            int least = int.MaxValue;
            foreach (MissionId id in AllMissions)
            {
                if (log.given.Contains(id)) continue;
                int n = 0;
                foreach (PlayerIdentity q in PlayerIdentity.All)
                    if (q != null && q != p && !q.IsBot && q.IsSpawned && q.Team == p.Team)
                        for (int i = 0; i < MissionSlots; i++) if (q.Missions.Id(i) == id && !q.Missions.Done(i)) n++;
                if (n > least) continue;
                if (n < least) { least = n; best.Clear(); }
                best.Add(id);
            }
            return best.Count == 0 ? MissionId.None : best[UnityEngine.Random.Range(0, best.Count)];
        }

        /// <summary>Host: oyuncu bir görev işini yaptı. O görev elindeyse ilerler, dolunca takıma puan yazılır.</summary>
        public void ServerMissionEvent(PlayerIdentity p, MissionId id)
        {
            if (!IsServer || p == null || p.IsBot || Phase != GamePhase.Search) return;
            MissionState s = p.Missions;
            for (int i = 0; i < MissionSlots; i++)
            {
                if (s.Id(i) != id || s.Done(i)) continue;
                int progress = s.Progress(i) + 1;
                bool done = progress >= MissionGoal(id);
                s.Set(i, id, progress, done);
                if (done) s.completed++;
                p.ServerSetMissions(s);
                if (!done) return;
                LogOf(p).refillAt[i] = Time.time + MissionNextDelay;
                Score.AddMission(p.Team, MissionPoints(id));
                SyncState();
                ServerTeamEvent(p.Team, EventGood, $"{p.DisplayName} görev tamamladı!", $"{MissionName(id)} · +{MissionPoints(id)} puan", p.OwnerClientId);
                Telemetry.Event("mission", p, p.transform.position, $"id={id};points={MissionPoints(id)}");
                return;
            }
        }

        /// <summary>Host: rakip öldürüldü (tabanca ya da bıçak).</summary>
        public void ServerMissionKill(PlayerIdentity killer, PlayerIdentity victim, bool knife)
        {
            if (!IsServer || killer == null || victim == null) return;
            ServerMissionEvent(killer, MissionId.Streak);
            if (knife) ServerMissionEvent(killer, MissionId.Knife);
            HashSet<ulong> mine = LogOf(killer).killers;
            if (mine.Remove(victim.NetworkObjectId))
            {
                ServerMissionEvent(killer, MissionId.Revenge);
                MissionState k = killer.Missions;
                k.killer = 0;
                foreach (ulong other in mine) k.killer = other;
                killer.ServerSetMissions(k);
            }
            LogOf(victim).killers.Add(killer.NetworkObjectId);
            MissionState s = victim.Missions;
            s.killer = killer.NetworkObjectId;
            victim.ServerSetMissions(s);
        }
    }
}
