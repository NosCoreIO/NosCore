//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ImprovementRules;
using NosCore.GameObject.Services.ItemGenerationService;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.SpUpgradeService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.UpgradeService;

// One roll out of 100 against the card's upgrade level: below the destruction rate the soul is
// destroyed, below the failure rate nothing changes, anything else adds one level. Feathers, full
// moons and gold are spent on every attempt; souls only on a success. A protection scroll is
// spent on every attempt and turns a destroyed soul into a plain failure.
public abstract class SpUpgradeOperationBase(IInventoryService inventoryService,
    IRandomProvider random, IPlayerActionLogService playerActionLog,
    ISpUpgradeService spUpgradeService,
    IItemCatalog itemCatalog,
    IUpgradeAnnouncementService announcements,
    IFamilyLogService familyLog)
    : SpecialistCardOperation(inventoryService, random, playerActionLog)
{
    protected override Improvement Improvement => Improvement.UpgradeSpecialist;

    // Every player is told of a card reaching this level or above.
    private const byte AnnouncedFrom = 15;

    // The family history records a card reaching this level or above.
    private const byte FamilyLoggedFrom = 9;

    protected abstract bool IsProtected { get; }

    protected override ShopContType? RepeatedAs => ShopContType.SpecialistUpgrade;

    protected override Game18NConstString SuccessMessage => Game18NConstString.UpgradeSuccessful;

    protected override Game18NConstString FailureMessage => IsProtected
        ? Game18NConstString.SpecialistUpgradeFailedItemsProtected
        : Game18NConstString.SpecialistUpgradeFailed;

    protected override Game18NConstString ProtectedSaveMessage => Game18NConstString.SpecialistSouldProtected;

    protected override Game18NConstString SayMessageFor(UpgradeOutcome outcome) =>
        outcome == UpgradeOutcome.Destroyed
            ? Game18NConstString.SpecialistSouldDestroyed
            : base.SayMessageFor(outcome);

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet)
    {
        var source = LoadCard(session, packet);
        if (source?.ItemInstance is not SpecialistInstance card || !Accepts(card))
        {
            return null;
        }

        return new UpgradeContext(
            Source: source,
            Target: null,
            GoldCost: GoldCost(card) / Divisor(session, card),
            MaterialCosts: MaterialCosts(card).Select(c => OpenersCost(session, card, c)).ToList());
    }

    // A premium scroll takes the place of the ordinary one in the window it opens and halves the rest.
    private MaterialCost OpenersCost(ClientSession session, SpecialistInstance card, MaterialCost cost) =>
        cost.Material switch
        {
            MaterialType.AngelsFeather or MaterialType.FullMoonCrystal =>
                cost with { Amount = (short)(cost.Amount / Divisor(session, card)) },
            _ when cost.Material == Scroll(card.Upgrade) =>
                MaterialCost.Of(ItemCatalog, ScrollSpent(session, card), cost.Amount),
            _ => cost,
        };

    private int Divisor(ClientSession session, SpecialistInstance card) =>
        ScrollSpent(session, card) == Scroll(card.Upgrade) ? 1 : 2;

    private MaterialType ScrollSpent(ClientSession session, SpecialistInstance card)
    {
        var premium = PremiumScroll(card.Upgrade);
        return IsProtected && session.Character.NpcDialog?.OpenedBy?.Material == premium ? premium : Scroll(card.Upgrade);
    }

    // Whether this window takes the card at all.
    protected virtual bool Accepts(SpecialistInstance card) => true;

    protected ISpUpgradeService Rates => spUpgradeService;

    protected virtual double SuccessRate(byte upgrade) => spUpgradeService.GetSuccessRate(upgrade);

    protected virtual long GoldCost(SpecialistInstance card) => spUpgradeService.GetGoldCost(card.Upgrade);

    protected virtual IReadOnlyList<MaterialCost> MaterialCosts(SpecialistInstance card)
    {
        var upgrade = card.Upgrade;
        var materials = new List<MaterialCost>
        {
            MaterialCost.Of(ItemCatalog, MaterialType.AngelsFeather, spUpgradeService.GetFeatherCost(upgrade)),
            MaterialCost.Of(ItemCatalog, MaterialType.FullMoonCrystal, spUpgradeService.GetFullMoonCost(upgrade)),
        };
        AddIfNeeded(materials, Soul(card), spUpgradeService.GetSoulCost(upgrade));
        AddIfNeeded(materials, MaterialType.DragonGem, spUpgradeService.GetDragonGemCost(upgrade));
        if (card.Item.SpecialistUpgradeMaterial == SpecialistUpgradeMaterial.HeroSoulsAndShards)
        {
            AddIfNeeded(materials, MaterialType.DimensiolithShard, spUpgradeService.GetShardCost(upgrade));
        }
        if (IsProtected)
        {
            materials.Add(MaterialCost.Of(ItemCatalog, Scroll(upgrade), 1));
        }

        return materials;
    }

    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx)
    {
        var upgrade = ((SpecialistInstance)ctx.Source.ItemInstance).Upgrade;
        var percent = roll * 100;
        if (percent < spUpgradeService.GetDestructionRate(upgrade))
        {
            return IsProtected ? UpgradeOutcome.ProtectedSave : UpgradeOutcome.Destroyed;
        }

        return percent < 100 - SuccessRate(upgrade)
            ? UpgradeOutcome.Failure
            : UpgradeOutcome.Success;
    }

    protected override void ApplySuccess(UpgradeContext ctx)
    {
        var card = (SpecialistInstance)ctx.Source.ItemInstance;
        card.Upgrade = (byte)(card.Upgrade + 1);
    }

    protected override void ApplyFailure(ClientSession session, UpgradeContext ctx) { }

    protected override void ApplyDestroyed(UpgradeContext ctx)
    {
        ctx.Source.ItemInstance.Rare = DestroyedSoulRare;
    }

    protected override async Task EmitOutcomeEffectsAsync(ClientSession session, UpgradeContext ctx,
        UpgradeOutcome outcome, List<IPacket> playerPackets)
    {
        if (IsProtected)
        {
            await BroadcastEffectAsync(session, 3004);
        }

        if (outcome == UpgradeOutcome.Success)
        {
            await BroadcastEffectAsync(session, 3005);
            var card = (SpecialistInstance)ctx.Source.ItemInstance;
            if (card.Upgrade >= AnnouncedFrom)
            {
                await announcements.AnnounceAsync(session, card, card.Upgrade);
            }

            if (card.Upgrade >= FamilyLoggedFrom && session.Character.Family is { } family)
            {
                await familyLog.AddAsync(family.FamilyId, FamilyLogType.ItemUpgraded, session.Character.Name,
                    card.ItemVNum, card.Upgrade);
            }
        }
    }

    protected override Game18NConstString? Rejection(ClientSession session, SpecialistInstance card)
    {
        if (!Accepts(card))
        {
            return Game18NConstString.CardCannotBeUpgraded;
        }

        var upgrade = card.Upgrade;
        if (upgrade >= spUpgradeService.MaxUpgrade)
        {
            return Game18NConstString.MaximumUpgradeReached;
        }

        if (card.SpLevel < spUpgradeService.GetMinimumJobLevel(upgrade))
        {
            return upgrade switch
            {
                < 5 => Game18NConstString.SpecialistCardRequireLevelTwentyOne,
                < 10 => Game18NConstString.SpecialistCardRequireLevelFourtyOne,
                < 15 => Game18NConstString.SpecialistCardRequireLevelFiftyOne,
                _ => Game18NConstString.SpFurtherJobLevelSixtyOne,
            };
        }

        return MissingMaterial(session, card);
    }

    protected virtual Game18NConstString? MissingMaterial(ClientSession session, SpecialistInstance card)
    {
        var upgrade = card.Upgrade;
        var inventory = session.Character.Inventory;
        if (Count(inventory, MaterialType.AngelsFeather) < spUpgradeService.GetFeatherCost(upgrade) / Divisor(session, card))
        {
            return Game18NConstString.NotEnoughAngelFeathers;
        }

        if (Count(inventory, MaterialType.FullMoonCrystal) < spUpgradeService.GetFullMoonCost(upgrade) / Divisor(session, card))
        {
            return Game18NConstString.NotEnoughFullMoon;
        }

        if (Count(inventory, Soul(card)) < spUpgradeService.GetSoulCost(upgrade))
        {
            return Soul(card) switch
            {
                MaterialType.GreenSoul => Game18NConstString.NotEnoughGreenSouls,
                MaterialType.RedSoul => Game18NConstString.NotEnoughRedSouls,
                MaterialType.BlueSoul => Game18NConstString.NotEnoughBlueSouls,
                _ => Game18NConstString.NotEnoughIngredients,
            };
        }

        if (IsProtected && Count(inventory, ScrollSpent(session, card)) < 1)
        {
            return Game18NConstString.NotEnoughIngredients;
        }

        return null;
    }

    protected IItemCatalog ItemCatalog { get; } = itemCatalog;

    private static MaterialType Soul(SpecialistInstance card)
    {
        var tier = card.Upgrade switch
        {
            < 5 => 0,
            < 10 => 1,
            _ => 2,
        };
        return card.Item.SpecialistUpgradeMaterial switch
        {
            SpecialistUpgradeMaterial.DragonParts => tier switch
            {
                0 => MaterialType.DragonSkin,
                1 => MaterialType.DragonBlood,
                _ => MaterialType.DragonHeart,
            },
            SpecialistUpgradeMaterial.HeroSouls or SpecialistUpgradeMaterial.HeroSoulsAndShards => tier switch
            {
                0 => MaterialType.OrcSoulstone,
                1 => MaterialType.AncientHerosSoul,
                _ => MaterialType.GleamingAncientHerosSoul,
            },
            _ => tier switch
            {
                0 => MaterialType.GreenSoul,
                1 => MaterialType.RedSoul,
                _ => MaterialType.BlueSoul,
            },
        };
    }

    private void AddIfNeeded(List<MaterialCost> materials, MaterialType material, short amount)
    {
        if (amount > 0)
        {
            materials.Add(MaterialCost.Of(ItemCatalog, material, amount, onSuccessOnly: true));
        }
    }

    private int Count(Inventory inventory, MaterialType material) =>
        inventory.CountItem(MaterialCost.Of(ItemCatalog, material, 0).IsMetBy);

    private static MaterialType Scroll(byte upgrade) => upgrade switch
    {
        < 10 => MaterialType.LowerSpProtectionScroll,
        < 15 => MaterialType.HigherSpProtectionScroll,
        _ => MaterialType.DragonCardProtectionScroll,
    };

    private static MaterialType PremiumScroll(byte upgrade) => upgrade switch
    {
        < 10 => MaterialType.PremiumLowerSpProtectionScroll,
        < 15 => MaterialType.PremiumHigherSpProtectionScroll,
        _ => MaterialType.PremiumDragonCardProtectionScroll,
    };
}
