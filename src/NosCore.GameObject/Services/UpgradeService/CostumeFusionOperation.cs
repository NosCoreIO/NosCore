//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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
    public override UpgradePacketType Kind => UpgradePacketType.FusionItem;

    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.CostumeFusion;

    protected override bool AnnouncesResult => false;

    protected override Game18NConstString SuccessMessage => default;

    protected override Game18NConstString FailureMessage => default;

    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet)
    {
        if (LoadPair(session, packet) is not var (effects, design))
        {
            return [new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow }];
        }

        Game18NConstString? rejection =
            effects.AppearanceVNum is not null || design.AppearanceVNum is not null
                ? Game18NConstString.CannotUseItemWithChangedAppearance
                : effects.Item.ItemValidTime != 0 || design.Item.ItemValidTime != 0
                    ? Game18NConstString.BothMaterialsMustBePermanent
                    : effects.BoundCharacterId is null || design.BoundCharacterId is null
                        ? Game18NConstString.BothMaterialsMustBeBound
                        : null;
        return rejection is null ? null : new IPacket[]
        {
            I18NPackets.Msgi(MessageType.Default, rejection.Value),
            new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow },
        };
    }

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet)
    {
        var inventory = session.Character.Inventory;
        if (packet.Slot2 is not { } slot2 || packet.InventoryType2 is not { } type2
            || LoadSource(session, packet) is not { } source
            || costs.FirstOrDefault(s => s.Kind == Kind) is not { } cost)
        {
            return null;
        }

        var fusionVNum = inventory.Values.Select(i => i.ItemInstance.Item)
            .Where(i => i.Effect == ItemEffectType.CostumeFusion)
            .MinBy(i => i.VNum)?.VNum ?? 0;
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
    private static (WearableInstance Effects, WearableInstance Design)? LoadPair(ClientSession session,
        UpgradePacket packet)
    {
        if (packet.InventoryType2 is not { } designPocket || packet.Slot2 is not { } designSlot)
        {
            return null;
        }

        var inventory = session.Character.Inventory;
        var effects = LoadSource(session, packet);
        var design = inventory.LoadBySlotAndType(designSlot, (NoscorePocketType)designPocket);
        if (effects?.ItemInstance is not WearableInstance e || design?.ItemInstance is not WearableInstance d
            || effects.Type != NoscorePocketType.Equipment || design.Type != NoscorePocketType.Equipment
            || effects.ItemInstanceId == design.ItemInstanceId
            || e.Item.ItemType != ItemType.Fashion
            || e.Item.EquipmentSlot is not (EquipmentType.CostumeSuit or EquipmentType.CostumeHat)
            || e.Item.EquipmentSlot != d.Item.EquipmentSlot
            || e.Item.Sex != d.Item.Sex
            || e.IsLimited != d.IsLimited)
        {
            return null;
        }

        return (e, d);
    }
}
