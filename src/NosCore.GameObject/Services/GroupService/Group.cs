//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Concurrency;
using NosCore.GameObject.Ecs;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;


namespace NosCore.GameObject.Services.GroupService
{
    public class Group(GroupType type, ISessionGroupFactory sessionGroupFactory) : ConcurrentDictionary<Tuple<VisualType, long>, Tuple<int, PlayerComponentBundle>>,
        IBroadcastable
    {
        public short MaxPacketsBuffer { get; } = 250;

        private int _lastId;

        // Held while a group is formed or grown, which reads one group and writes another.
        public static AsyncLock MembershipLock { get; } = new();

        private int _lootTurn;

        public ConcurrentQueue<IPacket> LastPackets { get; } = new();

        public long GroupId { get; set; } = -1;

        public GroupType Type { get; set; } = type;

        // The raid a team was opened for, and its run once the leader has started it.
        public ScriptedInstance? Raid { get; set; }

        // Opened with a hardcore seal. What changes inside a hardcore raid is not known yet, so the run is the normal one.
        public bool IsHardcore { get; set; }

        public ScriptedInstanceRun? RaidRun { get; set; }

        // Who the raid team's leader has invited and has not answered yet.
        public ConcurrentDictionary<long, byte> Invited { get; } = new();

        // Whether the raid team's leader has put it on the raid listing board.
        public bool Listed { get; set; }

        // Who has been asked to join from the raid board, so that listing the team again does not ask them again.
        public ConcurrentDictionary<long, byte> Called { get; } = new();

        public bool IsGroupFull => Count >= (long)Type;

        public new bool IsEmpty => Count <= 1;

        public ISessionGroup Sessions { get; set; } = sessionGroupFactory.Create();

        // The place a member holds is the same wherever it is told: who joined first comes first.
        public IEnumerable<PlayerComponentBundle> MembersInJoiningOrder => Values.OrderBy(s => s.Item1).Select(s => s.Item2);

        // A raid team has its own window, so its members are not on the party panel.
        private IEnumerable<PlayerComponentBundle> PanelMembers => Raid == null ? MembersInJoiningOrder : [];

        public PinitPacket GeneratePinit()
        {
            var i = 0;

            return new PinitPacket
            {
                GroupSize = Count == 1 ? 0 : PanelMembers.Count(),
                PinitSubPackets = PanelMembers.Select(s => s.GenerateSubPinit(Count == 1 ? i : ++i)).ToList() as List<PinitSubPacket?>
            };
        }

        public List<PstPacket> GeneratePst()
        {
            var i = 0;

            return PanelMembers.Select(member => new PstPacket
            {
                Type = member.VisualType,
                VisualId = member.VisualId,
                GroupOrder = ++i,
                HpLeft = BarPercentages.PartyHp(member.Hp, member.MaxHp),
                MpLeft = BarPercentages.Mp(member.Mp, member.MaxMp),
                HpLoad = member.Hp,
                MpLoad = member.Mp,
                Race = member.Race,
                Gender = member.Gender,
                Morph = member.UseSp ? member.Morph : (short)0,
                Buffs = member.ShownBuffs()
            }).ToList();
        }

        public PlayerComponentBundle? Leader => MembersInJoiningOrder.Select(member => (PlayerComponentBundle?)member).FirstOrDefault();

        // From the keys, so a member whose entity is already gone still has an id.
        public IEnumerable<long> MemberIdsInJoiningOrder => ToArray().OrderBy(s => s.Value.Item1).Select(s => s.Key.Item2);

        public long? LeaderId => MemberIdsInJoiningOrder.Select(id => (long?)id).FirstOrDefault();

        public bool IsGroupLeader(long visualId) => (Count > 1) && (LeaderId == visualId);

        public bool IsMember(long characterId) => ContainsKey(new Tuple<VisualType, long>(VisualType.Player, characterId));

        public int NextLootTurn() => (Interlocked.Increment(ref _lootTurn) - 1) & int.MaxValue;

        public void JoinGroup(PlayerComponentBundle player)
        {
            if (player.Channel != null)
            {
                Sessions.Add(player.Channel);
            }

            TryAdd(new Tuple<VisualType, long>(player.VisualType, player.VisualId),
                new Tuple<int, PlayerComponentBundle>(Interlocked.Increment(ref _lastId), player));
        }

        public void LeaveGroup(PlayerComponentBundle player) => Forget(player.VisualId, player.Channel);

        // A member who changes map comes back as a new entity, in the place they held: the joining order decides who leads.
        public void Rejoin(PlayerComponentBundle player)
        {
            var key = new Tuple<VisualType, long>(player.VisualType, player.VisualId);
            if (TryGetValue(key, out var held))
            {
                this[key] = new Tuple<int, PlayerComponentBundle>(held.Item1, player);
                return;
            }

            JoinGroup(player);
        }

        // By id, so it also takes out a member whose entity is already gone. False when they were not in it.
        public bool Forget(long characterId, IChannel? channel)
        {
            if (channel != null)
            {
                Sessions.Remove(channel);
            }

            return TryRemove(new Tuple<VisualType, long>(VisualType.Player, characterId), out _);
        }
    }
}
