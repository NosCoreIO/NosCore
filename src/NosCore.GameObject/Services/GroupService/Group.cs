//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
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

        // The party panel keeps its first two places for the player's own partner and pet.
        public const int FirstPlace = 2;

        private int _lastId;

        private readonly Lock _placesLock = new();

        private readonly Dictionary<long, int> _places = new();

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

        // When the raid board last asked the other players to join the team.
        public Instant? MembersCalledAt { get; set; }

        public bool IsGroupFull => Count >= (long)Type;

        public new bool IsEmpty => Count <= 1;

        public ISessionGroup Sessions { get; set; } = sessionGroupFactory.Create();

        // Who joined first comes first, and leads.
        public IEnumerable<PlayerComponentBundle> MembersInJoiningOrder => Values.OrderBy(s => s.Item1).Select(s => s.Item2);

        // A raid team has its own window, so its members are not on the party panel.
        private List<(int Place, PlayerComponentBundle Member)> PanelMembers()
        {
            if (Raid != null || Count <= 1)
            {
                return [];
            }

            var members = MembersInJoiningOrder.ToList();
            lock (_placesLock)
            {
                return members
                    .Where(member => _places.ContainsKey(member.VisualId))
                    .Select(member => (Place: _places[member.VisualId], Member: member))
                    .OrderBy(entry => entry.Place)
                    .ToList();
            }
        }

        public List<PinitSubPacket> GenerateMemberList() =>
            PanelMembers().Select(entry => entry.Member.GenerateSubPinit(entry.Place)).ToList();

        public List<PstPacket> GeneratePst()
        {
            return PanelMembers().Select(entry => new PstPacket
            {
                Type = entry.Member.VisualType,
                VisualId = entry.Member.VisualId,
                GroupOrder = entry.Place,
                HpLeft = BarPercentages.PartyHp(entry.Member.Hp, entry.Member.MaxHp),
                MpLeft = BarPercentages.Mp(entry.Member.Mp, entry.Member.MaxMp),
                HpLoad = entry.Member.Hp,
                MpLoad = entry.Member.Mp,
                Race = entry.Member.Race,
                Gender = entry.Member.Gender,
                Morph = entry.Member.UseSp ? entry.Member.Morph : (short)0,
                Buffs = entry.Member.ShownBuffs()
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

            lock (_placesLock)
            {
                if (TryAdd(new Tuple<VisualType, long>(player.VisualType, player.VisualId),
                        new Tuple<int, PlayerComponentBundle>(Interlocked.Increment(ref _lastId), player)))
                {
                    _places[player.VisualId] = Enumerable.Range(FirstPlace, _places.Count + 1).Except(_places.Values).First();
                }
            }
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

            lock (_placesLock)
            {
                var removed = TryRemove(new Tuple<VisualType, long>(VisualType.Player, characterId), out _);
                _places.Remove(characterId);

                // A new leader moves to the leader's place, and the others stay where they are.
                if (LeaderId is { } leaderId)
                {
                    _places[leaderId] = FirstPlace;
                }

                return removed;
            }
        }
    }
}
