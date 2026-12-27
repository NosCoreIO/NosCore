//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ImprovementRules;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.UpgradeService;

// The first costume keeps its effects and takes on the look of the second, which is destroyed.
[UsedImplicitly]
public sealed class CostumeFusionOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        List<UpgradeCostDto> costs, List<UpgradeCostMaterialDto> costMaterials)
    : UpgradeOperation(inventoryService, random, playerActionLog), IItemOpenedUpgradeOperation
{
    protected override Improvement Improvement => Improvement.FuseCostumes;

    public override UpgradePacketType Kind => UpgradePacketType.FusionItem;

    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.CostumeFusion;

    protected override bool AnnouncesResult => false;

    protected override Game18NConstString SuccessMessage => default;

    protected override Game18NConstString FailureMessage => default;

    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet) =>
        MayFuse(session, packet) ? null : [new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow }];

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet)
    {
        var inventory = session.Character.Inventory;
        if (packet.Slot2 is not { } slot2 || packet.InventoryType2 is not { } type2
            || LoadSource(session, packet) is not { } source
            || costs.FirstOrDefault(s => s.Kind == Kind) is not { } cost)
        {
            return null;
        }

        var fusionVNum = this.OpeningItem(session.Character)?.VNum ?? 0;
        return new UpgradeContext(
            Source: source,
            Target: inventory.LoadBySlotAndType(slot2, (NoscorePocketType)type2),
            GoldCost: cost.Gold,
            MaterialCosts: costMaterials.Where(s => s.UpgradeCostId == cost.UpgradeCostId)
                .Select(s => new MaterialCost(s.ItemVNum, s.Amount)).Append(new MaterialCost(fusionVNum, 1)).ToList());
    }

    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx) => UpgradeOutcome.Success;

    protected override void ApplySuccess(UpgradeContext ctx) =>
        ((WearableInstance)ctx.Source.ItemInstance).AppearanceVNum = ctx.RequiredTarget.ItemInstance.ItemVNum;

    protected override void ApplyFailure(ClientSession session, UpgradeContext ctx) { }

    protected override void ConsumeFixedSlots(ClientSession session, UpgradeContext ctx) =>
        InventoryService.RemoveItemAmountFromInventory(session.Character, 1, ctx.RequiredTarget.ItemInstanceId);

    protected override IEnumerable<IPacket> BuildPocketRefresh(UpgradeContext ctx, UpgradeOutcome outcome)
    {
        yield return ((InventoryItemInstance?)null).GeneratePocketChange(ctx.RequiredTarget.Type.ToPocketType(), ctx.RequiredTarget.Slot);
        yield return ctx.Source.GeneratePocketChange(ctx.Source.Type.ToPocketType(), ctx.Source.Slot);
    }

    // Two different costumes of the same kind, worn by the same sex, both limited or neither.
    private static bool MayFuse(ClientSession session, UpgradePacket packet) =>
        LoadSource(session, packet) is { Type: NoscorePocketType.Equipment, ItemInstance: WearableInstance { Item: var effects } } source
        && LoadTarget(session, packet) is { Type: NoscorePocketType.Equipment, ItemInstance: WearableInstance { Item: var design } } target
        && source.ItemInstanceId != target.ItemInstanceId
        && effects is { ItemType: ItemType.Fashion, EquipmentSlot: EquipmentType.CostumeSuit or EquipmentType.CostumeHat }
        && effects.EquipmentSlot == design.EquipmentSlot
        && effects.Sex == design.Sex
        && source.ItemInstance.IsLimited == target.ItemInstance.IsLimited;
}
