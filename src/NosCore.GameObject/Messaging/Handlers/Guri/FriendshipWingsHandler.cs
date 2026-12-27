//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapEntryService;
using NosCore.GameObject.Services.SubscriberCacheService;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    // Argument 1 is the friend list's Go button; argument 2 comes back after the delay bar. Spouses travel without wings.
    [UsedImplicitly]
    [OnGuri(GuriPacketType.FriendshipWings)]
    public sealed class FriendshipWingsHandler(IInventoryService inventoryService, IFriendHub friendHub, ISessionRegistry sessionRegistry,
        IMapChangeService mapChangeService, IClock clock, IMapEntryService mapEntryService, ISubscriberCacheService subscriberCache)
    {
        private const int Request = 1;
        private const int Travel = 2;

        [UsedImplicitly]
        public async Task Handle(GuriPacketReceivedEvent evt)
        {
            var packet = evt.Packet;
            if ((packet.Argument != Request && packet.Argument != Travel)
                || packet.VisualId is not { } friendId)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            var relation = (await friendHub.GetFriendsAsync(character.CharacterId)).FirstOrDefault(f => f.CharacterId == friendId)?.RelationType;
            var needsWings = relation != CharacterRelationType.Spouse;
            var wings = needsWings
                ? character.Inventory.Values.FirstOrDefault(i => i.ItemInstance.Item.Effect == ItemEffectType.FriendshipWings)
                : null;
            if (needsWings && wings == null)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NoFriendshipWings));
                return;
            }

            if (relation is not (CharacterRelationType.Friend or CharacterRelationType.Spouse))
            {
                return;
            }

            if (packet.Argument == Request)
            {
                await character.StartDelayAsync(new DelayPacket
                {
                    Delay = 3000,
                    Type = DelayPacketType.InUse,
                    Packet = new ClientGuriPacket
                    {
                        Type = GuriPacketType.FriendshipWings,
                        Argument = Travel,
                        VisualId = friendId
                    }
                }, friendId, clock.GetCurrentInstant());
                return;
            }

            if (!character.TryCompleteDelay(DelayPacketType.InUse, friendId, clock.GetCurrentInstant()))
            {
                return;
            }

            if (!sessionRegistry.TryGetCharacter(friendId, out var friend))
            {
                var onAnotherChannel = await subscriberCache.FindAsync(s => s.ConnectedCharacter?.Id == friendId) != null;
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, onAnotherChannel
                    ? Game18NConstString.FriendInDifferentPlace
                    : Game18NConstString.YourFriendIsOffline));
                return;
            }

            if (!character.MapInstance.Kind.IsOpenWorld)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanOnlyMoveOnGeneralField));
                return;
            }

            if (!friend.MapInstance.Kind.IsOpenWorld)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotMoveBecauseFriendNotOnGeneralField));
                return;
            }

            if (friend.MapInstance.IsAct4 && friend.Faction != character.Faction)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CanNotBeUsedHere));
                return;
            }

            var (mapId, x, y) = (friend.MapId, friend.PositionX, friend.PositionY);
            if (!await mapEntryService.CanEnterAsync(session, mapId))
            {
                return;
            }

            if (wings != null)
            {
                await character.UseUpOneAsync(inventoryService, wings);
            }

            await mapChangeService.ChangeMapAsync(session, mapId, x, y);
        }
    }
}
