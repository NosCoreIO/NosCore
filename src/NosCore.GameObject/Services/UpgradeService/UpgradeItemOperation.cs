//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Data.Enumerations.Items;
using JetBrains.Annotations;
using NosCore.Algorithm.EquipmentUpgradeService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Services.UpgradeService;

[UsedImplicitly]
public sealed class UpgradeItemOperation(IRandomProvider random,
        IEquipmentUpgradeService equipmentUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : EquipmentUpgradeOperationBase(random, equipmentUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeItem;

    protected override bool IsProtected => false;
}

[UsedImplicitly]
public sealed class UpgradeItemProtectedOperation(IRandomProvider random,
        IEquipmentUpgradeService equipmentUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : EquipmentUpgradeOperationBase(random, equipmentUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeItemProtected;

    protected override bool IsProtected => true;
}

[UsedImplicitly]
public sealed class UpgradeItemGoldScrollOperation(IRandomProvider random,
        IEquipmentUpgradeService equipmentUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : EquipmentUpgradeOperationBase(random, equipmentUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeItemGoldScroll;

    protected override bool IsProtected => true;

    protected override MaterialType ProtectionScroll => MaterialType.GoldenEquipmentProtectionScroll;

    protected override int GoldAndCellaDivisor => 2;
}
