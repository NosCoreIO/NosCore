//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.InventoryUpgrade)]
    [OnItemEffect(ItemEffectType.PermanentInventoryUpgrade)]
    [OnItemEffect(ItemEffectType.InventoryTicketUpgrade)]
    [OnItemEffect(ItemEffectType.PermanentInventoryTicketUpgrade)]
    [OnItemEffect(ItemEffectType.RaidInventoryUpgrade)]
    [OnItemEffect(ItemEffectType.PetBasketUpgrade)]
    [OnItemEffect(ItemEffectType.PermanentPetBasket)]
    [OnItemEffect(ItemEffectType.PetBackpackUpgrade)]
    [OnItemEffect(ItemEffectType.PermanentPartnerBackpack)]
    public sealed class StorageUpgradeHandler(IInventoryService inventoryService, IClock clock, IPersonalWarehouseService warehouseService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            StaticBonusType? upgrade = item.Effect switch
            {
                ItemEffectType.InventoryUpgrade or ItemEffectType.PermanentInventoryUpgrade => StaticBonusType.BackPack,
                ItemEffectType.InventoryTicketUpgrade or ItemEffectType.PermanentInventoryTicketUpgrade => StaticBonusType.InventoryTicketUpgrade,
                ItemEffectType.RaidInventoryUpgrade => StaticBonusType.RaidInventoryUpgrade,
                ItemEffectType.PetBasketUpgrade or ItemEffectType.PermanentPetBasket => StaticBonusType.PetBasket,
                ItemEffectType.PetBackpackUpgrade or ItemEffectType.PermanentPartnerBackpack => StaticBonusType.PetBackPack,
                _ => null,
            };
            if (upgrade is not { } bonus)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            if (bonus == StaticBonusType.BackPack
                && (character.HasStaticBonus(StaticBonusType.MedalOfErenia) || character.HasStaticBonus(StaticBonusType.AdventurersMedal)))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotWithKnapsack));
                return;
            }

            if (character.HasStaticBonus(bonus))
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Green, Game18NConstString.NotInPair));
                return;
            }

            character.AddStaticBonus(bonus, item,
                item.EffectValue == 0 ? null : clock.GetCurrentInstant().Plus(Duration.FromDays(item.EffectValue)));
            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Green, Game18NConstString.EffectActivated, 2, item.VNum.ToString()));
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await session.SendPacketAsync(character.GenerateExts(inventoryService));
            if (bonus is StaticBonusType.PetBasket or StaticBonusType.PetBackPack)
            {
                await warehouseService.SendCarriedStoragesAsync(session);
            }
        }
    }
}
