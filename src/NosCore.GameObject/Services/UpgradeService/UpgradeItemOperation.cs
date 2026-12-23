//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Data.Enumerations.Items;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Algorithm.EquipmentUpgradeService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.UpgradeService;

[UsedImplicitly]
public sealed class UpgradeItemOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        IEquipmentUpgradeService equipmentUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : EquipmentUpgradeOperationBase(inventoryService, random, playerActionLog, equipmentUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeItem;

    protected override bool IsProtected => false;
}

[UsedImplicitly]
public sealed class UpgradeItemProtectedOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        IEquipmentUpgradeService equipmentUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : EquipmentUpgradeOperationBase(inventoryService, random, playerActionLog, equipmentUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeItemProtected;

    public override NpcService? Service => NpcService.ProtectedEquipmentUpgrade;

    protected override bool IsProtected => true;
}

[UsedImplicitly]
public sealed class UpgradeItemGoldScrollOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        IEquipmentUpgradeService equipmentUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : EquipmentUpgradeOperationBase(inventoryService, random, playerActionLog, equipmentUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeItemGoldScroll;

    public override NpcService? Service => NpcService.GoldScrollEquipmentUpgrade;

    protected override bool IsProtected => true;

    protected override MaterialType ProtectionScroll => MaterialType.GoldenEquipmentProtectionScroll;

    protected override int GoldAndCellaDivisor => 2;
}
