//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.FamilyUpgradeService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ItemGenerationService;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.FamilyService
{
    public static class FamilyBonuses
    {
        /// <summary>Works out the family's bonuses from its quests: each line once, at the highest level its
        /// completed quests gave, doing what the prize item's BCards say. Called when the family is loaded,
        /// which happens again whenever a quest is completed, its period starts over or an upgrade is bought.</summary>
        public static void LoadBonuses(this Family family, ICardCatalog cardCatalog, IEnumerable<FamilyUpgradeDto> upgrades)
        {
            var won = family.WonBonuses();
            family.Bonuses = won.ToDictionary(s => s.Bonus.GetValueOrDefault(), s => s.BonusLevel);
            var boosted = family.BoughtBoost(upgrades, FamilyUpgradeType.AttackAndDefence) is { Percent: > 0 } boost
                ? AttackAndDefenceBCards(boost.Percent).ToList()
                : [];
            var wonCards = won.ToLookup(s => s.Bonus == FamilyBonus.NosMateResistanceAndHp,
                s => s.BonusItemVNum is { } item ? cardCatalog.GetItemBCards(item) : []);
            family.MateBonusBCards = [.. boosted, .. wonCards[true].SelectMany(cards => cards)];
            family.BonusBCards = [.. wonCards[false].SelectMany(cards => cards), .. boosted];
            family.TeleportCostReductionPercent = family.BoughtBoost(upgrades, FamilyUpgradeType.TeleportCost)?.Percent ?? 0;
            family.FoodRecoveryPercent = family.BoughtBoost(upgrades, FamilyUpgradeType.FoodAndSnacks)?.Percent ?? 0;
            family.PotionRecoveryPercent = family.BoughtBoost(upgrades, FamilyUpgradeType.Potions)?.Percent ?? 0;
        }

        // Only the highest level of a line counts, so the lower ones are not listed.
        public static void LoadRewards(this Family family, IEnumerable<FamilyUpgradeDto> upgrades, IFamilyUpgradeService capacities) =>
            family.ActiveRewards = upgrades
                .Where(s => family.IsOwned(s, capacities))
                .GroupBy(s => s.UpgradeType)
                .Select(s => s.MaxBy(bought => bought.UpgradeLevel)?.ItemVNum)
                .Concat(family.WonBonuses().Select(s => s.BonusItemVNum))
                .OfType<short>()
                .ToList();

        private static List<FamilyQuestDto> WonBonuses(this Family family) => family.Quests
            .Where(s => s.Progress.CompletedAt != null && s.Quest.Bonus != null)
            .GroupBy(s => s.Quest.Bonus)
            .Select(s => s.MaxBy(won => won.Quest.BonusLevel)?.Quest)
            .OfType<FamilyQuestDto>()
            .ToList();

        /// <summary>How much more a recovery item of this type restores for a member, from the shop's boost lines.</summary>
        public static short FamilyRecoveryPercent(this PlayerComponentBundle player, ItemType itemType) => itemType switch
        {
            ItemType.Potion => player.Family?.PotionRecoveryPercent ?? 0,
            ItemType.Food or ItemType.Snack => player.Family?.FoodRecoveryPercent ?? 0,
            _ => 0
        };

        /// <summary>A teleporter's or ship's fare once the family's reduced teleportation costs apply.</summary>
        public static long FamilyFare(this PlayerComponentBundle player, long fare) =>
            fare * (100 - (player.Family?.TeleportCostReductionPercent ?? 0)) / 100;

        /// <summary>The number a won bonus line with no BCard gives, held by its prize item; 0 when not won.</summary>
        public static int BonusValue(this Family? family, FamilyBonus bonus, IItemCatalog items) =>
            family?.Quests
                .Where(s => s.Progress.CompletedAt != null && s.Quest.Bonus == bonus)
                .MaxBy(s => s.Quest.BonusLevel)?.Quest.BonusItemVNum is { } vnum
                ? items.GetItem(vnum)?.EffectValue ?? 0
                : 0;

        private static IEnumerable<BCardDto> AttackAndDefenceBCards(short percent) =>
        [
            Card(BCardEffect.ItemAttackIncreased, percent),
            Card(BCardEffect.DodgeAndDefencePercentDefenceIncreased, percent),
        ];

        private static BCardDto Card(BCardEffect effect, int value) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = value };

        /// <summary>Puts the player in the family, or in none: the maximum HP of the NosMates goes with it.</summary>
        public static void SetFamily(this PlayerComponentBundle player, Family? family)
        {
            player.Family = family;
            foreach (var mate in player.Mates.Values)
            {
                mate.FamilyHpPercent = family?.MateHpPercent ?? 0;
            }
        }

        public static IReadOnlyList<BCardDto> FamilyBonusBCards(this PlayerComponentBundle player) =>
            player.Family?.BonusBCards ?? [];

        /// <summary>The attack and defence boost bought in the family shop covers the members' NosMates too, and one quest bonus is for them alone.</summary>
        public static IReadOnlyList<BCardDto> FamilyBonusBCards(this MateComponentBundle mate, ISessionRegistry sessions) =>
            sessions.GetSessionByCharacterId(mate.OwnerId) is { } session && session.TryGetCharacter(out var owner)
                ? owner.Family?.MateBonusBCards ?? []
                : [];
    }
}
