//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Services.RuneService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.UpgradeService;

[UsedImplicitly]
public sealed class RuneCarvingOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IRuneCarvingService runeCarvingService,
        IRuneEffectService runeEffects, IItemCatalog itemCatalog)
    : RuneCarvingOperationBase(inventoryService, random, playerActionLog, runeCarvingService, runeEffects, itemCatalog)
{
    public override UpgradePacketType Kind => UpgradePacketType.CarveRune;

    public override NpcService? Service => NpcService.RuneCarving;
}

[UsedImplicitly]
public sealed class PremiumFortuneRuneCarvingOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IRuneCarvingService runeCarvingService,
        IRuneEffectService runeEffects, IItemCatalog itemCatalog)
    : RuneCarvingOperationBase(inventoryService, random, playerActionLog, runeCarvingService, runeEffects, itemCatalog), IItemOpenedUpgradeOperation
{
    public override UpgradePacketType Kind => UpgradePacketType.CarveRunePremiumFortune;

    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    public short? WindowArgument => null;

    protected override RuneScroll? Scroll { get; } = new(MaterialType.PremiumFortuneRuneScroll, ItemEffectType.PremiumFortuneRuneScroll, SuccessBonus: 2, PowerBonus: 5);

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.PremiumFortuneRuneScroll;
}

[UsedImplicitly]
public sealed class FortuneRuneCarvingOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IRuneCarvingService runeCarvingService,
        IRuneEffectService runeEffects, IItemCatalog itemCatalog)
    : RuneCarvingOperationBase(inventoryService, random, playerActionLog, runeCarvingService, runeEffects, itemCatalog), IItemOpenedUpgradeOperation
{
    public override UpgradePacketType Kind => UpgradePacketType.CarveRuneFortune;

    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    public short? WindowArgument => null;

    protected override RuneScroll? Scroll { get; } = new(MaterialType.FortuneRuneScroll, ItemEffectType.FortuneRuneScroll, SuccessBonus: 0, PowerBonus: 5);

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.FortuneRuneScroll;
}

[UsedImplicitly]
public sealed class PremiumRuneCarvingOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IRuneCarvingService runeCarvingService,
        IRuneEffectService runeEffects, IItemCatalog itemCatalog)
    : RuneCarvingOperationBase(inventoryService, random, playerActionLog, runeCarvingService, runeEffects, itemCatalog), IItemOpenedUpgradeOperation
{
    public override UpgradePacketType Kind => UpgradePacketType.CarveRunePremium;

    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    public short? WindowArgument => null;

    protected override RuneScroll? Scroll { get; } = new(MaterialType.PremiumRuneScroll, ItemEffectType.PremiumRuneScroll, SuccessBonus: 30, PowerBonus: 5, GoldPercent: 50);

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.PremiumRuneScroll;
}
