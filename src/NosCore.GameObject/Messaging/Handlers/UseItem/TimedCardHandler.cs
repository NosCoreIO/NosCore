//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.AncelloansBlessing)]
    [OnItemEffect(ItemEffectType.GuardianAngelsBlessing)]
    [OnItemEffect(ItemEffectType.TimedCard)]
    [OnItemEffect(ItemEffectType.FairyBooster)]
    public sealed class TimedCardHandler(IInventoryService inventoryService, IBuffService buffService, ICardCatalog cardCatalog)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var session = evt.ClientSession;
            var character = session.Character;
            if (cardCatalog.GetItemCard(item.VNum) is not { } card)
            {
                return;
            }

            if (buffService.HasBuff(character, card.CardId))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantUseTwice));
                return;
            }

            if (item.Effect == ItemEffectType.FairyBooster
                && character.Inventory.LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear) == null)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NoFairyWithYou));
                return;
            }

            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);

            await buffService.ApplyStaticAsync(character, card, cardCatalog.GetCardBCards(card.CardId), card.StaticDuration(), item.VNum);
            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Green, Game18NConstString.EffectActivated, 2, item.VNum.ToString()));
        }
    }
}
