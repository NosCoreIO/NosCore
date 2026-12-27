//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ImprovementRules;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Algorithm.GambleService;
using NosCore.Algorithm.RarityPointService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Data.Enumerations.Items;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.ShellUpgradeOptionService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking;
using NosCore.Packets;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.I18N;
using NosCore.GameObject.Services.BattleService;

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.UpgradeService;

// The reroll picks the first band the roll falls into, walking from the highest rare
// downward; rare 8 is only open to champion gear under a champion amulet.
//
// Scroll protection makes any band that would not improve the item skip; if every band
// is skipped, the item is saved at its current rare instead of destroyed. Without scroll
// the same "no band matched" path destroys the item outright.
//
// Materials per attempt: 5 Cella Powder + 500 gold. The protected variant also consumes an
// Equipment Protection Scroll.
//
// A worn Blessing or Protection Amulet saves the item from destruction like the scroll does,
// but leaves the downgrade bands in play; the Blessing Amulet also widens every band by 10%.
// Each gamble spends one of the amulet's uses, and the amulet disappears with its last one.
// Those amulets only take ordinary gear; the champion amulets are their champion gear counterpart,
// which also open the rare 8 band. The Champion Blessing Amulets widen the bands like the Blessing
// Amulet, while Weakened Fernon's Cursed Amulet only protects, like the Protection Amulet. An
// event amulet only takes an item bound to the gambler.
//
// Champion gear keeps its shell options, except under a random amulet or scroll, which rolls new ones.
//
// An Amulet of Betting Protection carried in the bag, the weapon one for a weapon and the equipment
// one for armour, takes the loss of an unprotected gamble when no amulet is worn: the item survives and
// the amulet spends one of its uses.
//
// An Amulet for Increasing Rarity carried in the bag replaces the roll: the item gains one rarity
// level, cannot fail, and the amulet is used up. The champion one only works on champion gear,
// which it can raise to rare 8; the ordinary one only on other gear, up to rare 7.
public abstract class RarifyOperationBase(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        IRarityPointService rarityPoints, List<UpgradeCostDto> costs, List<UpgradeCostMaterialDto> costMaterials,
        IGambleService gamble, IItemCatalog itemCatalog, IShellUpgradeOptionService shellOptions,
        IChampionOptionService championOptions)
    : UpgradeOperation(inventoryService, random, playerActionLog)
{
    protected override Improvement Improvement => Improvement.BetOnRarity;

    public override NpcService? Service => NpcService.EquipmentRarify;

    private const byte IntegerArgument = 4;

    protected abstract bool IsProtected { get; }

    public override MaterialType? WindowScroll => IsProtected ? MaterialType.EquipmentProtectionScroll : null;

    protected override bool ClosesWindow => false;

    // Trace-driven message ids (NosCore.Packets.Game18NConstString):
    //   147 GambleSuccessful               → "Gamble successful! Rarity level: %d"
    //   146 GambleItemDisappeared          → "The item was destroyed as the rarity level change failed!"
    //  1079 RarityUnchangedProtectionScroll → "The rarity level remains unchanged thanks to the protection scroll."
    // Previous implementation used 547 (Amulet-specific success copy) and 1398 (precondition
    // "must be rarity 0"), which made failures look like gate rejections post-gold-deduction.
    protected override Game18NConstString SuccessMessage => Game18NConstString.GambleSuccessful;

    // Unprotected failure: item destroyed. Protected variant routes through ProtectedSave instead
    // of Failure, so FailureMessage only needs the destroy copy.
    protected override Game18NConstString FailureMessage => Game18NConstString.GambleItemDisappeared;

    // Protected failure: scroll absorbs the destroy, item stays at its original rare.
    // `GambleFailedButSurvived` is the say line and `RarityUnchangedProtectionScroll` the dialog.
    protected override Game18NConstString ProtectedSaveMessage =>
        Game18NConstString.RarityUnchangedProtectionScroll;

    protected override Game18NConstString SayMessageFor(UpgradeOutcome outcome) =>
        outcome == UpgradeOutcome.ProtectedSave
            ? Game18NConstString.GambleFailedButSurvived
            : base.SayMessageFor(outcome);

    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet)
    {
        var wearable = LoadSource(session, packet)?.ItemInstance as WearableInstance;
        if (wearable?.Rare >= gamble.MaxRarity)
        {
            return Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotGambleThat));
        }

        if (wearable is { Item.IsHeroic: false } && ChampionScroll(session) is not null)
        {
            return Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotGambleThat));
        }

        if (WornBettingAmulet(session) is not { } amulet)
        {
            return null;
        }

        Game18NConstString? refusal = IsProtected
            ? Game18NConstString.UnequipTheAmuletFirstThenYou
            : wearable is null
                ? null
                : wearable.Item.IsHeroic != IsChampionAmulet(amulet)
                    ? Game18NConstString.YouAreWearingAnIncorrectAmulet
                    : amulet.ItemInstance.Item.OnlyForBoundItems && wearable.BoundCharacterId != session.Character.CharacterId
                        ? Game18NConstString.CanOnlyBeUsedOnBoundItems
                        : null;
        return refusal is { } message
            ? Refuse(I18NPackets.Msgi(MessageType.Default, message))
            : null;
    }

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet)
    {
        var source = LoadSource(session, packet);
        if (source?.ItemInstance is not WearableInstance wearable || !IsWeaponOrArmor(wearable))
        {
            return null;
        }

        if (costs.FirstOrDefault(s => s.Kind == Kind) is not { } cost)
        {
            return null;
        }

        var championScroll = ChampionScroll(session);
        return new UpgradeContext(
            Source: source,
            Target: null,
            GoldCost: cost.Gold,
            MaterialCosts: costMaterials.Where(s => s.UpgradeCostId == cost.UpgradeCostId)
                .Select(s => new MaterialCost(s.ItemVNum, s.Amount) { Material = itemCatalog.GetItem(s.ItemVNum)?.Material ?? MaterialType.None })
                .Select(c => championScroll is not null && c.Material == WindowScroll
                    ? new MaterialCost(championScroll.VNum, c.Amount) { OnFailureOnly = championScroll.Material == MaterialType.ChampionBlessingScroll }
                    : c)
                .ToList(),
            ExtraData: new RarifyRollState((sbyte)wearable.Rare, WornBettingAmulet(session),
                championScroll is null ? CarriedRisingAmulet(session, wearable) : null)
            {
                ChampionScroll = championScroll,
                Guard = IsProtected || WornBettingAmulet(session) is not null ? null : CarriedBettingGuard(session, wearable),
                TargetRarity = packet.TargetRarity ?? 0,
            });
    }

    // Walk the bands descending from rare 7. First band the roll falls into whose
    // protection guard passes wins. If every band is skipped (scroll) or no band matches,
    // outcome is Failure (unprotected → destroy) or ProtectedSave (scroll absorbs).
    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx)
    {
        var state = ctx.Data<RarifyRollState>();
        if (state.RisingAmulet is not null)
        {
            state.NewRare = (sbyte)(state.OriginalRare + 1);
            return UpgradeOutcome.Success;
        }

        // A guaranteed scroll lands on one of the rarities, in the proportions of a plain bet.
        if (state.ChampionScroll?.Material == MaterialType.GuaranteedChampionBlessingScroll)
        {
            state.NewRare = gamble.PickRarity(roll * gamble.GetThreshold(1));
            return UpgradeOutcome.Success;
        }

        var rnd = roll * gamble.RollRange;
        var champion = state.ChampionScroll is not null || (state.Amulet is { } worn && IsChampionAmulet(worn));
        var chanceFactor = state.ChampionScroll is not null ? gamble.BlessingAmuletMultiplier : state.Amulet?.ItemInstance.Item.Effect
            is ItemEffectType.RedAmulet or ItemEffectType.Heroic or ItemEffectType.RandomHeroic
            ? gamble.BlessingAmuletMultiplier
            : 1;

        for (var rare = champion ? gamble.MaxRarity : (sbyte)(gamble.MaxRarity - 1); rare >= 1; rare--)
        {
            if (rnd >= gamble.GetThreshold(rare) * chanceFactor)
            {
                continue;
            }
            // Scroll protection: skip any band that doesn't improve the current rare.
            if (IsProtected && rare <= state.OriginalRare)
            {
                continue;
            }
            state.NewRare = rare;
            return UpgradeOutcome.Success;
        }

        return IsProtected || state.Amulet is not null || state.Guard is not null
            ? UpgradeOutcome.ProtectedSave
            : UpgradeOutcome.Failure;
    }

    protected override void ConsumeFixedSlots(ClientSession session, UpgradeContext ctx)
    {
        var state = ctx.Data<RarifyRollState>();
        if (state.RisingAmulet is { } rising)
        {
            InventoryService.RemoveItemAmountFromInventory(session.Character, 1, rising.ItemInstanceId);
        }
        else if (state.Amulet is { } amulet)
        {
            state.AmuletExpired = SpendAmuletUse(session, amulet);
        }
    }

    protected override void ApplyProtectedSave(ClientSession session, UpgradeContext ctx)
    {
        var state = ctx.Data<RarifyRollState>();
        if (state.Guard is { } guard)
        {
            state.GuardSpent = true;
            state.GuardExpired = SpendAmuletUse(session, guard);
        }
    }

    protected override async Task EmitOutcomeEffectsAsync(ClientSession session, UpgradeContext ctx,
        UpgradeOutcome outcome, List<IPacket> playerPackets)
    {
        await base.EmitOutcomeEffectsAsync(session, ctx, outcome, playerPackets);
        ctx.Data<RarifyRollState>().CanBetAgain = CanAfford(session, ctx, out _);
        if (ctx.Data<RarifyRollState>().AmuletExpired)
        {
            await AnnounceExpiredAmuletAsync(session, playerPackets);
        }
    }

    private bool SavedByAmulet(UpgradeContext ctx, UpgradeOutcome outcome) =>
        outcome == UpgradeOutcome.ProtectedSave && !IsProtected
        && (ctx.Data<RarifyRollState>().Amulet is not null || ctx.Data<RarifyRollState>().Guard is not null);

    private static InventoryItemInstance? CarriedBettingGuard(ClientSession session, WearableInstance wearable)
    {
        var effect = wearable.Item.EquipmentSlot == EquipmentType.Armor
            ? ItemEffectType.ArmorBettingProtectionAmulet
            : ItemEffectType.WeaponBettingProtectionAmulet;
        return session.Character.Inventory.GetAll()
            .FirstOrDefault(i => !i.Type.IsWorn() && i.ItemInstance.Item.Effect == effect);
    }

    private ItemDto? ChampionScroll(ClientSession session) =>
        IsProtected && session.Character.NpcDialog?.OpenedBy is
        {
            Material: MaterialType.ChampionBlessingScroll or MaterialType.GuaranteedChampionBlessingScroll
        } scroll
            ? scroll
            : null;

    private static InventoryItemInstance? WornBettingAmulet(ClientSession session) =>
        WornAmulet(session, ItemEffectType.RedAmulet, ItemEffectType.BlueAmulet, ItemEffectType.Heroic,
            ItemEffectType.RandomHeroic, ItemEffectType.HeroicProtectionAmulet);

    private static bool IsChampionAmulet(InventoryItemInstance amulet) =>
        amulet.ItemInstance.Item.Effect
            is ItemEffectType.Heroic or ItemEffectType.RandomHeroic or ItemEffectType.HeroicProtectionAmulet;

    private InventoryItemInstance? CarriedRisingAmulet(ClientSession session, WearableInstance wearable)
    {
        var (effect, ceiling) = wearable.Item.IsHeroic
            ? (ItemEffectType.HeroicRarityIncreaseAmulet, gamble.MaxRarity)
            : (ItemEffectType.RarityIncreaseAmulet, (sbyte)(gamble.MaxRarity - 1));
        return wearable.Rare < ceiling
            ? session.Character.Inventory.GetAll()
                .FirstOrDefault(i => !i.Type.IsWorn() && i.ItemInstance.Item.Effect == effect)
            : null;
    }

    protected override void ApplySuccess(UpgradeContext ctx)
    {
        var wearable = (WearableInstance)ctx.Source.ItemInstance;
        var state = ctx.Data<RarifyRollState>();
        wearable.Rare = state.NewRare;
        // Re-roll the rarity-driven stat bonuses (defence for armor, damage/concentrate for
        // weapons) to match the new rare tier.
        wearable.SetRarityPoint(rarityPoints, Random);
        wearable.ResetShellUpgrades();
        if (state.RollsShellOptions || EquipmentOptions.Of(wearable).Count == 0)
        {
            championOptions.RollFor(wearable);
        }
    }

    protected override void ApplyFailure(ClientSession session, UpgradeContext ctx)
    {
        InventoryService.RemoveItemAmountFromInventory(session.Character, 1, ctx.Source.ItemInstanceId);
    }

    protected override IEnumerable<IPacket> BuildPocketRefresh(UpgradeContext ctx, UpgradeOutcome outcome)
    {
        yield return RefreshSource(ctx, destroyed: outcome == UpgradeOutcome.Failure);
        if (ctx.Data<RarifyRollState>().RisingAmulet is { } rising)
        {
            yield return ((InventoryItemInstance?)null).GeneratePocketChange(rising.Type.ToPocketType(), rising.Slot);
        }

        if (ctx.Data<RarifyRollState>() is { GuardSpent: true, Guard: { } guard } state)
        {
            yield return (state.GuardExpired ? null : guard).GeneratePocketChange(guard.Type.ToPocketType(), guard.Slot);
        }

        // After the item, which the client reads again from the bag.
        yield return outcome == UpgradeOutcome.Failure
            ? new ZiSucPacket { State = OptionWindowState.Reset }
            : shellOptions.GenerateZiSuc((WearableInstance)ctx.Source.ItemInstance, WindowState(ctx.Data<RarifyRollState>(), outcome));
    }

    private static OptionWindowState WindowState(RarifyRollState state, UpgradeOutcome outcome)
    {
        var success = outcome == UpgradeOutcome.Success;
        if (state.TargetRarity > 0 && (!state.CanBetAgain || (success && state.NewRare >= state.TargetRarity)))
        {
            return OptionWindowState.FinalResult;
        }

        return success ? OptionWindowState.Result : OptionWindowState.Unchanged;
    }

    protected override int? OutcomeEffect(UpgradeOutcome outcome) => outcome switch
    {
        UpgradeOutcome.Success => 3005,
        UpgradeOutcome.ProtectedSave => 3004,
        _ => null,
    };

    // Success message 147 "Gamble successful! Rarity level: %d" carries the new rare as a
    // long arg so the client renders the actual outcome rather than a generic confirmation.
    protected override SayiPacket? BuildSay(ClientSession session, UpgradeContext ctx, UpgradeOutcome outcome,
        Game18NConstString message)
    {
        if (ctx.Data<RarifyRollState>().RisingAmulet is not null)
        {
            return base.BuildSay(session, ctx, outcome, Game18NConstString.RarityLevelIncreased);
        }

        var say = base.BuildSay(session, ctx, outcome,
            SavedByAmulet(ctx, outcome) ? Game18NConstString.ItemSurvivedWithProtection : message);
        if (say is not null && outcome == UpgradeOutcome.Success)
        {
            say.ArgumentType = IntegerArgument;
            say.Game18NArguments.Add((long)ctx.Data<RarifyRollState>().NewRare);
        }

        return say;
    }

    protected override MsgiPacket BuildMsgi(UpgradeContext ctx, UpgradeOutcome outcome,
        Game18NConstString message)
    {
        if (SavedByAmulet(ctx, outcome))
        {
            return base.BuildMsgi(ctx, outcome, Game18NConstString.ItemSurvivedWithProtection);
        }

        if (ctx.Data<RarifyRollState>().RisingAmulet is not null)
        {
            return base.BuildMsgi(ctx, outcome, Game18NConstString.RarityLevelIncreased);
        }

        if (outcome != UpgradeOutcome.Success)
        {
            return base.BuildMsgi(ctx, outcome, message);
        }
        var newRare = ctx.Data<RarifyRollState>().NewRare;
        return new MsgiPacket
        {
            Type = MessageType.Default,
            Message = message,
            Game18NArguments = new Game18NArguments(1) { (long)newRare },
        };
    }

    private sealed class RarifyRollState
    {
        public RarifyRollState(sbyte originalRare, InventoryItemInstance? amulet, InventoryItemInstance? risingAmulet)
        {
            OriginalRare = originalRare;
            Amulet = amulet;
            RisingAmulet = risingAmulet;
        }

        public sbyte OriginalRare { get; }

        public InventoryItemInstance? Amulet { get; }

        public InventoryItemInstance? RisingAmulet { get; }

        public bool AmuletExpired { get; set; }

        public InventoryItemInstance? Guard { get; init; }

        public ItemDto? ChampionScroll { get; init; }

        public bool RollsShellOptions =>
            (ChampionScroll ?? (RisingAmulet ?? Amulet)?.ItemInstance.Item)?.RollsShellOptions ?? false;

        public bool GuardSpent { get; set; }

        public bool GuardExpired { get; set; }

        public sbyte NewRare { get; set; }

        // What automatic bets stop at; 0 for a single bet.
        public byte TargetRarity { get; init; }

        public bool CanBetAgain { get; set; }
    }
}
