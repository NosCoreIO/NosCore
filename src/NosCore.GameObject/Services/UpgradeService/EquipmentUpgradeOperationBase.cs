//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ImprovementRules;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Data.Enumerations.Items;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Algorithm.EquipmentUpgradeService;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.UpgradeService;

// One roll against the item's upgrade level: the top of the range succeeds, the bottom fixes the
// item at its level, and what is left fails. A failure destroys the item unless a scroll is
// spent, in which case the item is kept and not fixed.
//
// A worn Amulet of Reinforcement lets a fixed item be upgraded again, spending one of its uses per
// attempt; a success releases the fixed level. It does not protect against destruction. The amulets
// for fixed-level weapons and for reinforced equipment do the same for weapons or armour only.
public abstract class EquipmentUpgradeOperationBase(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        IEquipmentUpgradeService equipmentUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : UpgradeOperation(inventoryService, random, playerActionLog)
{
    protected override Improvement Improvement => Improvement.UpgradeEquipment;

    // Every player is told of an item reaching this level or above.
    private const byte AnnouncedFrom = 10;

    // The family history records an item reaching this level or above.
    private const byte FamilyLoggedFrom = 5;

    public override NpcService? Service => NpcService.EquipmentUpgrade;

    protected abstract bool IsProtected { get; }

    public override MaterialType? WindowScroll => IsProtected ? ProtectionScroll : null;

    protected override ShopContType? RepeatedAs => ShopContType.EquipmentUpgrade;

    protected virtual MaterialType ProtectionScroll => MaterialType.EquipmentProtectionScroll;

    protected virtual int GoldAndCellaDivisor => 1;

    protected override Game18NConstString SuccessMessage => Game18NConstString.UpgradeSuccessful;

    // Unprotected failure: the item was destroyed. Protected failure uses ProtectedSaveMessage
    // below; we reserve FailureMessage for the unprotected destruction path.
    protected override Game18NConstString FailureMessage => Game18NConstString.UpgradeFailed;

    // Fixed is the distinct upfix-band outcome (IsFixed=true, item preserved but locked).
    protected override Game18NConstString FixedMessage => Game18NConstString.ItemFixedLevel;

    // ProtectedSave: scroll absorbed a failure roll. The say and msg differ, so SayMessageFor is
    // overridden below; this is the "item saved" copy used in the dialog.
    protected override Game18NConstString ProtectedSaveMessage => Game18NConstString.ItemSurvivedWithProtection;

    // Say vs Msg split for ProtectedSave: say = "scroll used", msg = "item saved".
    protected override Game18NConstString SayMessageFor(UpgradeOutcome outcome) =>
        outcome == UpgradeOutcome.ProtectedSave
            ? Game18NConstString.ProtectionScrollUsed
            : base.SayMessageFor(outcome);

    // The client sends a maxed or fixed item anyway, so each is refused with its line instead of silence.
    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet)
    {
        var source = LoadSource(session, packet);
        if (source?.ItemInstance is WearableInstance top && IsWeaponOrArmor(top)
            && top.Upgrade >= equipmentUpgradeService.MaxUpgrade)
        {
            return new IPacket[]
            {
                I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotUpgraded),
                new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow },
            };
        }

        if (source?.ItemInstance is not WearableInstance wearable || wearable.IsFixed != true
            || WornReinforcementAmulet(session, wearable) is not null)
        {
            return null;
        }
        return new IPacket[]
        {
            session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ItemFixedLevel),
            new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow },
        };
    }

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet)
    {
        var source = LoadSource(session, packet);
        if (source?.ItemInstance is not WearableInstance wearable || !IsWeaponOrArmor(wearable))
        {
            return null;
        }

        if (wearable.Upgrade >= equipmentUpgradeService.MaxUpgrade)
        {
            return null;
        }

        var upgrade = wearable.Upgrade;
        var gem = equipmentUpgradeService.GetGemType(upgrade) switch
        {
            UpgradeGemType.DimensionalForce => MaterialType.DimensionalForce,
            UpgradeGemType.CompleteSoulGem => MaterialType.CompleteSoulGem,
            _ => MaterialType.SoulGem,
        };

        var materials = new List<MaterialCost>
        {
            MaterialCost.Of(itemCatalog, MaterialType.CellaPowder,
                (short)(equipmentUpgradeService.GetCellaCost(upgrade) / GoldAndCellaDivisor)),
            MaterialCost.Of(itemCatalog, gem, equipmentUpgradeService.GetGemCost(upgrade)),
        };
        var shards = equipmentUpgradeService.GetShardCost(upgrade);
        if (shards > 0)
        {
            materials.Add(MaterialCost.Of(itemCatalog, MaterialType.DimensiolithShard, shards));
        }
        if (IsProtected)
        {
            materials.Add(MaterialCost.Of(itemCatalog, ProtectionScroll, 1));
        }

        return new UpgradeContext(
            Source: source,
            Target: null,
            GoldCost: equipmentUpgradeService.GetGoldCost(upgrade) / GoldAndCellaDivisor,
            MaterialCosts: materials,
            ExtraData: wearable.IsFixed == true && WornReinforcementAmulet(session, wearable) is { } amulet
                ? new ReinforcementState(amulet)
                : null);
    }

    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx)
    {
        var wearable = (WearableInstance)ctx.Source.ItemInstance;
        var percent = roll * 100;
        if (wearable.PityGauge >= equipmentUpgradeService.PityGaugeMaximum
            || percent >= 100 - equipmentUpgradeService.GetSuccessRate(wearable.Upgrade))
        {
            return UpgradeOutcome.Success;
        }

        if (percent < equipmentUpgradeService.GetFixedRate(wearable.Upgrade))
        {
            return UpgradeOutcome.Fixed;
        }

        return IsProtected ? UpgradeOutcome.ProtectedSave : UpgradeOutcome.Failure;
    }

    protected override void ApplySuccess(UpgradeContext ctx)
    {
        var wearable = (WearableInstance)ctx.Source.ItemInstance;
        wearable.Upgrade = (byte)(wearable.Upgrade + 1);
        wearable.PityGauge = 0;
        if (ctx.ExtraData is ReinforcementState)
        {
            wearable.IsFixed = false;
        }
    }

    protected override void ConsumeFixedSlots(ClientSession session, UpgradeContext ctx)
    {
        if (ctx.ExtraData is ReinforcementState state)
        {
            state.AmuletExpired = SpendAmuletUse(session, state.Amulet);
        }
    }

    protected override async Task EmitOutcomeEffectsAsync(ClientSession session, UpgradeContext ctx,
        UpgradeOutcome outcome, List<IPacket> playerPackets)
    {
        await base.EmitOutcomeEffectsAsync(session, ctx, outcome, playerPackets);
        if (outcome == UpgradeOutcome.Success && ctx.Source.ItemInstance is WearableInstance { Upgrade: >= AnnouncedFrom } wearable)
        {
            await announcements.AnnounceAsync(session, wearable, wearable.Upgrade);
        }

        if (outcome == UpgradeOutcome.Success && session.Character.Family is { } family
            && ctx.Source.ItemInstance is WearableInstance { Upgrade: >= FamilyLoggedFrom } upgraded)
        {
            await familyLog.AddAsync(family.FamilyId, FamilyLogType.ItemUpgraded, session.Character.Name,
                upgraded.ItemVNum, upgraded.Upgrade);
        }

        if (ctx.ExtraData is ReinforcementState { AmuletExpired: true })
        {
            await AnnounceExpiredAmuletAsync(session, playerPackets);
        }
    }

    protected override SayiPacket? BuildSay(ClientSession session, UpgradeContext ctx, UpgradeOutcome outcome,
        Game18NConstString message) =>
        base.BuildSay(session, ctx, outcome,
            outcome == UpgradeOutcome.Success && ctx.ExtraData is ReinforcementState
                ? Game18NConstString.AmuletReinforcingUsedFixedLevels
                : message);

    private static InventoryItemInstance? WornReinforcementAmulet(ClientSession session, WearableInstance wearable) =>
        WornAmulet(session, ItemEffectType.ReinforcementAmulet, wearable.Item.EquipmentSlot == EquipmentType.Armor
            ? ItemEffectType.ArmorReinforcementAmulet
            : ItemEffectType.WeaponReinforcementAmulet);

    private sealed class ReinforcementState(InventoryItemInstance amulet)
    {
        public InventoryItemInstance Amulet { get; } = amulet;

        public bool AmuletExpired { get; set; }
    }

    // Every roll that does not succeed fills the item's gauge, whether the item is fixed, saved
    // by a scroll or destroyed; a full gauge makes the next attempt succeed.
    private void FillPityGauge(UpgradeContext ctx)
    {
        var wearable = (WearableInstance)ctx.Source.ItemInstance;
        wearable.PityGauge = (short)Math.Min(equipmentUpgradeService.PityGaugeMaximum,
            wearable.PityGauge + equipmentUpgradeService.GetPityGaugeGain(wearable.Upgrade));
    }

    protected override void ApplyProtectedSave(ClientSession session, UpgradeContext ctx) => FillPityGauge(ctx);

    protected override void ApplyFailure(ClientSession session, UpgradeContext ctx)
    {
        InventoryService.RemoveItemAmountFromInventory(session.Character, 1, ctx.Source.ItemInstanceId);
    }

    protected override void ApplyFixed(ClientSession session, UpgradeContext ctx)
    {
        FillPityGauge(ctx);
        var wearable = (WearableInstance)ctx.Source.ItemInstance;
        wearable.IsFixed = true;
    }

    protected override int? OutcomeEffect(UpgradeOutcome outcome) => outcome switch
    {
        UpgradeOutcome.Success => 3005,
        UpgradeOutcome.Fixed or UpgradeOutcome.ProtectedSave => 3004,
        _ => null,
    };

    protected override IEnumerable<IPacket> BuildPocketRefresh(UpgradeContext ctx, UpgradeOutcome outcome)
    {
        yield return RefreshSource(ctx, destroyed: outcome == UpgradeOutcome.Failure);
    }
}
