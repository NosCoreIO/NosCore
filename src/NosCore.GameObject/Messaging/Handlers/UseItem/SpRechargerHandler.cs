//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Options;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemType(ItemType.Special)]
    public sealed class SpRechargerHandler(IInventoryService inventoryService, IOptions<WorldConfiguration> worldConfiguration, IBuffService buffService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            if (item.Effect < ItemEffectType.DroppedSpRecharger
                || item.Effect > ItemEffectType.CraftedSpRecharger)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            var configuration = worldConfiguration.Value;
            var basic = item.Effect == ItemEffectType.CraftedSpRecharger;
            if (basic ? character.SpPoint >= configuration.MaxSpPoints
                    : character.SpAdditionPoint >= configuration.MaxAdditionalSpPoints)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotBeUsedExceedsCapacity));
                return;
            }

            var itemInstance = evt.InventoryItem;
            await character.UseUpOneAsync(inventoryService, itemInstance);

            character = session.Character;
            var points = itemInstance.ItemInstance.Item.EffectValue;
            if (basic)
            {
                character.AddSpPoints(points, worldConfiguration);
            }
            else
            {
                character.AddAdditionalSpPoints(points, worldConfiguration);
            }

            await session.SendPacketAsync(character.GenerateSpPoint(worldConfiguration));
            await session.SendPacketAsync(basic
                ? I18NPackets.Msgi(MessageType.Default, Game18NConstString.AddedTenThousandSpecialistPoint)
                : I18NPackets.Msgi(MessageType.Default, Game18NConstString.ReceiveSpecialistPoints, 4, points));
            if (item.RemovesDebuffsUpToLevel > 0)
            {
                await buffService.RemoveBadAsync(character, item.RemovesDebuffsUpToLevel);
            }

            await character.HealAsync(buffService, item.RestoresAllHp ? character.MaxHp : character.MaxHp * item.RestoresPercent / 100,
                item.RestoresAllMp ? character.MaxMp : character.MaxMp * item.RestoresPercent / 100);
        }
    }
}
