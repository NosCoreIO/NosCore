//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Tests.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    // quest.dat's PRIZE items for family quests 9115-9135 and 9147-9170 are family bonuses (Item.dat
    // DATA line 17-51 and a level), such as 13319 "Dodge Boost (Level 1)" for 9116 or 13532-13536
    // "Ancient Light Resistance Boost (Level 1-5)" for 9147-9151. What a bonus does is its prize item's
    // BCards.
    [TestClass]
    public class FamilyBonusesTests
    {
        private readonly List<FamilyQuestStatus> Quests = new();
        private bool InFamily = true;
        private CombatStats Stats;
        private readonly List<BCardDto> ItemCards = new();

        [TestMethod]
        public void ACompletedQuestGrantsItsBonus()
        {
            new Spec("A family that completed a quest whose prize is a family bonus has that bonus")
                .Given(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.Dodge, (byte)0, BCardEffect.DodgeAndDefencePercentDodgeIncreased, 50)
                .When(ReadingTheFamilysBonuses)
                .Then(TheFamilyShouldHave_AtLevel_, FamilyBonus.Dodge, (byte)0)
                .And(TheBonusCardsShouldBe_Of_, BCardEffect.DodgeAndDefencePercentDodgeIncreased, 50)
                .Execute();
        }

        [TestMethod]
        public void AQuestInProgressGrantsNothing()
        {
            new Spec("A quest not completed yet gives no bonus")
                .Given(AFamilyStillOn_, FamilyBonus.Dodge)
                .When(ReadingTheFamilysBonuses)
                .Then(TheFamilyShouldHaveNoBonus)
                .And(ThereShouldBeNoBonusCard)
                .Execute();
        }

        [TestMethod]
        public void ABonusIsWorkedOutOnceWhenTheFamilyLoads()
        {
            new Spec("The family's bonus cards are kept from its load, not rebuilt from the quests on each read")
                .Given(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.Dodge, (byte)0, BCardEffect.DodgeAndDefencePercentDodgeIncreased, 50)
                .When(ReadingTheFamilysBonuses)
                .And(TheFamilysQuestsAreClearedWithoutALoad)
                .Then(TheBonusCardsShouldBe_Of_, BCardEffect.DodgeAndDefencePercentDodgeIncreased, 50)
                .Execute();
        }

        [TestMethod]
        public void AQuestInProgressAfterAReloadGrantsNothing()
        {
            new Spec("Loading the family again after a bonus's quest is no longer completed takes the bonus away")
                .Given(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.Dodge, (byte)0, BCardEffect.DodgeAndDefencePercentDodgeIncreased, 50)
                .And(TheQuestIsNoLongerCompleted)
                .When(ReadingTheFamilysBonuses)
                .Then(TheFamilyShouldHaveNoBonus)
                .Execute();
        }

        [TestMethod]
        public void TheHighestLevelOfALineCounts()
        {
            new Spec("Ancient Fire Resistance Boost Levels 1 and 3 give the Level 3 bonus, +3, not both")
                .Given(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.AncientFireResistance, (byte)0, BCardEffect.ElementResistanceFireIncreased, 1)
                .And(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.AncientFireResistance, (byte)2, BCardEffect.ElementResistanceFireIncreased, 3)
                .When(ReadingTheFamilysBonuses)
                .Then(TheFamilyShouldHave_AtLevel_, FamilyBonus.AncientFireResistance, (byte)2)
                .And(TheBonusCardsShouldBe_Of_, BCardEffect.ElementResistanceFireIncreased, 3)
                .Execute();
        }

        [TestMethod]
        public void ABonusNosCoreCannotExpressGivesNoCard()
        {
            new Spec("Increased Gold in the Celestial Spire Catacombs has no BCard on its prize item, so it is won but adds no card")
                .Given(AFamilyThatCompleted_AtLevel_, FamilyBonus.CatacombsGold, (byte)0)
                .When(ReadingTheFamilysBonuses)
                .Then(TheFamilyShouldHave_AtLevel_, FamilyBonus.CatacombsGold, (byte)0)
                .And(ThereShouldBeNoBonusCard)
                .Execute();
        }

        [TestMethod]
        public void TheNosMateBonusIsForTheNosMatesAlone()
        {
            new Spec("NosMate Resistance/HP Boost goes to the members' NosMates and not to the members")
                .Given(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.NosMateResistanceAndHp, (byte)0, BCardEffect.MaxHpmpIncreasesMaximumHp, 10)
                .When(ReadingTheFamilysBonuses)
                .Then(ThereShouldBeNoBonusCard)
                .And(TheNosMatesGainHp_, 10)
                .Execute();
        }

        [TestMethod]
        public async Task AMemberFightsWithTheFamilysBonuses()
        {
            await new Spec("Dodge Boost and Ancient Water Resistance Boost Level 2 raise a member's dodge by 50 and water resistance by 2")
                .Given(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.Dodge, (byte)0, BCardEffect.DodgeAndDefencePercentDodgeIncreased, 50)
                .And(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.AncientWaterResistance, (byte)1, BCardEffect.ElementResistanceWaterIncreased, 2)
                .WhenAsync(ResolvingAMembersStatsAsync)
                .Then(TheDodgeShouldBeRaisedBy_, 50)
                .And(TheWaterResistanceShouldBe_, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberHitsTheKindsOfMonsterTheFamilyWonABonusAgainstHarder()
        {
            await new Spec("The damage bonuses against demons, angels and high-level dragons count for those monsters, and the two dragon lines add up")
                .Given(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.DamageToDemons, (byte)0, BCardEffect.IncreaseDamageToDemon, 3)
                .And(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.DamageToAngels, (byte)0, BCardEffect.IncreaseDamageToAngel, 3)
                .And(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.DamageToHighLevelDragons, (byte)0, BCardEffect.HugeSnowmanHighLevelDragonDamageIncreased, 2)
                .And(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.DamageToHighLevelDragonsFromAlzanor, (byte)0, BCardEffect.HugeSnowmanHighLevelDragonDamageIncreased, 2)
                .WhenAsync(ResolvingAMembersStatsAsync)
                .Then(ABlowOf1000On_OfType_ShouldDeal_, MonsterRace.People, (byte)3, 1030)
                .And(ABlowOf1000On_OfType_ShouldDeal_, MonsterRace.Celestial, (byte)0, 1030)
                .And(ABlowOf1000On_OfType_ShouldDeal_, MonsterRace.HighLevel, (byte)MonsterRaceType.Dragon, 1040)
                .And(ABlowOf1000On_OfType_ShouldDeal_, MonsterRace.LowLevel, (byte)MonsterRaceType.Animal, 1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterWithoutAFamilyHasNoBonus()
        {
            await new Spec("A character outside any family gets none of the bonuses")
                .Given(AFamilyThatCompleted_AtLevel_Giving_Of_, FamilyBonus.Dodge, (byte)0, BCardEffect.DodgeAndDefencePercentDodgeIncreased, 50)
                .And(TheCharacterLeftTheFamily)
                .WhenAsync(ResolvingAMembersStatsAsync)
                .Then(TheDodgeShouldBeRaisedBy_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public void TheHighestAttackAndDefenceBoostBoughtCounts()
        {
            new Spec("A family that bought Attack and Defence Power Boost Levels 1 and 2 gives +2% attack and +2% defence")
                .Given(AFamilyThatBought_AttackAndDefenceBoostLevels, (byte)2)
                .When(ReadingTheFamilysBonuses)
                .Then(TheBonusCardsShouldBe_Of_, BCardEffect.ItemAttackIncreased, 2)
                .And(TheBonusCardsShouldBe_Of_, BCardEffect.DodgeAndDefencePercentDefenceIncreased, 2)
                .Execute();
        }

        [TestMethod]
        public void NoBoostBoughtGivesNoCard()
        {
            new Spec("A family that bought no attack and defence boost gets no card from it")
                .Given(AFamilyThatBought_AttackAndDefenceBoostLevels, (byte)0)
                .When(ReadingTheFamilysBonuses)
                .Then(ThereShouldBeNoBonusCard)
                .Execute();
        }

        [TestMethod]
        public async Task AMemberDefendsWithTheBoughtBoost()
        {
            await new Spec("Attack and Defence Power Boost Level 6 raises a member's defence by 10%")
                .Given(AFamilyThatBought_AttackAndDefenceBoostLevels, (byte)6)
                .WhenAsync(ResolvingAMembersStatsAsync)
                .Then(TheDefenceShouldBeRaisedByTenPercent)
                .ExecuteAsync();
        }

        [TestMethod]
        public void TheHighestTeleportCostReductionBoughtCounts()
        {
            new Spec("A family that bought Reduced Teleportation and Ship Costs Levels 1 and 2 pays 50% less")
                .Given(AFamilyThatBought_TeleportCostLevels, (byte)2)
                .When(ReadingTheFamilysBonuses)
                .Then(TheTeleportCostReductionShouldBe_, (short)50)
                .And(ThereShouldBeNoBonusCard)
                .Execute();
        }

        [TestMethod]
        public async Task AMembersFareIsReduced()
        {
            await new Spec("A 50 000 gold ship fare costs a Level 3 family's member 12 500")
                .Given(AFamilyThatBought_TeleportCostLevels, (byte)3)
                .WhenAsync(ResolvingAMembersStatsAsync)
                .Then(TheFareOf_ShouldBe_, 50000L, 12500L)
                .ExecuteAsync();
        }

        [TestMethod]
        public void TheHighestRecoveryBoostsBoughtCount()
        {
            new Spec("A family that bought Improved Food and Snacks Level 1 and Improved Potions Levels 1 to 3 restores 5% and 15% more")
                .Given(AFamilyThatBought_FoodAnd_PotionLevels, (byte)1, (byte)3)
                .When(ReadingTheFamilysBonuses)
                .Then(TheFoodAndPotionRecoveryShouldBe_And_, (short)5, (short)15)
                .And(ThereShouldBeNoBonusCard)
                .Execute();
        }

        private byte _foodLevels;

        private byte _potionLevels;

        private void AFamilyThatBought_FoodAnd_PotionLevels(byte food, byte potions)
        {
            _foodLevels = food;
            _potionLevels = potions;
        }

        private void TheFoodAndPotionRecoveryShouldBe_And_(short food, short potions)
        {
            Assert.AreEqual(food, _family.FoodRecoveryPercent);
            Assert.AreEqual(potions, _family.PotionRecoveryPercent);
        }

        private byte _boostLevels;

        private byte _teleportLevels;

                private void AFamilyThatBought_TeleportCostLevels(byte levels) => _teleportLevels = levels;

        private void TheTeleportCostReductionShouldBe_(short percent) => Assert.AreEqual(percent, _family.TeleportCostReductionPercent);

        private void TheFareOf_ShouldBe_(long fare, long expected) => Assert.AreEqual(expected, _fares(fare));

        private System.Func<long, long> _fares = f => f;

        private static readonly short[] BoostPercents = [1, 2, 4, 6, 8, 10];

        private void AFamilyThatBought_AttackAndDefenceBoostLevels(byte levels) => _boostLevels = levels;

        private IEnumerable<FamilyUpgradeDto> Upgrades => BoostPercents.Select((percent, level) => new FamilyUpgradeDto
        {
            ItemVNum = (short)(9679 + level), UpgradeType = FamilyUpgradeType.AttackAndDefence, UpgradeLevel = (byte)level, Percent = percent,
        }).Concat(new short[] { 25, 50, 75 }.Select((percent, level) => new FamilyUpgradeDto
        {
            ItemVNum = (short)(9688 + level), UpgradeType = FamilyUpgradeType.TeleportCost, UpgradeLevel = (byte)level, Percent = percent,
        })).Concat(new short[] { 5, 10, 15 }.Select((percent, level) => new FamilyUpgradeDto
        {
            ItemVNum = (short)(9685 + level), UpgradeType = FamilyUpgradeType.FoodAndSnacks, UpgradeLevel = (byte)level, Percent = percent,
        })).Concat(new short[] { 5, 10, 15 }.Select((percent, level) => new FamilyUpgradeDto
        {
            ItemVNum = (short)(9691 + level), UpgradeType = FamilyUpgradeType.Potions, UpgradeLevel = (byte)level, Percent = percent,
        }));

        private void TheDefenceShouldBeRaisedByTenPercent() => Assert.AreEqual(Baseline.Defence * 110 / 100, Stats.Defence);

        private void AFamilyThatCompleted_AtLevel_(FamilyBonus bonus, byte level) => Quests.Add(Quest(bonus, level, completed: true));

        private void AFamilyThatCompleted_AtLevel_Giving_Of_(FamilyBonus bonus, byte level, BCardEffect effect, int value)
        {
            var quest = Quest(bonus, level, completed: true);
            ItemCards.Add(new BCardDto { ItemVNum = quest.Quest.BonusItemVNum, Type = effect.Type(), SubType = effect.SubType(), FirstData = value });
            Quests.Add(quest);
        }

        private void TheQuestIsNoLongerCompleted() => Quests[0] = Quests[0] with { Progress = new FamilyQuestProgressDto { FamilyId = 1, QuestId = Quests[0].Quest.QuestId } };

        private void TheFamilysQuestsAreClearedWithoutALoad() => _family.Quests = [];

        private void AFamilyStillOn_(FamilyBonus bonus) => Quests.Add(Quest(bonus, 0, completed: false));

        private void TheCharacterLeftTheFamily() => InFamily = false;

        private FamilyQuestStatus Quest(FamilyBonus bonus, byte level, bool completed) => new(
            new FamilyQuestDto
            {
                QuestId = (short)(9100 + Quests.Count), Kind = FamilyQuestKind.Achievement, Bonus = bonus, BonusLevel = level,
                BonusItemVNum = (short)(13300 + Quests.Count),
            },
            new FamilyQuestProgressDto { FamilyId = 1, QuestId = (short)(9100 + Quests.Count), CompletedAt = completed ? Instant.FromUnixTimeSeconds(0) : null });

        private Family _family = new();

        private Family Family()
        {
            var family = new Family { FamilyId = 1, Name = "Testers", Quests = Quests.ToList(), AttackAndDefenceBoost = _boostLevels, TeleportCostReduction = _teleportLevels,
                ImprovedFood = _foodLevels, ImprovedPotions = _potionLevels };
            family.LoadBonuses(new CardCatalog([], ItemCards, []), Upgrades);
            return family;
        }

        private void ReadingTheFamilysBonuses() => _family = Family();

        private IReadOnlyDictionary<FamilyBonus, byte> Won => _family.Bonuses;

        private IReadOnlyList<BCardDto> Cards => _family.BonusBCards;

        private async Task ResolvingAMembersStatsAsync()
        {
            var world = await TestWorld.CreateAsync();
            var character = (await world.CreateSessionAsync()).Character;
            character.Level = 50;
            character.Class = CharacterClassType.Swordsman;
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>());
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            world.Inject(buffs.Object);
            world.Inject(equipment.Object);
            world.Inject<IPassiveSkillService>(world.Create<PassiveSkillService>());
            var provider = world.Create<BattleStatsProvider>();

            character.Family = null;
            Baseline = provider.GetStats(character);
            character.Family = InFamily ? Family() : null;
            Stats = provider.GetStats(character);
            _fares = fare => character.FamilyFare(fare);
        }

        private CombatStats Baseline;

        private void TheFamilyShouldHave_AtLevel_(FamilyBonus bonus, byte level) => Assert.AreEqual(level, Won[bonus]);

        private void TheFamilyShouldHaveNoBonus() => Assert.AreEqual(0, Won.Count);

        private void TheBonusCardsShouldBe_Of_(BCardEffect effect, int value)
        {
            var card = Cards.Single(s => s.Effect() == effect);
            Assert.AreEqual(value, card.FirstData);
        }

        private void TheNosMatesGainHp_(int percent) => Assert.AreEqual(percent, _family.MateHpPercent);

        private void ThereShouldBeNoBonusCard() => Assert.AreEqual(0, Cards.Count);

        private void TheDodgeShouldBeRaisedBy_(int value)
        {
            Assert.AreEqual(Baseline.DefenceDodge + value, Stats.DefenceDodge);
            Assert.AreEqual(Baseline.DistanceDefenceDodge + value, Stats.DistanceDefenceDodge);
        }

        private void TheWaterResistanceShouldBe_(int value) => Assert.AreEqual(Baseline.WaterResistance + value, Stats.WaterResistance);

        private void ABlowOf1000On_OfType_ShouldDeal_(MonsterRace race, byte raceType, int damage) =>
            Assert.AreEqual(damage, DamageModifiers.ApplyDealtPercent(Stats, new CombatStats { IsMonster = true, Race = race, RaceType = raceType }, 1000));
    }
}
