//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ImprovementRules;
using System.Linq;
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
    // Takes the last carved rune back one level, once per carving.
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.RuneSolvent)]
    public sealed class RuneSolventHandler(IInventoryService inventoryService, IBattleStatsProvider battleStatsProvider)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            if (evt.FindTarget() is not { } target)
            {
                return;
            }

            var character = evt.ClientSession.Character;
            if (target.ItemInstance is not WearableInstance { Runes: { } runes } gear
                || runes.Find(r => r.IsNewest) is not { } newest)
            {
                await evt.SendMessageAsync(Game18NConstString.RuneSolventCannotBeUsed);
                return;
            }

            if (await evt.RefusesAsync(Improvement.DissolveRune, gear))
            {
                return;
            }

            gear.Runes = runes.Select(r => r == newest ? r with { Level = (byte)(r.Level - 1), IsNewest = false } : r)
                .Where(r => r.Level > 0)
                .ToList();
            gear.IsRuneDissolved = true;
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            await evt.RefreshGearAsync(target, battleStatsProvider);
            await evt.SendMessageAsync(Game18NConstString.RuneLevelReduced);
        }
    }
}
