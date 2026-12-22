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
public sealed class FairyUpgradeOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IFairyUpgradeService fairyUpgradeService,
        IFairyOptionService fairyOptionService, IShellOptionService shellOptionService, IItemCatalog itemCatalog)
    : FairyUpgradeOperationBase(inventoryService, random, playerActionLog, fairyUpgradeService, fairyOptionService, shellOptionService, itemCatalog)
{
    public override NpcService? Service => NpcService.FairyUpgrade;

    protected override bool IsProtected => false;
}

[UsedImplicitly]
public sealed class ProtectedFairyUpgradeOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IFairyUpgradeService fairyUpgradeService,
        IFairyOptionService fairyOptionService, IShellOptionService shellOptionService, IItemCatalog itemCatalog)
    : FairyUpgradeOperationBase(inventoryService, random, playerActionLog, fairyUpgradeService, fairyOptionService, shellOptionService, itemCatalog), IItemOpenedUpgradeOperation
{
    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    public short? WindowArgument => 1;

    protected override bool IsProtected => true;

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.FairyProtectionScroll;
}
