//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.RuneRepairAnvil)]
    public sealed class RuneRepairHandler(IInventoryService inventoryService, IBattleStatsProvider battleStatsProvider)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            if (evt.FindTarget() is not { } target)
            {
                return;
            }

            if (target.ItemInstance is not WearableInstance { Runes.Count: > 0 } gear)
            {
                await evt.SendMessageAsync(Game18NConstString.OnlyUseOnDamagedWeapon);
                return;
            }

            if (!gear.IsRuneDamaged)
            {
                await evt.SendMessageAsync(Game18NConstString.WeaponIsntDamaged);
                return;
            }

            gear.IsRuneDamaged = false;
            await evt.ClientSession.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await evt.RefreshGearAsync(target, battleStatsProvider);
            await evt.SendMessageAsync(Game18NConstString.FixedDamagedWeapon);
        }
    }
}
