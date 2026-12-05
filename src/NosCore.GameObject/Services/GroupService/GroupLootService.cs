//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Networking;
using NosCore.Packets;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.PathFinder.Interfaces;

namespace NosCore.GameObject.Services.GroupService
{
    // A drop belongs to its owner for the owner window. In a party the master's looting option
    // decides who else may take it: "Share as group" opens it to every member, "Loot in turn"
    // hands each drop to the next member near the kill.
    public sealed class GroupLootService(IClock clock, IHeuristic distanceCalculator) : IGroupLootService
    {
        private static readonly Duration OwnerWindow = Duration.FromSeconds(30);

        // No client data gives this distance; members further than this from the kill are skipped.
        private const int LootTurnRange = 50;

        public GroupSharingType GetSharingType(Group group) =>
            group.Leader is PlayerComponentBundle { GroupSharing: true }
                ? GroupSharingType.Everyone
                : GroupSharingType.ByOrder;

        public long AssignOwner(PlayerComponentBundle topDamageDealer, IAliveEntity victim)
        {
            var group = topDamageDealer.Group;
            if (!IsParty(group) || GetSharingType(group) == GroupSharingType.Everyone)
            {
                return topDamageDealer.CharacterId;
            }

            var world = victim.MapInstance.EcsWorld;
            var eligible = group.Values
                .OrderBy(s => s.Item1)
                .Select(s => s.Item2)
                .OfType<PlayerComponentBundle>()
                .Where(member => member.World == world && world.IsAlive(member.Handle)
                    && distanceCalculator.GetDistance((member.PositionX, member.PositionY),
                        (victim.PositionX, victim.PositionY)) <= LootTurnRange)
                .ToList();

            return eligible.Count == 0
                ? topDamageDealer.CharacterId
                : eligible[group.NextLootTurn() % eligible.Count].CharacterId;
        }

        public bool CanPickUp(PlayerComponentBundle picker, MapItemComponentBundle mapItem)
        {
            if (mapItem.OwnerId is not { } ownerId || ownerId == picker.CharacterId
                || mapItem.DroppedAt.Plus(OwnerWindow) <= clock.GetCurrentInstant())
            {
                return true;
            }

            var group = picker.Group;
            return IsParty(group) && group.IsMember(ownerId) && GetSharingType(group) == GroupSharingType.Everyone;
        }

        public async Task ChangeSharingAsync(PlayerComponentBundle player, bool shareAsGroup)
        {
            var group = player.Group;
            if (!IsParty(group))
            {
                player.GroupSharing = shareAsGroup;
                await player.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = shareAsGroup ? Game18NConstString.LootShareInGroup : Game18NConstString.LootInTurn
                });
                return;
            }

            if (!group.IsGroupLeader(player.CharacterId))
            {
                await player.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.CanNotChangeGroupMode });
                return;
            }

            player.GroupSharing = shareAsGroup;
            await group.SendPacketAsync(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = shareAsGroup ? Game18NConstString.ShareAsGroupChanged : Game18NConstString.LootInTurnChanged
            });
        }

        public Game18NConstString PickUpRefusal(PlayerComponentBundle picker, MapItemComponentBundle mapItem) =>
            mapItem.OwnerId is { } ownerId && IsParty(picker.Group) && picker.Group.IsMember(ownerId)
                ? Game18NConstString.ItemBelongsToGroup
                : Game18NConstString.UnableToPickUp;

        // Only the share-as-group holder is known; the loot-in-turn form of the line is not in any trace yet.
        public async Task AnnounceDropAsync(PlayerComponentBundle hunter, IAliveEntity victim, short vNum)
        {
            if (!IsParty(hunter.Group) || GetSharingType(hunter.Group) != GroupSharingType.Everyone)
            {
                return;
            }

            var line = new Sayi2Packet
            {
                VisualType = VisualType.Player,
                VisualId = null,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.GroupPriority,
                ArgumentType = 12,
                Game18NArguments = new Game18NArguments(2) { (int)vNum, (int)Game18NConstString.AllPartyMembers }
            };
            foreach (var member in hunter.PartyOn(victim.MapInstance.EcsWorld))
            {
                await member.SendPacketAsync(line);
            }
        }

        public async Task WelcomeAsync(PlayerComponentBundle joiner, bool formed, PlayerComponentBundle leader)
        {
            if (formed)
            {
                await leader.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.YouAreGroupLeader });
            }

            await joiner.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.JoinedParty });
            await joiner.SendPacketAsync(joiner.GenerateSayi(SayColorType.Yellow,
                GetSharingType(joiner.Group) == GroupSharingType.Everyone
                    ? Game18NConstString.LootShareInGroup
                    : Game18NConstString.LootInTurn));
        }

        private static bool IsParty(Group group) => group.Type == GroupType.Group && group.Count > 1;
    }
}
