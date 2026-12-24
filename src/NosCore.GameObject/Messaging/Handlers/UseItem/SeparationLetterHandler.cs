//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FriendService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.MarriageSeparation)]
    public sealed class SeparationLetterHandler(IBagTransferService bag, IFriendHub friendHub, IFriendListService friendList,
        IPubSubHub pubSubHub, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var itemInstance = evt.InventoryItem;
            var session = evt.ClientSession;
            var character = session.Character;
            if (!(await friendHub.GetFriendsAsync(character.CharacterId)).Any(f => f.RelationType == CharacterRelationType.Spouse))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantBeUsed));
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = character.GenerateUseItem(itemInstance.Type.ToPocketType(), itemInstance.Slot, 1, 0),
                    Question = Game18NConstString.AskSeparateSpouse
                });
                return;
            }

            long? separated = null;
            await bag.PayThenAsync(session, new Payment(Item: itemInstance), async () =>
            {
                separated = await friendHub.SeparateAsync(character.CharacterId);
                return separated != null;
            });
            if (separated is not { } spouseId)
            {
                return;
            }

            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SpouseSeparated));
            await friendList.RefreshAsync(character);
            if (sessionRegistry.GetSessionByCharacterId(spouseId)?.Character is { } spouse)
            {
                await friendList.RefreshAsync(spouse);
            }
            else
            {
                await pubSubHub.AnnounceAsync(new RelationsChangedData { CharacterId = spouseId });
            }
        }
    }
}
