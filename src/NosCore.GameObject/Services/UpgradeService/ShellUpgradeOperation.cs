//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using NosCore.Algorithm.ShellUpgradeService;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Services.ShellUpgradeOptionService;

namespace NosCore.GameObject.Services.UpgradeService;

[UsedImplicitly]
public sealed class ShellUpgradeOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IShellUpgradeService shellUpgradeService,
        IShellUpgradeOptionService shellUpgradeOptions, IItemCatalog itemCatalog)
    : ShellUpgradeOperationBase(inventoryService, random, playerActionLog, shellUpgradeService, shellUpgradeOptions, itemCatalog)
{
    public override NpcService? Service => NpcService.ShellUpgrade;
}

[UsedImplicitly]
public sealed class ProtectedShellUpgradeOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IShellUpgradeService shellUpgradeService,
        IShellUpgradeOptionService shellUpgradeOptions, IItemCatalog itemCatalog)
    : ShellUpgradeOperationBase(inventoryService, random, playerActionLog, shellUpgradeService, shellUpgradeOptions, itemCatalog), IItemOpenedUpgradeOperation
{
    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    public short? WindowArgument => 1;

    protected override ShellScroll? Scroll { get; } = new(MaterialType.ShellProtectionScroll);

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.ShellProtectionScroll;
}

[UsedImplicitly]
public sealed class PowerfulProtectedShellUpgradeOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IShellUpgradeService shellUpgradeService,
        IShellUpgradeOptionService shellUpgradeOptions, IItemCatalog itemCatalog)
    : ShellUpgradeOperationBase(inventoryService, random, playerActionLog, shellUpgradeService, shellUpgradeOptions, itemCatalog), IItemOpenedUpgradeOperation
{
    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    public short? WindowArgument => 1;

    public short SecondWindowArgument => 120;

    protected override ShellScroll? Scroll { get; } = new(MaterialType.PowerfulShellProtectionScroll, SuccessBonus: 3, SparedMaterialsChance: 0.5, GoldPercent: 50);

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.PowerfulShellProtectionScroll;
}

[UsedImplicitly]
public sealed class DivineShellUpgradeOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IShellUpgradeService shellUpgradeService,
        IShellUpgradeOptionService shellUpgradeOptions, IItemCatalog itemCatalog)
    : ShellUpgradeOperationBase(inventoryService, random, playerActionLog, shellUpgradeService, shellUpgradeOptions, itemCatalog), IItemOpenedUpgradeOperation
{
    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    public short? WindowArgument => 1;

    public short SecondWindowArgument => 121;

    protected override ShellScroll? Scroll { get; } = new(MaterialType.DivineShellUpgradeScroll, SuccessBonus: 100);

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.DivineShellUpgradeScroll;
}
