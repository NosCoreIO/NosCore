//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.FairyUpgradeService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FairyOptionService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.UpgradeService;

[UsedImplicitly]
public sealed class FairyEnchantmentOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IFairyUpgradeService fairyUpgradeService,
        IFairyOptionService fairyOptionService, IItemCatalog itemCatalog)
    : FairyEnchantmentOperationBase(inventoryService, random, playerActionLog, fairyUpgradeService, fairyOptionService, itemCatalog)
{
    public override NpcService? Service => NpcService.FairyEnchantment;

    protected override MaterialType Converter => MaterialType.FairyConverter;
}

[UsedImplicitly]
public sealed class ConverterFairyEnchantmentOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IFairyUpgradeService fairyUpgradeService,
        IFairyOptionService fairyOptionService, IItemCatalog itemCatalog)
    : FairyEnchantmentOperationBase(inventoryService, random, playerActionLog, fairyUpgradeService, fairyOptionService, itemCatalog), IItemOpenedUpgradeOperation
{
    public override NpcDialogWindow Window => NpcDialogWindow.FairyConverter;

    protected override MaterialType Converter => MaterialType.FairyConverter;

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.FairyConverter;
}

[UsedImplicitly]
public sealed class SelectiveFairyEnchantmentOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IFairyUpgradeService fairyUpgradeService,
        IFairyOptionService fairyOptionService, IItemCatalog itemCatalog)
    : FairyEnchantmentOperationBase(inventoryService, random, playerActionLog, fairyUpgradeService, fairyOptionService, itemCatalog), IItemOpenedUpgradeOperation
{
    public override NpcDialogWindow Window => NpcDialogWindow.FairyEffectSelection;

    // Any argument past 1000 makes the window ask which option to keep.
    public short? WindowArgument => 1001;

    protected override MaterialType Converter => MaterialType.FairyEffectSelectionScroll;

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.FairyEffectSelectionScroll;

    protected override EquipmentOptionDto? KeptOption(WearableInstance fairy, UpgradePacket packet) =>
        packet.KeptOption is > 0 and var place && fairy.OptionsNewestFirst().ElementAtOrDefault(place - 1) is { IsLocked: false } option
            ? option
            : null;
}
