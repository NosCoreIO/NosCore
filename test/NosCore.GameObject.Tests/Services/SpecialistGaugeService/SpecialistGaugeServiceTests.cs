//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.SpecialistGaugeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.SpecialistGaugeService
{
    [TestClass]
    public class SpecialistGaugeServiceTests
    {
        private const short SpecialistCard = 912;
        private const short EnhancementCard = 4140;
        private const short BaseDefence = 4168;
        private const short BetterDefence = 4169;
        private const short LesserSync = 4352;
        private const short NormalSync = 4353;
        private const short HighSync = 4354;
        private const short GravityOverload = 4355;
        private const short Skill = 1856;

        private TestWorld World;
        private ClientSession Session;
        private BuffService Buffs;
        private ISpecialistGaugeService Gauge;
        private Mock<INpcCombatCatalog> SkillCards;
        private Mock<IGameEventDispatcher> Events;
        private SkillInfo Spent;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Events = World.Freeze<Mock<IGameEventDispatcher>>();
            SkillCards = World.Freeze<Mock<INpcCombatCatalog>>();
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns([]);
            foreach (var (cardId, group) in new[]
            {
                (EnhancementCard, EnhancementCard), (BaseDefence, BaseDefence), (BetterDefence, BaseDefence),
                (LesserSync, LesserSync), (NormalSync, LesserSync), (HighSync, LesserSync),
                (GravityOverload, LesserSync),
            })
            {
                cards.Setup(c => c.GetCard(cardId)).Returns(new CardDto
                {
                    CardId = cardId, GroupId = group, Level = (byte)(cardId - group + 1), Duration = 600,
                });
            }

            cards.Setup(c => c.GetWeakerCard(BetterDefence)).Returns(() => cards.Object.GetCard(BaseDefence));

            Buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(Buffs);
            var item = InventoryItemInstance.Create(World.GenerateItemProvider().Create(SpecialistCard, 1), Session.Character.CharacterId);
            World.InventoryService.AddItemToPocket(Session.Character, item);
            item.Type = NoscorePocketType.Wear;
            item.Slot = (short)EquipmentType.Sp;
            Session.Character.Transform();
        }

        [TestMethod]
        public async Task ACastFillsTheTokenBar()
        {
            await new Spec("A skill's gauge points and its lucky token fill the bar, which shows what is over and the tokens held")
                .Given(TheSpecialistFillsATokenBar)
                .And(TheSkillCarries_, new[]
                {
                    Card(BCardEffect.TokenSystemGaugeIncrease, 30), Card(BCardEffect.TokenSystemChanceToGainTokens, 20, 1),
                })
                .And(TheRollIs_, 19)
                .WhenAsync(TheSkillIsCastAsync)
                .Then(TheBarShouldShow_Points_Tokens, 30, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBarStopsAtThreeTokens()
        {
            await new Spec("The token bar holds three tokens at most")
                .Given(TheSpecialistFillsATokenBar)
                .WhenAsync(TheBarGains_, 450)
                .Then(TheBarShouldShow_Points_Tokens, 0, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASpecialistWithoutABarFillsNothing()
        {
            await new Spec("A specialist that has no bar gains no points")
                .Given(TheSpecialistHasNoBar)
                .WhenAsync(TheBarGains_, 50)
                .Then(TheCharacterShouldHold_Points, 0)
                .And(NoBarShouldBeShown)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(199, false)]
        [DataRow(200, true)]
        public async Task ASkillRequiringTokensNeedsThemHeld(int points, bool castable)
        {
            await new Spec("A skill that requires two tokens can only be cast while two are held")
                .Given(TheSpecialistFillsATokenBar)
                .And(TheSkillCarries_, new[] { Card(BCardEffect.TokenSystemRequiresTokens, 2) })
                .WhenAsync(TheBarGains_, points)
                .Then(TheSkillShouldBeCastable_, castable)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TokensStayWithoutTheEnhancement()
        {
            await new Spec("Without token enhancement a skill keeps its normal card and spends no token")
                .Given(TheSpecialistFillsATokenBar)
                .AndAsync(TheBarGains_, 300)
                .WhenAsync(ADefenceSkillStrikesAsync)
                .Then(TheSkillShouldGive_, new[] { BaseDefence })
                .And(TheCharacterShouldHold_Points, 300)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheEnhancementBuysTheBestAffordableLine()
        {
            await new Spec("Under token enhancement a skill spends what its best affordable line costs, gives that card instead of the normal one of its family, and ends the enhancement")
                .Given(TheSpecialistFillsATokenBar)
                .AndAsync(TheBarGains_, 250)
                .AndAsync(TokenEnhancementIsActiveAsync)
                .WhenAsync(ADefenceSkillStrikesAsync)
                .Then(TheSkillShouldGive_, new[] { BetterDefence })
                .And(TheBarShouldShow_Points_Tokens, 50, 0)
                .And(TokenEnhancementShouldBeOver)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheEnhancementWaitsWhileNoLineIsAffordable()
        {
            await new Spec("Token enhancement stays when no line can be paid")
                .Given(TheSpecialistFillsATokenBar)
                .AndAsync(TheBarGains_, 99)
                .AndAsync(TokenEnhancementIsActiveAsync)
                .WhenAsync(ADefenceSkillStrikesAsync)
                .Then(TheSkillShouldGive_, new[] { BaseDefence })
                .And(TheCharacterShouldHold_Points, 99)
                .And(TokenEnhancementShouldStillBeActive)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(99, (short)0)]
        [DataRow(100, LesserSync)]
        [DataRow(200, NormalSync)]
        [DataRow(300, HighSync)]
        public async Task EachStepOfTheSynchronisationBarGivesItsCard(int points, short card)
        {
            await new Spec("Reaching a step of the synchronisation bar gives the card of that step")
                .Given(TheSpecialistFillsASynchronisationBar)
                .WhenAsync(TheBarGains_, points)
                .Then(TheCharacterShouldOnlyHoldTheStep_, card)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSynchronisationBarStartsOverWhenItsLastCardEnds()
        {
            await new Spec("A full synchronisation bar gains nothing until the high card runs out, then starts from zero")
                .Given(TheSpecialistFillsASynchronisationBar)
                .AndAsync(TheBarGains_, 300)
                .AndAsync(TheBarGains_, 40)
                .And(TheCharacterShouldHold_Points, 300)
                .WhenAsync(TheCardRunsOutAsync_, HighSync)
                .Then(TheBarShouldShow_Points_Tokens, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALowerCardRunningOutKeepsThePoints()
        {
            await new Spec("A lower synchronisation card running out leaves the bar as it is")
                .Given(TheSpecialistFillsASynchronisationBar)
                .AndAsync(TheBarGains_, 150)
                .WhenAsync(TheCardRunsOutAsync_, LesserSync)
                .Then(TheCharacterShouldHold_Points, 150)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingShowsAnEmptyBarAndReturningHidesIt()
        {
            await new Spec("The bar opens empty on transforming and closes on returning to normal")
                .Given(TheSpecialistFillsATokenBar)
                .AndAsync(TheBarGains_, 120)
                .AndAsync(TheBarIsResetAsync)
                .And(TheBarShouldShow_Points_Tokens, 0, 0)
                .WhenAsync(ReturningToNormalAsync)
                .Then(TheBarShouldBeHidden)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardThatFillsTheBarPulsesItsPoints()
        {
            await new Spec("A card carrying gauge points adds them at every step")
                .Given(TheSpecialistFillsATokenBar)
                .AndAsync(TheCharacterHolds_, Card(BCardEffect.TokenSystemGaugeIncrease, 10, third: 1))
                .WhenAsync(TwoSecondsPassAsync)
                .Then(TheBarShouldHaveBeenGiven_, new[] { 10 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HitsTakenFillTheBarAsOftenAsTheCardAllows()
        {
            await new Spec("A defence card adds its points for each hit taken, up to the number of hits it allows")
                .Given(TheSpecialistFillsATokenBar)
                .AndAsync(TheCharacterHolds_, Card(BCardEffect.GaugeIncreasedOnDamageTaken, 15, 2))
                .WhenAsync(ThreeHitsAreTakenAsync)
                .Then(TheBarShouldHaveBeenGiven_, new[] { 15, 15 })
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(199, 0)]
        [DataRow(200, 25)]
        public async Task SpareTokensStrengthenTheAttack(int points, int bonus)
        {
            await new Spec("A card that rewards held tokens raises the attack only while enough are held")
                .Given(TheSpecialistFillsATokenBar)
                .AndAsync(TheCharacterHolds_, Card(BCardEffect.AttackForSpareBatteryTokens, 2, 25))
                .WhenAsync(TheBarGains_, points)
                .Then(TheAttackShouldBeRaisedBy_Percent, bonus)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(60, (short)0)]
        [DataRow(61, LesserSync)]
        [DataRow(180, NormalSync)]
        [DataRow(300, HighSync)]
        public async Task SharpnessGivesTheCardOfItsStep(int points, short card)
        {
            await new Spec("Sharpness gives the card of the step it reaches")
                .Given(TheSpecialistFillsASharpnessBar)
                .And(TheSkillCarries_, new[] { Card(BCardEffect.HeatAndGravityGainSharpness, points) })
                .WhenAsync(TheSkillIsCastAsync)
                .Then(TheCharacterShouldOnlyHoldTheStep_, card)
                .And(TheBarShouldShow_OutOf_, points, 300)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LosingPointsFallsBackToTheLowerCard()
        {
            await new Spec("A skill that costs heat takes the bar back to the card of the lower step")
                .Given(TheSpecialistFillsAHeatBar)
                .AndAsync(TheBarGains_, 75)
                .And(TheSkillCarries_, new[] { Card(BCardEffect.FuelPointsLoseHeat, 40) })
                .WhenAsync(TheSkillIsCastAsync)
                .Then(TheCharacterShouldOnlyHoldTheStep_, LesserSync)
                .And(TheBarShouldShow_OutOf_, 35, 100)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, 3)]
        [DataRow(50, 9)]
        [DataRow(100, 15)]
        public async Task ASkillHitsHarderTheHotterTheBar(int heat, int percent)
        {
            await new Spec("A skill that grows with heat adds between its lowest and highest share of attack")
                .Given(TheSpecialistFillsAHeatBar)
                .AndAsync(TheBarGains_, heat)
                .WhenAsync(ASkillStrikesWith_, new[] { Card(BCardEffect.HeatPointsAttackByHeatPoints, 3, 15) })
                .Then(TheStrikeShouldAdd_AttackAndDeal_Percent, percent, 100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFinalShotBurnsAllHeat()
        {
            await new Spec("A skill that consumes all heat deals half of the consumed points more in percent and leaves the bar empty")
                .Given(TheSpecialistFillsAHeatBar)
                .AndAsync(TheBarGains_, 80)
                .WhenAsync(ASkillStrikesWith_, new[] { Card(BCardEffect.HeatAndGravityConsumeHeatForDamage, 50) })
                .Then(TheStrikeShouldAdd_AttackAndDeal_Percent, 0, 140)
                .And(TheBarShouldShow_OutOf_, 0, 100)
                .And(TheCharacterShouldOnlyHoldTheStep_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(69, 0)]
        [DataRow(70, 1)]
        public async Task EnemiesAreOnlyPulledUnderHighHeating(int heat, int lines)
        {
            await new Spec("The pull that needs High Heating stays off the skill below that step")
                .Given(TheSpecialistFillsAHeatBar)
                .AndAsync(TheBarGains_, heat)
                .WhenAsync(ASkillStrikesWith_, new[] { Card(BCardEffect.HeatPointsPullEnemiesOnHighHeating, 2, 4) })
                .Then(TheStrikeShouldKeep_Lines, lines)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastStepCostsItsPointsEvenWhenItsCardEndsInTheSameTick()
        {
            await new Spec("The side effect of a card that starts just before the card ends still empties the bar")
                .Given(TheSpecialistFillsAHeatBar)
                .AndAsync(ACardLosing_HeatAfter_OfItsSixSecondsAsync, 90, 58)
                .WhenAsync(TenSecondsPassAsync)
                .Then(TheBarShouldHaveBeenGiven_, new[] { -90 })
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BCardEffect.HeatPointsAttackRangeByHeatPoints, 1)]
        [DataRow(BCardEffect.HeatPointsAttackByHeatPoints, 0)]
        public async Task HeatThatMovesTheAttackRangeIsToldToTheClient(BCardEffect effect, int times)
        {
            await new Spec("A card whose range follows the heat tells the new range whenever the heat changes")
                .Given(TheSpecialistFillsAHeatBar)
                .AndAsync(TheCharacterHoldsACardWithAsync_, effect)
                .WhenAsync(TheBarGains_, 10)
                .Then(TheRangeShouldBeTold_Times, times)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(29, 0, (short)0)]
        [DataRow(35, 0, LesserSync)]
        [DataRow(0, 35, NormalSync)]
        [DataRow(40, 30, HighSync)]
        [DataRow(41, 30, LesserSync)]
        [DataRow(95, 88, GravityOverload)]
        public async Task GravityGivesTheCardOfItsStrongerSideOrOfTheirBalance(int gravity, int antiGravity, short card)
        {
            await new Spec("The higher of the two gravity values picks the card, unless both are high enough and close to each other")
                .Given(TheSpecialistFillsAGravityBar)
                .WhenAsync(TheBarGains_And_, gravity, antiGravity)
                .Then(TheCharacterShouldOnlyHoldTheStep_, card)
                .And(TheBarShouldShow_OutOf_, gravity, antiGravity)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGravitationSkillDrawsFromTheOtherSide()
        {
            await new Spec("A gravitation skill adds to its side and takes from the other")
                .Given(TheSpecialistFillsAGravityBar)
                .AndAsync(TheBarGains_And_, 10, 20)
                .And(TheSkillCarries_, new[] { Card(BCardEffect.HeatAndGravityGainGravity, 25, 15) })
                .WhenAsync(TheSkillIsCastAsync)
                .Then(TheBarShouldShow_OutOf_, 35, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABasicAttackWearsTheFieldDown()
        {
            await new Spec("The card of an excessive field takes points off with each basic attack")
                .Given(TheSpecialistFillsAGravityBar)
                .AndAsync(TheBarGains_And_, 20, 10)
                .AndAsync(TheCharacterHolds_, Card(BCardEffect.SquadAndGravityGravPointsReducedPerBasicAttack, 2))
                .WhenAsync(ABasicAttackIsMadeAsync)
                .Then(TheBarShouldShow_OutOf_, 18, 10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBlackHoleSwallowsBothFields()
        {
            await new Spec("A black hole grows with both values and leaves them empty")
                .Given(TheSpecialistFillsAGravityBar)
                .AndAsync(TheBarGains_And_, 60, 40)
                .WhenAsync(ASkillStrikesWith_, new[] { Card(BCardEffect.HeatAndGravityDamageFromGravityPool, 20) })
                .Then(TheStrikeShouldAdd_AttackAndDeal_Percent, 0, 120)
                .And(TheBarShouldShow_OutOf_, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(15, 125, 0)]
        [DataRow(14, 100, 14)]
        public async Task FuelIsOnlySpentWhenThereIsEnough(int fuel, int damage, int left)
        {
            await new Spec("A skill burns its fuel for more damage, or lands without it and burns nothing")
                .Given(TheSpecialistFillsAFuelBar)
                .AndAsync(TheBarGains_, fuel)
                .WhenAsync(ASkillStrikesWith_, new[] { Card(BCardEffect.FuelPointsSpentForDamage, 15, 25) })
                .Then(TheStrikeShouldAdd_AttackAndDeal_Percent, 0, damage)
                .And(TheBarShouldShow_OutOf_, left, 100)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(15, BetterDefence)]
        [DataRow(14, BaseDefence)]
        public async Task FuelBuysTheBetterCard(int fuel, short card)
        {
            await new Spec("The card fuel pays for replaces the weaker one the skill gives anyway")
                .Given(TheSpecialistFillsAFuelBar)
                .AndAsync(TheBarGains_, fuel)
                .WhenAsync(ASkillStrikesWith_, new[]
                {
                    Card(BCardEffect.BuffChanceCausing, 100, BaseDefence),
                    Card(BCardEffect.FuelPointsConsumeForEffect, 15, BetterDefence),
                })
                .Then(TheSkillShouldCause_, card)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AllFuelTurnsIntoHp()
        {
            await new Spec("Every ten points of the emptied bar give back two percent of the HP")
                .Given(TheSpecialistFillsAFuelBar)
                .AndAsync(TheBarGains_, 57)
                .WhenAsync(ASkillStrikesWith_, new[] { Card(BCardEffect.FrozenDebuffAllFuelConsumedForHp, 10, 2) })
                .Then(TheSkillShouldGiveBack_PercentOfTheHp, 10)
                .And(TheBarShouldShow_OutOf_, 0, 100)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(10, 49, true, 0)]
        [DataRow(10, 50, false, 0)]
        [DataRow(9, 0, false, 9)]
        public async Task FuelMayResetTheCooldown(int fuel, int roll, bool reset, int left)
        {
            await new Spec("Ten points of fuel buy an even chance to reset the cooldown")
                .Given(TheSpecialistFillsAFuelBar)
                .AndAsync(TheBarGains_, fuel)
                .And(TheRollIs_, roll)
                .And(TheSkillCarries_, new[] { Card(BCardEffect.FuelPointsConsumeForCooldownReset, 10, 50) })
                .ThenAsync(TheCooldownShouldBeReset_Async, reset)
                .And(TheBarShouldShow_OutOf_, left, 100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FuellingCostsMp()
        {
            await new Spec("Fuelling takes a tenth of the maximum MP and adds its fuel")
                .Given(TheSpecialistFillsAFuelBar)
                .And(TheCharacterHasAThousandMp)
                .And(TheSkillCarries_, new[] { Card(BCardEffect.MaxMpSpentForFuelPoints, 10, 80) })
                .WhenAsync(TheSkillIsCastAsync)
                .Then(TheBarShouldShow_OutOf_, 80, 100)
                .And(TheCharacterShouldHave_Mp, 900)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFuelledCardGivesWayOnceTheFuelRunsOut()
        {
            await new Spec("A card that burns fuel becomes the weaker card of its family when the bar is empty")
                .Given(TheSpecialistFillsAFuelBar)
                .AndAsync(TheBarGains_, 4)
                .AndAsync(TheCharacterIsFuelledAsync)
                .WhenAsync(TheBarGains_, -4)
                .Then(TheCharacterShouldOnlyHold_, BaseDefence)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task SomeLinesOnlyCountWhileAnotherCardIsHeld(bool balanced)
        {
            await new Spec("The resistance and damage lines that name another card only count while it is held")
                .GivenAsync(TheCharacterHoldsHighSync_, balanced)
                .WhenAsync(TheCharacterHoldsLinesNamingHighSyncAsync)
                .Then(TheResistancesShouldRiseBy_AndTheDamageFallBy_, balanced ? 15 : 0, balanced ? 20 : 0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true, 0)]
        [DataRow(false, 40)]
        public async Task ABalancedFieldMakesHyperGravityFree(bool balanced, int cost)
        {
            await new Spec("A skill that names a card costs no MP while its caster holds it")
                .GivenAsync(TheCharacterHoldsHighSync_, balanced)
                .And(TheCharacterHasAThousandMp)
                .And(TheSkillCarries_, new[] { Card(BCardEffect.MpCostReducedWhileBuffActive, 100, HighSync) })
                .Then(TheSkillShouldCost_Mp, cost)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true, 330, 130)]
        [DataRow(false, 330, 100)]
        [DataRow(true, 100, 110)]
        public async Task TheLastSkillGrowsWithTheSynchronisation(bool synchronised, int points, int percent)
        {
            await new Spec("The strongest skill deals ten percent more for each level of the synchronisation card its caster holds")
                .Given(TheSpecialistFillsASynchronisationBar)
                .AndAsync(TheBarGains_, points)
                .AndAsync(TheSynchronisationCardCarriesAHero_, synchronised)
                .WhenAsync(ASkillStrikesWith_, new[] { Card(BCardEffect.HeroSummonAndSyncFinalDamagePerSyncBuffLevel, 10) })
                .Then(TheStrikeShouldAdd_AttackAndDeal_Percent, 0, percent)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true, 6)]
        [DataRow(false, 0)]
        public async Task ABlessingGrowsWithTheSynchronisation(bool synchronised, int percent)
        {
            await new Spec("A synchronised specialist's blessing adds three percent of attack for each level")
                .Given(TheSpecialistFillsASynchronisationBar)
                .AndAsync(TheBarGains_, 200)
                .AndAsync(TheSynchronisationCardCarriesAHero_, synchronised)
                .WhenAsync(TheCharacterIsBlessedWithAsync_, Card(BCardEffect.HeroSummonAndSyncAttackWithDimensionalSynchronisation, 3))
                .Then(TheBlessingShouldAdd_Percent, percent)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, 0)]
        [DataRow(2, 4)]
        [DataRow(6, 10)]
        public async Task TheAttackGrowsWithEachAttackMade(int attacks, int percent)
        {
            await new Spec("A card that grows with each attack adds two percent for each, five times at most")
                .GivenAsync(TheCharacterIsBlessedWithAsync_, Card(BCardEffect.AttackPerStack, 2, 5))
                .WhenAsync(TheCharacterAttacks_Times, attacks)
                .Then(TheBlessingShouldAdd_Percent, percent)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(false, 10, 20)]
        [DataRow(true, 15, 21)]
        public async Task ABlessingBringsTheHeroMoreOftenAndStronger(bool blessed, int chance, int share)
        {
            await new Spec("A blessing adds to the chance of the hero and raises the hero's share of the damage")
                .GivenAsync(TheCharacterIsBlessedWithAsync_, Card(BCardEffect.HeroSummonAndSyncHeroSummonChanceOnAttackSkill, 10, 20))
                .WhenAsync(TheHeroIsBlessedAsync_, blessed)
                .Then(TheHeroShouldComeAt_WithAShareOf_, chance, share)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BCardEffect.LordCalvinasSummonDragonChance)]
        [DataRow(BCardEffect.LordCalvinasSummonFireDragonChance)]
        [DataRow(BCardEffect.LordCalvinasSummonIceDragonChance)]
        [DataRow(BCardEffect.LordCalvinasSummonMoonlightDragonChance)]
        [DataRow(BCardEffect.SeSpecialistSummonLightDragonChance)]
        public async Task ADragonsBlessingMaySummonItsDragonOnAnyAttack(BCardEffect effect)
        {
            await new Spec("A dragon's blessing may bring its dragon on any attack")
                .GivenAsync(TheCharacterIsBlessedWithAsync_, Card(effect, 5, 70))
                .Then(ADragonShouldComeAt_WithAShareOf_, 5, 70)
                .ExecuteAsync();
        }

        private void ADragonShouldComeAt_WithAShareOf_(int chance, int share)
        {
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            Assert.AreEqual(new DragonStrike(chance, share), World.Create<BattleStatsProvider>().GetStats(Session.Character).DragonStrikes?.Single());
        }

        [TestMethod]
        [DataRow(79, 30)]
        [DataRow(80, 20)]
        public async Task HelpingSomeoneLowOnHpFillsTheHolyEnergy(int hpPercent, int energy)
        {
            await new Spec("Healing someone who has less than 80% of their HP fills the bar")
                .Given(TheSpecialistFillsAHolyEnergyBar)
                .AndAsync(TheBarGains_, 20)
                .WhenAsync(SomeoneWith_PercentOfTheirHpIsHelpedAsync, hpPercent)
                .Then(TheBarShouldShow_OutOf_, energy, 101)
                .And(TheCharacterShouldOnlyHold_, LesserSync)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(15, 60, NormalSync)]
        [DataRow(16, 55, NormalSync)]
        [DataRow(17, 50, LesserSync)]
        public async Task HolyEnergyRunsOutWithoutACast(int seconds, int energy, short card)
        {
            await new Spec("Holy energy stays for 16 seconds after the last cast, then 5 leave every second")
                .Given(TheSpecialistFillsAHolyEnergyBar)
                .AndAsync(TheBarGains_, 60)
                .WhenAsync(SecondsPassSinceTheLastCastAsync, seconds)
                .Then(TheCharacterShouldHold_Points, energy)
                .And(TheCharacterShouldOnlyHold_, card)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullHolyEnergyBarStaysFull()
        {
            await new Spec("A cast on a full holy energy bar leaves it full")
                .Given(TheSpecialistFillsAHolyEnergyBar)
                .AndAsync(TheBarGains_, 100)
                .WhenAsync(TheBarGains_, 5)
                .Then(TheBarShouldShow_OutOf_, 100, 101)
                .And(TheCharacterShouldOnlyHold_, HighSync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DyingEmptiesTheHolyEnergy()
        {
            await new Spec("A holy energy bar is empty as soon as its holder dies")
                .Given(TheSpecialistFillsAHolyEnergyBar)
                .AndAsync(TheBarGains_, 60)
                .And(TheCharacterDies)
                .WhenAsync(SecondsPassSinceTheLastCastAsync, 1)
                .Then(TheBarShouldShow_OutOf_, 0, 101)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, SkillCastRefusal.HolyEnergyNotFull)]
        [DataRow(97, SkillCastRefusal.HolyEnergyNotFull)]
        [DataRow(99, SkillCastRefusal.HolyEnergyNotFull)]
        [DataRow(100, SkillCastRefusal.None)]
        public async Task HolyTotemRequiresFullHolyEnergy(int energy, SkillCastRefusal expected)
        {
            TheSpecialistFillsAHolyEnergyBar();
            await TheBarGains_(energy);
            var skill = new CharacterSkill { SkillVNum = 872, Skill = new SkillDto { SkillVNum = 872, CastId = 6 } };

            var refusal = World.Create<SkillCastService>().Check(Session.Character, skill, out _);

            Assert.AreEqual(expected, refusal);
            TheCharacterShouldHold_Points(energy);
        }

        [TestMethod]
        [DataRow(25, 15, true)]
        [DataRow(10, 0, false)]
        public async Task OtherSummonsStillLeaveWhenTheirSummonersGaugeRunsOut(int heat, int left, bool stays)
        {
            TheSpecialistFillsAHeatBar();
            await TheBarGains_(heat);
            var (_, summon) = await SummonWithGaugeDrainAsync(100, 101, BCardEffect.FuelPointsLoseHeat);

            World.Clock.AdvanceSeconds(2);
            await Buffs.TickAsync(summon);

            TheCharacterShouldHold_Points(left);
            Assert.AreEqual(stays, summon.IsAlive);
        }

        [TestMethod]
        [DataRow(0, 6, 1, DisplayName = "the totem disappears a second after its sixth beat")]
        [DataRow(1000, 6, 1, DisplayName = "casting a second later gives the same six beats")]
        [DataRow(0, 5, 5, DisplayName = "a late map tick still pays for exactly six beats")]
        public async Task TheHolyTotemLeavesWithFortyEnergyLeft(int castDelayMs, int beatsBeforeLastTick, int secondsToLastTick)
        {
            TheSpecialistFillsAHolyEnergyBar();
            await TheBarGains_(100);
            World.Clock.Advance(Duration.FromMilliseconds(castDelayMs));
            var (summons, totem) = await SummonWithGaugeDrainAsync(2349, 4026, BCardEffect.SummonAndRecoverHpHolyEnergyEmptied);
            var map = Session.Character.MapInstance;

            for (var beat = 1; beat <= beatsBeforeLastTick; beat++)
            {
                World.Clock.Advance(Duration.FromMilliseconds(beat == 1 ? 1200 : 2000));
                await summons.TickAsync(map);
                Assert.IsTrue(totem.IsAlive);
                await Buffs.TickAsync(totem);
                TheCharacterShouldHold_Points(100 - beat * 10);
            }

            World.Clock.AdvanceSeconds(secondsToLastTick);
            await summons.TickAsync(map);

            Assert.IsFalse(totem.IsAlive);
            TheCharacterShouldHold_Points(40);
            Assert.IsFalse(map.LastPackets.OfType<BfPacket>().Any(p => p.Buff?.BuffId == 4026));
            PacketAssert.AreEqual(totem.GenerateOut(), map.LastPackets.OfType<OutPacket>().Single());
            PacketAssert.AreEqual(new DiePacket
            {
                VisualType = VisualType.Monster, VisualId = totem.VisualId,
                TargetVisualType = VisualType.Monster, TargetId = totem.VisualId,
            }, map.LastPackets.OfType<DiePacket>().Single());
            PacketAssert.AreEqual(new CModePacket { VisualType = VisualType.Monster, VisualId = totem.VisualId, Morph = -1 },
                map.LastPackets.OfType<CModePacket>().Single());
            PacketAssert.AreEqual(totem.GenerateEff(18), map.LastPackets.OfType<EffectPacket>().Single());
        }

        private async Task<(SummonService, MonsterComponentBundle)> SummonWithGaugeDrainAsync(short vnum, short cardId, BCardEffect drain)
        {
            Events.Setup(e => e.RaiseAsync(It.IsAny<SpecialistGaugeFilledEvent>()))
                .Returns((SpecialistGaugeFilledEvent filled) => Gauge.FillAsync(filled.Character, filled.Points, filled.SecondPoints));
            World.Inject(new List<NpcMonsterDto> { new() { NpcMonsterVNum = vnum, MaxHp = 20170, LosesHpOverTime = true } });
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            var summons = World.Create<SummonService>();
            await summons.SummonAsync(Session.Character, [Card(BCardEffect.SummonsSummons, 1, vnum)]);
            var summon = Session.Character.MapInstance.EnumerateMonsters().Single(m => m.VNum == vnum);
            World.Clock.Advance(Duration.FromMilliseconds(300));
            await Buffs.ApplyAsync(summon, new CardDto { CardId = cardId, Duration = 600 }, [Card(drain, 10, third: 1)], summon);
            return (summons, summon);
        }

        private void TheSpecialistFillsAHolyEnergyBar() => UseBar(SpecialistGaugeType.HolyEnergy, 100,
            (20, LesserSync), (51, NormalSync), (81, HighSync));

        private void TheCharacterDies() => Session.Character.IsAlive = false;

        private async Task SecondsPassSinceTheLastCastAsync(int seconds)
        {
            Session.Character.LastSkillUse = World.Clock.GetCurrentInstant();
            for (var i = 0; i < seconds; i++)
            {
                World.Clock.Advance(Duration.FromSeconds(1));
                await Gauge.DrainAsync(Session.Character, World.Clock.GetCurrentInstant());
            }
        }

        private async Task SomeoneWith_PercentOfTheirHpIsHelpedAsync(int percent)
        {
            var other = await World.CreateSessionAsync();
            other.Character.MaxHp = 1000;
            other.Character.Hp = percent * 10;
            await Gauge.PrepareStrikeAsync(Session.Character, Strike([Card(BCardEffect.HolyEnergyFromLowHpTarget, 80, 10)]), other.Character);
        }

        private const short SynchronisedCard = 7;
        private const short Blessing = 8;
        private const short HeroBlessing = 9;

        private Task TheSynchronisationCardCarriesAHero_(bool held) => held
            ? Buffs.ApplyAsync(Session.Character, new CardDto { CardId = SynchronisedCard, Duration = 600 },
                [Card(BCardEffect.HeroSummonAndSyncHeroSummonChanceOnAttackSkill, 5, 10)], Session.Character)
            : Task.CompletedTask;

        private Task TheCharacterIsBlessedWithAsync_(BCardDto line) =>
            Buffs.ApplyAsync(Session.Character, new CardDto { CardId = Blessing, Duration = 600 }, [line], Session.Character);

        private Task TheHeroIsBlessedAsync_(bool blessed) => blessed
            ? Buffs.ApplyAsync(Session.Character, new CardDto { CardId = HeroBlessing, Duration = 600 },
                [Card(BCardEffect.HeroSummonAndSyncHeroSummonChanceIncreased, 5), Card(BCardEffect.HeroSummonAndSyncSummonedHeroAttackIncreased, 5)],
                Session.Character)
            : Task.CompletedTask;

        private async Task TheCharacterAttacks_Times(int attacks)
        {
            for (var i = 0; i < attacks; i++)
            {
                await Buffs.CountAttackMadeAsync(Session.Character);
            }
        }

        private void TheHeroShouldComeAt_WithAShareOf_(int chance, int share)
        {
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            var stats = World.Create<BattleStatsProvider>().GetStats(Session.Character);
            Assert.AreEqual(new HeroStrike(chance, share, Blessing), stats.HeroStrike);
        }

        private void TheBlessingShouldAdd_Percent(int percent)
        {
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);

            Assert.AreEqual(new AttackByKind(percent, percent, percent), World.Create<BattleStatsProvider>().GetStats(Session.Character).AttackPercent);
        }

        private Task TheCharacterHoldsHighSync_(bool held) => held
            ? Buffs.ApplyAsync(Session.Character, new CardDto { CardId = HighSync, Duration = 600 }, [], Session.Character)
            : Task.CompletedTask;

        private Task TheCharacterHoldsLinesNamingHighSyncAsync() => Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600 },
            [Card(BCardEffect.AllResistancesWhileBuffActive, 15, HighSync), Card(BCardEffect.DamageReducedWhileBuffActive, 20, HighSync)],
            Session.Character);

        private void TheResistancesShouldRiseBy_AndTheDamageFallBy_(int resistance, int damage)
        {
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            var stats = World.Create<BattleStatsProvider>().GetStats(Session.Character);
            Assert.AreEqual((resistance, -damage), (stats.FireResistance, stats.DamageDealtPercent));
        }

        private void TheSkillShouldCost_Mp(int cost)
        {
            var skill = new CharacterSkill { SkillVNum = Skill, Skill = new SkillDto { SkillVNum = Skill, MpCost = 40 } };
            Assert.AreEqual(SkillCastRefusal.None, World.Create<SkillCastService>().Check(Session.Character, skill, out var mpCost));
            Assert.AreEqual(cost, mpCost);
        }

        private void TheSpecialistFillsAFuelBar() => UseBar(SpecialistGaugeType.Fuel, 100, Array.Empty<SpecialistGaugeTierDto>());

        private void TheSpecialistFillsAGravityBar() => UseBar(SpecialistGaugeType.Gravity, 100,
            new SpecialistGaugeTierDto { Points = 30, CardId = LesserSync }, new() { Points = 90, CardId = GravityOverload },
            new() { Points = 30, CardId = NormalSync, Side = SpecialistGaugeSide.Second },
            new() { Points = 30, CardId = HighSync, Side = SpecialistGaugeSide.Balanced });

        private Task TheBarGains_And_(int points, int secondPoints) => Gauge.FillAsync(Session.Character, points, secondPoints);

        private Task ABasicAttackIsMadeAsync() => Gauge.FillByCastAsync(Session.Character, new SkillDto { SkillVNum = Skill, CastId = 0 });

        private void TheSkillShouldCause_(short card) => CollectionAssert.AreEqual(new[] { (int)card },
            Spent.BCards.Where(b => b.Effect() == BCardEffect.BuffChanceCausing).Select(b => b.SecondData).ToArray());

        private void TheSkillShouldGiveBack_PercentOfTheHp(int percent) =>
            Assert.AreEqual(percent, Spent.BCards.Single(b => b.Effect() == BCardEffect.RecoveryAndDamagePercentHpRecovered).FirstData);

        private async Task TheCooldownShouldBeReset_Async(bool reset) =>
            Assert.AreEqual(reset, await Gauge.BuysCooldownResetAsync(Session.Character, new SkillDto { SkillVNum = Skill }));

        private void TheCharacterHasAThousandMp()
        {
            Session.Character.MaxMp = 1000;
            Session.Character.Mp = 1000;
        }

        private void TheCharacterShouldHave_Mp(int mp) => Assert.AreEqual(mp, Session.Character.Mp);

        private Task TheCharacterIsFuelledAsync() => Buffs.ApplyAsync(Session.Character,
            new CardDto { CardId = BetterDefence, GroupId = BaseDefence, Level = 2, Duration = 600 },
            [Card(BCardEffect.FuelPointsSpentForDamageNegated, 4, 10, 2)], Session.Character);

        private void TheCharacterShouldOnlyHold_(short card) =>
            CollectionAssert.AreEqual(new[] { card }, Buffs.GetActiveBuffs(Session.Character).Select(b => b.CardId).ToArray());

        private void TheSpecialistFillsASharpnessBar() => UseBar(SpecialistGaugeType.Sharpness, 300,
            (61, LesserSync), (180, NormalSync), (300, HighSync));

        private void TheSpecialistFillsAHeatBar() => UseBar(SpecialistGaugeType.Heat, 100,
            (20, LesserSync), (70, NormalSync), (100, HighSync));

        private void UseBar(SpecialistGaugeType type, short maximum, params (short Points, short Card)[] tiers) =>
            UseBar(type, maximum, tiers.Select(t => new SpecialistGaugeTierDto { Points = t.Points, CardId = t.Card }).ToArray());

        private void UseBar(SpecialistGaugeType type, short maximum, params SpecialistGaugeTierDto[] tiers)
        {
            foreach (var tier in tiers)
            {
                tier.ItemVNum = SpecialistCard;
            }

            World.Inject(new List<SpecialistGaugeDto> { new() { ItemVNum = SpecialistCard, Type = type, Maximum = maximum } });
            World.Inject(tiers.ToList());
            Gauge = World.Create<ISpecialistGaugeService>();
        }

        private async Task TheCharacterHoldsACardWithAsync_(BCardEffect effect)
        {
            await Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600 }, [Card(effect, 1, 4)], Session.Character);
            Events.Invocations.Clear();
        }

        private void TheRangeShouldBeTold_Times(int times) =>
            Events.Verify(e => e.RaiseAsync(It.IsAny<AttackRangeChangedEvent>()), Times.Exactly(times));

        private async Task ASkillStrikesWith_(BCardDto[] cards) =>
            Spent = await Gauge.PrepareStrikeAsync(Session.Character, Strike(cards));

        private static SkillInfo Strike(BCardDto[] cards) =>
            new(Skill, 1, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 0, 0, 0, 0, 0, cards);

        private Task ACardLosing_HeatAfter_OfItsSixSecondsAsync(int points, int delay)
        {
            var loss = Card(BCardEffect.FuelPointsLoseHeat, points);
            loss.IsSideEffect = true;
            return Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 60, Delay = delay }, [loss], Session.Character);
        }

        private async Task TenSecondsPassAsync()
        {
            World.Clock.Advance(Duration.FromSeconds(10));
            await Buffs.TickAsync(Session.Character);
        }

        private void TheStrikeShouldAdd_AttackAndDeal_Percent(int attack, int damage) =>
            Assert.AreEqual((attack, damage), (Spent.AttackPercent, Spent.DamagePercent));

        private void TheStrikeShouldKeep_Lines(int lines) => Assert.AreEqual(lines, Spent.BCards.Count);

        private void TheBarShouldShow_OutOf_(int points, int maximum)
        {
            var shown = Session.LastPackets.OfType<FtptPacket>().Last();
            Assert.AreEqual((points, maximum), (shown.Value, shown.Unknown));
        }

        private static BCardDto Card(BCardEffect effect, int first, int second = 0, short third = 0) => new()
        {
            Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second, ThirdData = third,
        };

        private void TheSpecialistFillsATokenBar() => UseBar(SpecialistGaugeType.MineralTokens, 300, Array.Empty<SpecialistGaugeTierDto>());

        private void TheSpecialistFillsASynchronisationBar() => UseBar(SpecialistGaugeType.AchillesSynchronisation, 300,
            (100, LesserSync), (200, NormalSync), (300, HighSync));

        private void TheSpecialistHasNoBar() => Gauge = World.Create<ISpecialistGaugeService>();

        private void TheSkillCarries_(BCardDto[] cards) => SkillCards.Setup(c => c.GetSkillBCards(Skill)).Returns(cards);

        private void TheRollIs_(int roll) => World.Random.Setup(r => r.Next(0, 100)).Returns(roll);

        private Task TheSkillIsCastAsync() => Gauge.FillByCastAsync(Session.Character, new SkillDto { SkillVNum = Skill });

        private Task TheBarGains_(int points) => Gauge.FillAsync(Session.Character, points);

        private Task TheBarIsResetAsync() => Gauge.ResetAsync(Session.Character);

        private Task ReturningToNormalAsync()
        {
            Session.Character.TransformBack();
            return Gauge.ResetAsync(Session.Character);
        }

        private Task TheCardRunsOutAsync_(short cardId) => Gauge.EndTierAsync(Session.Character, cardId);

        private Task TokenEnhancementIsActiveAsync() => Buffs.ApplyAsync(Session.Character, new CardDto { CardId = EnhancementCard, Duration = 100 },
            [Card(BCardEffect.TokenSystemEnhancementActive, 0)], Session.Character);

        private Task TheCharacterHolds_(BCardDto bCard) =>
            Buffs.ApplyAsync(Session.Character, new CardDto { CardId = 1, Duration = 600 }, [bCard], Session.Character);

        private async Task ADefenceSkillStrikesAsync()
        {
            Spent = await Gauge.PrepareStrikeAsync(Session.Character, Strike(
            [
                Card(BCardEffect.BuffChanceCausing, 100, BaseDefence),
                Card(BCardEffect.TokenSystemSpendForGuaranteedReward, 1, BaseDefence),
                Card(BCardEffect.TokenSystemSpendForGuaranteedReward, 2, BetterDefence),
                Card(BCardEffect.TokenSystemSpendForGuaranteedReward, 3, HighSync),
            ]));
        }

        private async Task TwoSecondsPassAsync()
        {
            World.Clock.Advance(Duration.FromSeconds(2));
            await Buffs.TickAsync(Session.Character);
        }

        private async Task ThreeHitsAreTakenAsync()
        {
            var leech = World.Create<DamageLeechService>();
            for (var hit = 0; hit < 3; hit++)
            {
                await leech.ReceiveAsync(Session.Character, 10);
            }
        }

        private void TheBarShouldShow_Points_Tokens(int points, int tokens)
        {
            var shown = Session.LastPackets.OfType<FtptPacket>().Last();
            Assert.AreEqual((points, tokens), (shown.Value, shown.Unknown));
        }

        private void TheBarShouldBeHidden() => Assert.AreEqual(-1, Session.LastPackets.OfType<FtptPacket>().Last().Type);

        private void NoBarShouldBeShown() => Assert.IsFalse(Session.LastPackets.OfType<FtptPacket>().Any());

        private void TheCharacterShouldHold_Points(int points) => Assert.AreEqual(points, Session.Character.GaugePoints);

        private void TheSkillShouldBeCastable_(bool castable) =>
            Assert.AreEqual(castable, Gauge.HoldsTokensFor(Session.Character, new SkillDto { SkillVNum = Skill }));

        private void TheSkillShouldGive_(short[] cards) =>
            CollectionAssert.AreEqual(cards, Spent.BCards.Select(b => (short)b.SecondData).ToArray());

        private void TokenEnhancementShouldBeOver() => Assert.IsFalse(Buffs.HasBuff(Session.Character, EnhancementCard));

        private void TokenEnhancementShouldStillBeActive() => Assert.IsTrue(Buffs.HasBuff(Session.Character, EnhancementCard));

        private void TheCharacterShouldOnlyHoldTheStep_(short expected)
        {
            foreach (var card in new[] { LesserSync, NormalSync, HighSync, GravityOverload })
            {
                Assert.AreEqual(card == expected, Buffs.HasBuff(Session.Character, card));
            }
        }

        private void TheBarShouldHaveBeenGiven_(int[] points) => CollectionAssert.AreEqual(points,
            Events.Invocations.SelectMany(i => i.Arguments).OfType<SpecialistGaugeFilledEvent>().Select(e => e.Points).ToArray());

        private void TheAttackShouldBeRaisedBy_Percent(int percent)
        {
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);

            Assert.AreEqual(new AttackByKind(percent, percent, percent), World.Create<BattleStatsProvider>().GetStats(Session.Character).AttackPercent);
        }
    }
}
