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
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.SpecialistMedal)]
    public sealed class SpecialistMedalHandler(IInventoryService inventoryService, IOptions<WorldConfiguration> worldConfiguration)
    {
        private const int AdditionalPointsPerBasicPoint = 3;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            if (item.ItemType != ItemType.Special)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            var configuration = worldConfiguration.Value;

            if (character.SpPoint >= configuration.MaxSpPoints
                && character.SpAdditionPoint >= configuration.MaxAdditionalSpPoints)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotBeUsedExceedsCapacity));
                return;
            }

            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);

            character = session.Character;
            character.AddSpPoints(item.EffectValue, worldConfiguration);
            character.AddAdditionalSpPoints(item.EffectValue * AdditionalPointsPerBasicPoint, worldConfiguration);
            await session.SendPacketAsync(character.GenerateSpPoint(worldConfiguration));
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.BasicSpecialistPointsIncreased,
                4, item.EffectValue));
        }
    }
}
