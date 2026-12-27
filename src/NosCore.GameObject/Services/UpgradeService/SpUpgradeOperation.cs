//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Data.Enumerations.Items;
using JetBrains.Annotations;
using NosCore.Algorithm.SpUpgradeService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.UpgradeService;

[UsedImplicitly]
public sealed class SpUpgradeOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : SpUpgradeOperationBase(inventoryService, random, playerActionLog, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpNoProtection;

    public override NpcService? Service => NpcService.SpecialistCardUpgrade;

    protected override bool IsProtected => false;
}

[UsedImplicitly]
public sealed class SpUpgradeProtectedOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : SpUpgradeOperationBase(inventoryService, random, playerActionLog, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpProtected;

    public override NpcService? Service => NpcService.LowerProtectedSpecialistCardUpgrade;

    protected override bool IsProtected => true;
}

[UsedImplicitly]
public sealed class SpUpgradeProtected2Operation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : SpUpgradeOperationBase(inventoryService, random, playerActionLog, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpProtected2;

    public override NpcService? Service => NpcService.HigherProtectedSpecialistCardUpgrade;

    protected override bool IsProtected => true;
}

[UsedImplicitly]
public sealed class SpUpgradeDragonProtectedOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : SpUpgradeOperationBase(inventoryService, random, playerActionLog, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpDragonProtected;

    public override NpcService? Service => NpcService.DragonProtectedSpecialistCardUpgrade;

    protected override bool IsProtected => true;
}
