//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ImprovementRules;
using NosCore.Data.Enumerations.Interaction;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Data.Enumerations.Audit;

namespace NosCore.GameObject.Services.UpgradeService;

// Common skeleton for every UpgradePacketType variant (sum, rarify, cellon, sp upgrade, ...).
//
// The flow is identical: validate slots, charge gold + materials, roll for an UpgradeOutcome,
// apply the outcome (success / failure / fixed), then emit the standard pocket refresh +
// animation + result message. Subclasses fill in the variant-specific bits via the hooks below.
//
// Outcome model is 3-way (Success / Failure / Fixed) to match equipment upgrade
// behavior, where a "Fix" roll permanently locks the item without changing its upgrade level.
// The default DetermineOutcome implementation reduces to a binary success/failure roll —
// subclasses that need 3-way (EquipmentUpgrade) override it.
//
// Concurrency: per-session packet handling is already serialized in WorldPacketHandlingStrategy
// (see AcquirePacketLockAsync), so two upgrade packets from the same client cannot run in
// parallel. No additional locking is needed at this layer.
public abstract class UpgradeOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog)
    : IUpgradeOperation
{
    protected IRandomProvider Random => random;

    protected IInventoryService InventoryService { get; } = inventoryService;

    public abstract UpgradePacketType Kind { get; }

    protected abstract Improvement Improvement { get; }

    public virtual NpcDialogWindow Window => NpcDialogWindow.Upgrade;

    public virtual NpcService? Service => null;

    public virtual MaterialType? WindowScroll => null;

    public virtual async Task<IReadOnlyList<IPacket>> ExecuteAsync(ClientSession session, UpgradePacket packet)
    {
        var earlyReject = Refuse(session, Improvement, LoadSource(session, packet))
            ?? Refuse(session, Improvement, LoadTarget(session, packet))
            ?? TryReject(session, packet);
        if (earlyReject is not null)
        {
            return earlyReject;
        }

        var ctx = TryPrepareContext(session, packet);
        if (ctx is null)
        {
            return Array.Empty<IPacket>();
        }

        var isBound = IsBoundTo(session, ctx.Source);
        ctx = ctx with { MaterialCosts = ctx.MaterialCosts.Select(c => c with { ForBoundGear = isBound }).ToList() };
        if (ctx.MaterialCosts.Any(c => !IsCarried(session, c) && IsCarried(session, c with { ForBoundGear = true })))
        {
            return Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanOnlyBeUsedOnBoundItems));
        }

        if (!CanAfford(session, ctx, out var rejection))
        {
            return [rejection, new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow }];
        }

        var packets = new List<IPacket>();
        var roll = random.NextDouble();
        var outcome = DetermineOutcome(roll, ctx);

        switch (outcome)
        {
            case UpgradeOutcome.Success:
                ApplySuccess(ctx);
                break;
            case UpgradeOutcome.Failure:
                ApplyFailure(session, ctx);
                break;
            case UpgradeOutcome.Fixed:
                ApplyFixed(session, ctx);
                break;
            case UpgradeOutcome.ProtectedSave:
                ApplyProtectedSave(session, ctx);
                break;
            case UpgradeOutcome.Destroyed:
                ApplyDestroyed(ctx);
                break;
        }

        ConsumeMaterials(session, ctx, outcome, packets);
        ConsumeFixedSlots(session, ctx);
        await session.Character.SpendGoldAsync(ctx.GoldCost);
        playerActionLog.Record(session.Character, new PlayerAction(LoggedAs(outcome))
        {
            ItemVNum = ctx.Source.ItemInstance.ItemVNum,
            ItemInstanceId = ctx.Source.ItemInstance.Id,
            Gold = ctx.GoldCost,
            UpgradeKind = Kind
        });

        await EmitOutcomeEffectsAsync(session, ctx, outcome, packets);

        if (AnnouncesResult)
        {
            if (BuildSay(session, ctx, outcome, SayMessageFor(outcome)) is { } say)
            {
                packets.Add(say);
            }

            packets.Add(BuildMsgi(ctx, outcome, MsgMessageFor(outcome)));
        }
        if (ClosesWindow)
        {
            packets.Add(TriesAgain(session, packet, ctx, outcome) && RepeatedAs is { } type
                ? new ShopContPacket { Type = type }
                : new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow });
        }

        packets.AddRange(BuildPocketRefresh(ctx, outcome));

        return packets;
    }

    // Null when nothing about the piece stands in the way.
    protected IReadOnlyList<IPacket>? Refuse(ClientSession session, Improvement improvement, InventoryItemInstance? piece) =>
        piece != null && improvement.RefusalFor(piece.ItemInstance, session.Character.CharacterId) is { } refusal
            ? refusal.Line is { } line ? Refuse(session, line) : []
            : null;

    // -- Hooks -----------------------------------------------------------------

    protected virtual IReadOnlyList<IPacket> Refuse(ClientSession session, Game18NConstString line) =>
        Refuse(I18NPackets.Msgi(MessageType.Default, line));

    // Pre-operation validation that needs to emit a player-visible rejection message. Returns
    // null to continue to TryPrepareContext, or a packet list that is returned directly.
    // Equipment uses it for the "ItemIsFixed" path, which sends a say + shop_end.
    protected virtual IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet) => null;

    protected abstract UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet);

    protected abstract void ApplySuccess(UpgradeContext ctx);

    protected abstract void ApplyFailure(ClientSession session, UpgradeContext ctx);

    // Default Fixed handler is a no-op; subclasses that emit Fixed outcomes (EquipmentUpgrade)
    // override this to set IsFixed on the wearable.
    protected virtual void ApplyFixed(ClientSession session, UpgradeContext ctx) { }

    // ProtectedSave is a failure roll absorbed by a scroll. Default: no item mutation; materials
    // and gold are still consumed by the outer skeleton.
    protected virtual void ApplyProtectedSave(ClientSession session, UpgradeContext ctx) { }

    protected virtual void ApplyDestroyed(UpgradeContext ctx) { }

    // False for a window that words the result itself.
    protected virtual bool AnnouncesResult => true;

    // False for a window that stays open to show the result.
    protected virtual bool ClosesWindow => true;

    // Which window the client repeats the attempt in, for the ones with a "Max. Upgrade" button.
    protected virtual ShopContType? RepeatedAs => null;

    protected abstract Game18NConstString SuccessMessage { get; }

    protected abstract Game18NConstString FailureMessage { get; }

    // Override only if you emit Fixed outcomes; default mirrors FailureMessage so the call-site
    // doesn't need to special-case the absence.
    protected virtual Game18NConstString FixedMessage => FailureMessage;

    // Override for operations that emit ProtectedSave; default falls back to FailureMessage.
    protected virtual Game18NConstString ProtectedSaveMessage => FailureMessage;

    // Default 2-way roll using GetSuccessRate. Subclasses with 3-way roll bands
    // (EquipmentUpgrade with upfix/upfail) override this directly.
    protected virtual UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx) =>
        roll < GetSuccessRate(ctx) ? UpgradeOutcome.Success : UpgradeOutcome.Failure;

    // Convenience hook for the common 2-way case. Operations that override DetermineOutcome
    // wholesale don't need to implement this; throw to make that explicit.
    protected virtual double GetSuccessRate(UpgradeContext ctx) =>
        throw new NotImplementedException("Override DetermineOutcome or GetSuccessRate.");

    protected virtual IEnumerable<IPacket> BuildPocketRefresh(UpgradeContext ctx, UpgradeOutcome outcome) =>
        Enumerable.Empty<IPacket>();

    // Slots that are consumed regardless of outcome (e.g. sum's target slot).
    protected virtual void ConsumeFixedSlots(ClientSession session, UpgradeContext ctx) { }

    // Equipment and rarify broadcast their outcome effect to the map and send nothing to the player;
    // sum overrides this with a sparkle for the player and a ground explosion for the map.
    protected virtual Task EmitOutcomeEffectsAsync(ClientSession session, UpgradeContext ctx,
        UpgradeOutcome outcome, List<IPacket> playerPackets) =>
        OutcomeEffect(outcome) is { } effectId ? BroadcastEffectAsync(session, effectId) : Task.CompletedTask;

    // The effect broadcast to the map for an outcome, or null for none.
    protected virtual int? OutcomeEffect(UpgradeOutcome outcome) => null;

    // -- Helpers ----------------------------------------------------------------

    private static PlayerActionType LoggedAs(UpgradeOutcome outcome) => outcome switch
    {
        UpgradeOutcome.Success => PlayerActionType.UpgradeSucceeded,
        UpgradeOutcome.Fixed => PlayerActionType.UpgradeFixed,
        UpgradeOutcome.ProtectedSave => PlayerActionType.UpgradeSaved,
        UpgradeOutcome.Destroyed => PlayerActionType.UpgradeDestroyed,
        _ => PlayerActionType.UpgradeFailed,
    };

    // The ProtectedSave case sends a different say and msg ("scroll used" and "item saved").
    // The hooks below are split so subclasses can diverge.
    protected virtual Game18NConstString SayMessageFor(UpgradeOutcome outcome) => outcome switch
    {
        UpgradeOutcome.Success => SuccessMessage,
        UpgradeOutcome.Fixed => FixedMessage,
        UpgradeOutcome.ProtectedSave => ProtectedSaveMessage,
        _ => FailureMessage,
    };

    protected virtual Game18NConstString MsgMessageFor(UpgradeOutcome outcome) =>
        outcome == UpgradeOutcome.ProtectedSave ? ProtectedSaveMessage : SayMessageFor(outcome);

    private static bool TriesAgain(ClientSession session, UpgradePacket packet, UpgradeContext ctx, UpgradeOutcome outcome) =>
        packet.RepeatUntilSuccess == true && outcome is (UpgradeOutcome.Failure or UpgradeOutcome.ProtectedSave)
        && LoadSource(session, packet)?.ItemInstanceId == ctx.Source.ItemInstanceId
        && CanAfford(session, ctx, out _);

    protected static bool CanAfford(ClientSession session, UpgradeContext ctx, [NotNullWhen(false)] out InfoiPacket? rejection)
    {
        rejection = null;
        if (session.Character.Gold < ctx.GoldCost)
        {
            rejection = I18NPackets.Infoi(Game18NConstString.NotEnoughGold);
            return false;
        }

        foreach (var cost in ctx.MaterialCosts)
        {
            if (!IsCarried(session, cost))
            {
                rejection = I18NPackets.Infoi(Game18NConstString.NotEnoughIngredients);
                return false;
            }
        }

        return true;
    }

    private static bool IsCarried(ClientSession session, MaterialCost cost) =>
        session.Character.Inventory.CountItem(cost.IsMetBy) >= cost.Amount;

    protected static bool IsBoundTo(ClientSession session, InventoryItemInstance gear) =>
        gear.ItemInstance is WearableInstance wearable && wearable.BoundCharacterId == session.Character.CharacterId;

    private void ConsumeMaterials(ClientSession session, UpgradeContext ctx, UpgradeOutcome outcome,
        List<IPacket> outPackets)
    {
        foreach (var cost in ctx.MaterialCosts.Where(c => (!c.OnSuccessOnly || outcome == UpgradeOutcome.Success)
                     && (!c.OnFailureOnly || outcome != UpgradeOutcome.Success)
                     && (c.IsScroll || outcome != UpgradeOutcome.MaterialsSpared)))
        {
            outPackets.AddRange(InventoryService.RemoveItemAmount(session.Character, cost.IsMetBy, cost.Amount));
        }
    }

    // Only weapons and armour carry an upgrade level and a rarity.
    protected static bool IsWeaponOrArmor(WearableInstance wearable) =>
        wearable.Item.EquipmentSlot is EquipmentType.MainWeapon or EquipmentType.SecondaryWeapon or EquipmentType.Armor;

    protected static InventoryItemInstance? LoadSource(ClientSession session, UpgradePacket packet) =>
        session.Character.Inventory.LoadBySlotAndType(packet.Slot, (NoscorePocketType)packet.InventoryType);

    protected static InventoryItemInstance? LoadTarget(ClientSession session, UpgradePacket packet) =>
        packet is { InventoryType2: { } pocket, Slot2: { } slot }
            ? session.Character.Inventory.LoadBySlotAndType(slot, (NoscorePocketType)pocket)
            : null;

    // A weapon or armour in the Equipment pocket with a shell on it.
    protected static InventoryItemInstance? LoadShelledGear(ClientSession session, UpgradePacket packet) =>
        packet.InventoryType == PocketType.Equipment && LoadSource(session, packet) is
        {
            ItemInstance: WearableInstance { EquipmentOptions.Count: > 0 } gear
        } source && IsWeaponOrArmor(gear)
            ? source
            : null;

    protected static IPacket RefreshSource(UpgradeContext ctx, bool destroyed = false) =>
        (destroyed ? null : ctx.Source).GeneratePocketChange(ctx.Source.Type.ToPocketType(), ctx.Source.Slot);

    protected static IReadOnlyList<IPacket> Refuse(MsgiPacket reason) =>
        [reason, new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow }];

    protected static InventoryItemInstance? WornAmulet(ClientSession session, params ItemEffectType[] effects) =>
        session.Character.Inventory.LoadBySlotAndType(EquipmentType.Amulet, NoscorePocketType.Wear) is { } amulet
        && Array.IndexOf(effects, amulet.ItemInstance.Item.Effect) >= 0
            ? amulet
            : null;

    // Spends one of a worn amulet's uses and takes it off with the last one; true when it expired.
    protected bool SpendAmuletUse(ClientSession session, InventoryItemInstance amulet)
    {
        amulet.ItemInstance.DurabilityPoint--;
        if (amulet.ItemInstance.DurabilityPoint > 0)
        {
            return false;
        }

        InventoryService.RemoveItemAmountFromInventory(session.Character, 1, amulet.ItemInstanceId);
        return true;
    }

    protected static async Task AnnounceExpiredAmuletAsync(ClientSession session, List<IPacket> playerPackets)
    {
        session.Character.RefreshWornEffect();
        await session.Character.MapInstance.SendPacketAsync(session.Character.GenerateEq());
        playerPackets.Add(session.Character.GenerateEquipment());
        playerPackets.Add(session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.AmuletExpired));
    }

    protected static Task BroadcastEffectAsync(ClientSession session, int effectId) =>
        session.Character.MapInstance.SendPacketAsync(session.Character.GenerateEff(effectId));

    // Uniform integer in [0, exclusiveUpperBound) for operations that need to roll more than the
    // single success check the skeleton performs.
    protected int Roll(int exclusiveUpperBound) =>
        Math.Min((int)(random.NextDouble() * exclusiveUpperBound), exclusiveUpperBound - 1);

    protected virtual SayiPacket? BuildSay(ClientSession session, UpgradeContext ctx,
        UpgradeOutcome outcome, Game18NConstString message) =>
        session.Character.GenerateSayi(outcome == UpgradeOutcome.Success ? SayColorType.Green : SayColorType.Red, message);

    // Default MsgiPacket has no args; subclasses override for i18n messages that take a
    // parameter (e.g. Rarify's GambleSuccessful passes the new rare as %d).
    protected virtual MsgiPacket BuildMsgi(UpgradeContext ctx, UpgradeOutcome outcome,
        Game18NConstString message) => new()
    {
        Type = MessageType.Default,
        Message = message,
    };
}
