//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.PassiveSkillBook)]
    public sealed class PassiveSkillBookHandler(IInventoryService inventoryService, ISkillService skillService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var character = evt.ClientSession.Character;
            if (await skillService.LearnFromBookAsync(character, (short)item.EffectValue, item.LevelMinimum))
            {
                await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            }
        }
    }
}
