//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.GambleService;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using System.Linq;

namespace NosCore.GameObject.Services.ProductionService
{
    // The product is a new piece without the upgrade level of the sacrificed one. Kept options stay bound to their owner.
    public class ChampionProductionService(IItemGenerationService itemProvider, IGambleService gamble, IRandomProvider random)
        : IChampionProductionService, ISingletonService
    {
        public bool IsChampionGear(ItemDto? item) =>
            item is { IsHeroic: true, ItemType: ItemType.Weapon or ItemType.Armor };

        public bool HasOptions(IItemInstance sacrificed) =>
            sacrificed is WearableInstance gear && EquipmentOptions.Of(gear).Count > 0;

        public IItemInstance Create(short itemVNum, short amount, IItemInstance sacrificed, bool keepsOptions)
        {
            // The real odds of each rarity are not known: these are the proportions of a bet that cannot fail.
            var rarity = gamble.PickRarity(random.NextDouble() * gamble.GetThreshold(1));
            var product = itemProvider.Create(itemVNum, amount, rarity);
            if (keepsOptions && product is WearableInstance made && sacrificed is WearableInstance gear)
            {
                made.ChangeOptions(EquipmentOptions.Of(gear).Select(option => option.CopyFor(made.Id)).ToList());
                made.ShellRarity = gear.ShellRarity;
                made.AppliedShellLevel = gear.AppliedShellLevel;
                made.ShellUpgrades = gear.ShellUpgrades?.ToList();
                made.IsShellDissolved = gear.IsShellDissolved;
                made.Runes = gear.Runes?.ToList();
                made.BoundCharacterId = gear.BoundCharacterId;
                made.IsRuneDamaged = gear.IsRuneDamaged;
                made.IsRuneDissolved = gear.IsRuneDissolved;
            }

            return product;
        }
    }
}
