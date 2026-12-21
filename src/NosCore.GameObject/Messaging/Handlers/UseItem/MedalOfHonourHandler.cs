//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.MedalOfHonour)]
    public sealed class MedalOfHonourHandler(IInventoryService inventoryService, IPenaltyService penaltyService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            if (item.ItemType != ItemType.Special || item.EffectValue <= 0)
            {
                return;
            }

            var character = evt.ClientSession.Character;
            // A medal used while reputation is blocked would be spent for nothing, so it stays in the bag.
            if (!await character.MayGainReputationAsync(penaltyService))
            {
                return;
            }

            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await character.SetReputationAsync(character.Reputation + item.EffectValue);
        }
    }
}
