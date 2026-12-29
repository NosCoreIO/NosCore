//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BroadcastService;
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
using NosCore.Shared.Enumerations;
using NosCore.PathFinder.Interfaces;

namespace NosCore.GameObject.Services.GroupService
{
    // A drop belongs to its owner for the owner window. In a party the master's looting option
    // decides who else may take it: "Share as group" opens it to every member, "Loot in turn"
    // hands each drop to the next member near the kill.
    public sealed class GroupLootService(IClock clock, IHeuristic distanceCalculator, ISessionRegistry sessionRegistry) : IGroupLootService
    {
        private static readonly Duration OwnerWindow = Duration.FromSeconds(30);

        // No client data gives this distance; members further than this from the kill are skipped.
        private const int LootTurnRange = 50;

        public GroupSharingType GetSharingType(Group group) =>
            group.Leader is { GroupSharing: true }
                ? GroupSharingType.Everyone
                : GroupSharingType.ByOrder;

        public PlayerComponentBundle AssignOwner(PlayerComponentBundle lootOwner, IAliveEntity victim)
        {
            var group = lootOwner.Group;
            if (!IsParty(group) || GetSharingType(group) == GroupSharingType.Everyone)
            {
                return lootOwner;
            }

            var world = victim.MapInstance.EcsWorld;
            var eligible = group.MembersInJoiningOrder
                .Where(member => member.World == world && world.IsAlive(member.Entity)
                    && distanceCalculator.GetDistance((member.PositionX, member.PositionY),
                        (victim.PositionX, victim.PositionY)) <= LootTurnRange)
                .ToList();

            return eligible.Count == 0
                ? lootOwner
                : eligible[group.NextLootTurn() % eligible.Count];
        }

        public bool LootsAsParty(PlayerComponentBundle lootOwner) =>
            IsParty(lootOwner.Group) && GetSharingType(lootOwner.Group) == GroupSharingType.Everyone;

        public bool CanPickUp(PlayerComponentBundle picker, MapItemComponentBundle mapItem)
        {
            if (mapItem.OwnerId is not { } ownerId || ownerId == picker.CharacterId
                || mapItem.DroppedAt.Plus(OwnerWindow) <= clock.GetCurrentInstant())
            {
                return true;
            }

            return mapItem.PartyLoot && IsParty(picker.Group) && picker.Group.IsMember(ownerId);
        }

        public async Task ChangeSharingAsync(PlayerComponentBundle player, bool shareAsGroup)
        {
            var group = player.Group;
            if (!IsParty(group))
            {
                player.GroupSharing = shareAsGroup;
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, shareAsGroup ? Game18NConstString.LootShareInGroup : Game18NConstString.LootInTurn));
                return;
            }

            if (!group.IsGroupLeader(player.CharacterId))
            {
                await player.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CanNotChangeGroupMode));
                return;
            }

            player.GroupSharing = shareAsGroup;
            await group.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, shareAsGroup ? Game18NConstString.ShareAsGroupChanged : Game18NConstString.LootInTurnChanged));
        }

        public Game18NConstString PickUpRefusal(PlayerComponentBundle picker, MapItemComponentBundle mapItem) =>
            mapItem.OwnerId is { } ownerId && IsParty(picker.Group) && picker.Group.IsMember(ownerId)
                ? Game18NConstString.ItemBelongsToGroup
                : Game18NConstString.UnableToPickUp;

        public async Task AnnounceDropAsync(PlayerComponentBundle owner, MapItemComponentBundle drop)
        {
            var group = owner.Group;
            if (!IsParty(group))
            {
                return;
            }

            var shared = drop.PartyLoot;
            var line = new Sayi2Packet
            {
                VisualType = VisualType.Player,
                VisualId = null,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.GroupPriority,
                ArgumentType = (short)(shared ? 12 : 7),
                Game18NArguments = new Game18NArguments(2)
                {
                    (int)drop.VNum, shared ? (int)Game18NConstString.AllPartyMembers : owner.Name
                }
            };
            await sessionRegistry.BroadcastPacketAsync(group.MembersInJoiningOrder, line);
        }

        public async Task WelcomeAsync(PlayerComponentBundle joiner, bool formed, PlayerComponentBundle leader)
        {
            if (formed)
            {
                await leader.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.YouAreGroupLeader));
            }

            await joiner.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.JoinedParty));
            await joiner.SendPacketAsync(joiner.GenerateSayi(SayColorType.Yellow,
                GetSharingType(joiner.Group) == GroupSharingType.Everyone
                    ? Game18NConstString.LootShareInGroup
                    : Game18NConstString.LootInTurn));
        }

        private static bool IsParty(Group group) => group.Type == GroupType.Group && group.Count > 1;
    }
}
