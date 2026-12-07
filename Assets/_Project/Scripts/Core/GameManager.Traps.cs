using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace GrandBazaar
{
    /// <summary>
    /// GameManager ekleri: tuzaklı kese (host yetkili). Satıcıdan alınır, T ile öndeki tezgâha bırakılır. Yerini sadece kuran
    /// takım bilir. O tezgâhı arayan ilk rakibin yeri kuran takıma kısa süre görünür, kese harcanır.
    /// </summary>
    public partial class GameManager
    {
        /// <summary>Tuzağa düşen rakibin görünme süresi (sn).</summary>
        public const float TrapSeconds = 5f;

        // Host: takım başına tuzaklı tezgâhlar
        readonly List<int>[] traps = { new List<int>(), new List<int>() };
        // Bu makinedeki oyuncunun takımının tuzakları
        int[] myTeamTraps = Array.Empty<int>();
        public IReadOnlyList<int> MyTeamTraps => myTeamTraps;
        public bool IsMyTeamTrap(int spotId) => Array.IndexOf(myTeamTraps, spotId) >= 0;

        // Bu makinede: tuzağa düşüp görünen rakip → bitiş zamanı
        readonly Dictionary<ulong, float> trappedUntil = new Dictionary<ulong, float>();

        /// <summary>Rakip şu an bu makinedeki oyuncuya görünüyor mu? (verici herkesi, tuzak tek kişiyi gösterir)</summary>
        public bool IsRevealed(PlayerIdentity p) => RevealActive || TrapSecondsLeft(p) > 0f;

        public float TrapSecondsLeft(PlayerIdentity p) =>
            p != null && IsSpawned && Phase == GamePhase.Search && trappedUntil.TryGetValue(p.NetworkObjectId, out float until)
                ? Mathf.Max(0f, until - Time.time) : 0f;

        void ServerResetTraps()
        {
            foreach (var list in traps) list.Clear();
            ServerSyncTraps();
        }

        ulong[] TeamClients(TeamId team)
        {
            var ids = new List<ulong>();
            foreach (PlayerIdentity p in PlayerIdentity.All)
                if (p != null && !p.IsBot && p.IsSpawned && p.Team == team && !ids.Contains(p.OwnerClientId)) ids.Add(p.OwnerClientId);
            return ids.ToArray();
        }

        void ServerSyncTraps()
        {
            if (!IsServer || !IsSpawned) return;
            foreach (TeamId t in new[] { TeamId.A, TeamId.B })
            {
                ulong[] ids = TeamClients(t);
                if (ids.Length > 0) TeamTrapsRpc(traps[(int)t].ToArray(), RpcTarget.Group(ids, RpcTargetUse.Temp));
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void TeamTrapsRpc(int[] spots, RpcParams rpcParams = default) => myTeamTraps = spots ?? Array.Empty<int>();

        /// <summary>Bu makinedeki oyuncu: öndeki tezgâha tuzaklı kese bırakır.</summary>
        public void RequestTrap(HideSpot spot)
        {
            if (IsSpawned && spot != null) RequestTrapRpc(spot.Id);
        }

        [Rpc(SendTo.Server)]
        void RequestTrapRpc(int spotId, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            PlayerIdentity p = PlayerIdentity.ForClient(sender);
            HideSpot spot = HideSpot.ById(spotId);
            if (p == null || spot == null || p.IsDead || Phase != GamePhase.Search || !deployed.Value || p.Traps <= 0) return;
            if (!spot.HasCounter || spot.IsClosed || !InRange(p, spot)) return;
            var list = traps[(int)p.Team];
            if (list.Contains(spot.Id)) { SendMessageTo(sender, "Bu tezgâhta zaten tuzağınız var."); return; }
            list.Add(spot.Id);
            p.ServerAddTrap(-1);
            ServerSyncTraps();
            SendMessageTo(sender, "Tuzak kuruldu. Burayı arayan rakip görünecek.");
            ServerTeamNotice(p, $"{p.DisplayName} tuzak kurdu: {Label(spot.Zone)} bölge, {spot.ShopName}");
            Telemetry.Event("trap_set", p, NpcAgent.StandPoint(spot), $"spot={spot.name}");
        }

        /// <summary>Host: oyuncu tezgâhı aradı; rakibin tuzağı varsa tetiklenir.</summary>
        public bool ServerSpringTrap(PlayerIdentity victim, HideSpot spot)
        {
            TeamId owner = victim.Team.Other();
            if (!traps[(int)owner].Remove(spot.Id)) return false;
            ServerSyncTraps();
            ulong[] ids = TeamClients(owner);
            if (ids.Length > 0) TrapRevealRpc(victim.NetworkObjectId, TrapSeconds, RpcTarget.Group(ids, RpcTargetUse.Temp));
            ServerTeamEvent(owner, EventGood, "Rakip tuzağa düştü!", $"{Label(spot.Zone)} bölge · {spot.ShopName}: yeri {TrapSeconds:0} sn görünüyor.");
            Telemetry.Event("trap_sprung", victim, NpcAgent.StandPoint(spot), $"spot={spot.name}");
            return true;
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void TrapRevealRpc(ulong playerId, float seconds, RpcParams rpcParams = default) => trappedUntil[playerId] = Time.time + seconds;
    }
}
