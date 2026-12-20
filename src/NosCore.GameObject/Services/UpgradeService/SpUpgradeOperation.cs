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

namespace NosCore.GameObject.Services.UpgradeService;

[UsedImplicitly]
public sealed class SpUpgradeOperation(IRandomProvider random,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : SpUpgradeOperationBase(random, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpNoProtection;

    public override NpcService? Service => NpcService.SpecialistCardUpgrade;

    protected override bool IsProtected => false;
}

[UsedImplicitly]
public sealed class SpUpgradeProtectedOperation(IRandomProvider random,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : SpUpgradeOperationBase(random, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpProtected;

    public override NpcService? Service => NpcService.SpecialistCardUpgrade;

    protected override bool IsProtected => true;
}

[UsedImplicitly]
public sealed class SpUpgradeProtected2Operation(IRandomProvider random,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : SpUpgradeOperationBase(random, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpProtected2;

    public override NpcService? Service => NpcService.SpecialistCardUpgrade;

    protected override bool IsProtected => true;
}
