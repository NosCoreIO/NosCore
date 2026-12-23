//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.CuarryBankVipMedal)]
    public sealed class CuarryBankVipMedalHandler(IInventoryService inventoryService, IClock clock)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var itemInstance = evt.InventoryItem;
            var item = itemInstance.ItemInstance.Item;
            var session = evt.ClientSession;
            var character = session.Character;
            if (character.HasBankVip)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantUseTwice));
                return;
            }

            character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = character.CharacterId,
                ItemVNum = item.VNum,
                DateEnd = clock.GetCurrentInstant().Plus(Duration.FromDays(item.EffectValue)),
                StaticBonusType = StaticBonusType.CuarryBankVip
            });
            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Green, Game18NConstString.EffectActivated, 2, item.VNum.ToString()));

            await character.UseUpOneAsync(inventoryService, itemInstance);
        }
    }
}
