//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ItemGenerationService;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using JetBrains.Annotations;
using NosCore.Algorithm.SpUpgradeService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.UpgradeService;

// An event card is upgraded in a window its own scroll opens, and the scroll is the only thing
// the attempt costs. The odds are the ones of a plain card upgrade.
public abstract class EventSpUpgradeOperationBase(IInventoryService inventoryService,
    IRandomProvider random, IPlayerActionLogService playerActionLog,
    ISpUpgradeService spUpgradeService,
    IItemCatalog itemCatalog,
    IUpgradeAnnouncementService announcements,
    IFamilyLogService familyLog)
    : SpUpgradeOperationBase(inventoryService, random, playerActionLog, spUpgradeService, itemCatalog, announcements, familyLog), IItemOpenedUpgradeOperation
{
    private short ScrollVNum => ItemCatalog.GetItemsWithEffect(ItemEffectType.EventSpUpgradeScroll)
        .FirstOrDefault(i => i.EffectValue == (int)Kind)?.VNum ?? 0;

    public bool IsOpenedBy(ItemDto item) => IsFor(item, ItemEffectType.EventSpUpgradeScroll);

    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    protected override bool IsProtected => false;

    protected override bool Accepts(SpecialistInstance card) => IsFor(card.Item, ItemEffectType.EventSpecialist);

    protected override double SuccessRate(byte upgrade) => Rates.GetEventSuccessRate(upgrade);

    // The window names a chance to succeed and one to fail, and no destroyed soul.
    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx) =>
        base.DetermineOutcome(roll, ctx) is var outcome && outcome == UpgradeOutcome.Destroyed ? UpgradeOutcome.Failure : outcome;

    private bool IsFor(ItemDto item, ItemEffectType effect) => item.Effect == effect && item.EffectValue == (int)Kind;

    protected override long GoldCost(SpecialistInstance card) => 0;

    protected override IReadOnlyList<MaterialCost> MaterialCosts(SpecialistInstance card) =>
        new[] { new MaterialCost(ScrollVNum, 1) };

    protected override Game18NConstString? MissingMaterial(ClientSession session, SpecialistInstance card) =>
        session.Character.Inventory.CountItem(ScrollVNum) < 1
            ? Game18NConstString.NotEnoughIngredients
            : null;
}

[UsedImplicitly]
public sealed class ChickenSpUpgradeOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : EventSpUpgradeOperationBase(inventoryService, random, playerActionLog, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpChiken;
}

[UsedImplicitly]
public sealed class PyjamaSpUpgradeOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : EventSpUpgradeOperationBase(inventoryService, random, playerActionLog, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpPyjama;
}

[UsedImplicitly]
public sealed class JajamaruSpUpgradeOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : EventSpUpgradeOperationBase(inventoryService, random, playerActionLog, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpJajamaru;
}

[UsedImplicitly]
public sealed class PirateSpUpgradeOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : EventSpUpgradeOperationBase(inventoryService, random, playerActionLog, spUpgradeService, itemCatalog, announcements, familyLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpPirate;
}
