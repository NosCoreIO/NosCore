//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.PetBasketUpgrade)]
    [OnItemEffect(ItemEffectType.PermanentPetBasket)]
    [OnItemEffect(ItemEffectType.PetBackpackUpgrade)]
    [OnItemEffect(ItemEffectType.PermanentPartnerBackpack)]
    public sealed class PetBasketHandler(IInventoryService inventoryService, IClock clock, IPersonalWarehouseService warehouseService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var itemInstance = evt.InventoryItem;
            var effect = itemInstance.ItemInstance.Item.Effect;
            var bonus = effect switch
            {
                ItemEffectType.PetBasketUpgrade => StaticBonusType.PetBasket,
                ItemEffectType.PermanentPetBasket => StaticBonusType.PetBasket,
                ItemEffectType.PetBackpackUpgrade => StaticBonusType.PetBackPack,
                ItemEffectType.PermanentPartnerBackpack => StaticBonusType.PetBackPack,
                _ => (StaticBonusType?)null,
            };
            if (bonus == null)
            {
                return;
            }

            var session = evt.ClientSession;
            if (session.Character.StaticBonusList.Any(s => s.StaticBonusType == bonus.Value))
            {
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Green, Game18NConstString.NotInPair));
                return;
            }

            session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = session.Character.CharacterId,
                ItemVNum = itemInstance.ItemInstance.Item.VNum,
                DateEnd = itemInstance.ItemInstance.Item.EffectValue == 0
                    ? null
                    : clock.GetCurrentInstant().Plus(Duration.FromDays(itemInstance.ItemInstance.Item.EffectValue)),
                StaticBonusType = bonus.Value
            });

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Green, Game18NConstString.EffectActivated, 2, itemInstance.ItemInstance.Item.VNum.ToString()));
            await session.Character.UseUpOneAsync(inventoryService, itemInstance);

            await session.SendPacketAsync(session.Character.GenerateExts(inventoryService));
            await warehouseService.SendCarriedStoragesAsync(session);
        }
    }
}
