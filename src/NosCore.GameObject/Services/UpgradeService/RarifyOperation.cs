//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.GambleService;
using NosCore.Algorithm.RarityPointService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Data.Enumerations.Items;
using System.Collections.Generic;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.ShellUpgradeOptionService;

namespace NosCore.GameObject.Services.UpgradeService;

[UsedImplicitly]
public sealed class RarifyOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        IRarityPointService rarityPoints, List<UpgradeCostDto> costs, List<UpgradeCostMaterialDto> costMaterials,
        IGambleService gamble, IItemCatalog itemCatalog, IShellUpgradeOptionService shellOptions, IChampionOptionService championOptions)
    : RarifyOperationBase(inventoryService, random, playerActionLog, rarityPoints, costs, costMaterials, gamble, itemCatalog, shellOptions, championOptions)
{
    public override UpgradePacketType Kind => UpgradePacketType.RarifyItem;

    protected override bool IsProtected => false;
}

[UsedImplicitly]
public sealed class RarifyProtectedOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        IRarityPointService rarityPoints, List<UpgradeCostDto> costs, List<UpgradeCostMaterialDto> costMaterials,
        IGambleService gamble, IItemCatalog itemCatalog, IShellUpgradeOptionService shellOptions, IChampionOptionService championOptions)
    : RarifyOperationBase(inventoryService, random, playerActionLog, rarityPoints, costs, costMaterials, gamble, itemCatalog, shellOptions, championOptions)
{
    public override UpgradePacketType Kind => UpgradePacketType.RarifyItemProtected;

    public override NpcService? Service => NpcService.ProtectedEquipmentRarify;

    protected override bool IsProtected => true;
}
