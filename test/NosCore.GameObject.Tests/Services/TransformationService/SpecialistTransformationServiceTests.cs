//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Ecs.Lifecycles;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Algorithm.SpecialistPointService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.TransformationService
{
    [TestClass]
    public class SpecialistTransformationServiceTests
    {
        private TestWorld World;
        private IItemGenerationService Item;
        private ClientSession Session;
        private SpecialistTransformationService Service;
        private SpecialistTransformationResult Toggle;
        private SpecialistPointsResult Points;
        private Mock<IScriptedInstanceService> TimeSpaces;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Item = World.GenerateItemProvider();
            Session = await World.CreateSessionAsync();
            TimeSpaces = new Mock<IScriptedInstanceService>();
            Service = new SpecialistTransformationService(World.Clock,
                new GameObject.Services.TransformationService.TransformationService(World.Clock,
                    World.Create<NosCore.GameObject.Services.ExperienceService.LevelService>(),
                    new Mock<ILogger<GameObject.Services.TransformationService.TransformationService>>().Object, World.LogLanguageLocalizer, World.WorldConfiguration,
                    World.Create<NosCore.GameObject.Services.SpeedCalculationService.SpeedCalculationService>(),
                    new Mock<NosCore.GameObject.Services.SkillService.ISkillService>().Object,
                    new Mock<NosCore.GameObject.Services.BattleService.IBattleStatsProvider>().Object,
                    World.Create<NosCore.GameObject.Services.BattleService.BuffService>(),
                    new Mock<NosCore.GameObject.Services.BattleService.ICardCatalog>().Object,
                    World.Create<NosCore.GameObject.Services.BattleService.SkillCastService>(),
                    new Mock<NosCore.GameObject.Services.BattleService.IVitalityService>().Object,
                    World.UseReal<NosCore.GameObject.Services.MateService.IPetSkillBarService, NosCore.GameObject.Services.MateService.PetSkillBarService>()
                    .Create<NosCore.GameObject.Services.MateService.TeamPresenceService>(),
                    World.Create<NosCore.GameObject.Services.SpecialistGaugeService.ISpecialistGaugeService>(),
                    World.Create<NosCore.GameObject.Services.BattleService.SunWolfService>(), World.Clock),
                new SpecialistCardService(new SpecialistPointService()),
                World.Create<NosCore.GameObject.Services.BattleService.SkillCastService>(),
                World.Create<NosCore.GameObject.Services.BattleService.BuffService>(),
                TimeSpaces.Object,
                World.WorldConfiguration);
        }

        [TestMethod]
        public async Task SpendingSkillPointsOnTheWornCardShouldKeepThem()
        {
            await new Spec("Spending skill points on the worn card should keep them")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(TheCardIsLevelForty)
                .WhenAsync(SpendingTenAttackAndFiveHpMp)
                .Then(TheCardShouldHaveTenAttackAndFiveHpMp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SpendingMorePointsThanTheCardHasShouldChangeNothing()
        {
            await new Spec("Spending more points than the card has should change nothing")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(TheCardIsLevelForty)
                .WhenAsync(SpendingSixtyOneAttack)
                .Then(TheCardShouldHaveNoPointsSpent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SpendingPointsWithoutBeingTransformedShouldBeRefused()
        {
            await new Spec("Spending points without being transformed should be refused")
                .Given(CharacterHasSpEquipped)
                .And(TheCardIsLevelForty)
                .WhenAsync(SpendingTenAttackAndFiveHpMp)
                .Then(TheCardShouldHaveNoPointsSpent)
                .And(TheCardShouldNotBeWorn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SpendingPointsOnAnotherCardShouldBeRefused()
        {
            await new Spec("Spending points for a card other than the worn one should be refused")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(TheCardIsLevelForty)
                .WhenAsync(SpendingPointsWithAnotherTransportId)
                .Then(TheCardShouldHaveNoPointsSpent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FightingWhileTransformedSpendsTheCardsCostEachSecond()
        {
            await new Spec("Fighting while transformed spends the card's cost each second")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(TheCardCostsThreePointsASecond)
                .And(CharacterHas_SpPointsAnd_AdditionalPoints, 10, 0)
                .And(CharacterAttackedJustNow)
                .WhenAsync(ASecondPasses)
                .Then(CharacterShouldHave_SpPointsAnd_AdditionalPoints, 7, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AdditionalPointsAreSpentOnceTheBasicOnesRunOut()
        {
            await new Spec("Additional points are spent once the basic ones run out")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(TheCardCostsThreePointsASecond)
                .And(CharacterHas_SpPointsAnd_AdditionalPoints, 1, 10)
                .And(CharacterAttackedJustNow)
                .WhenAsync(ASecondPasses)
                .Then(CharacterShouldHave_SpPointsAnd_AdditionalPoints, 0, 8)
                .And(CharacterShouldBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PointsAreKeptOnceTheFightIsOver()
        {
            await new Spec("Points are kept fifteen seconds after the last attack")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(TheCardCostsThreePointsASecond)
                .And(CharacterHas_SpPointsAnd_AdditionalPoints, 10, 0)
                .And(CharacterAttackedSixteenSecondsAgo)
                .WhenAsync(ASecondPasses)
                .Then(CharacterShouldHave_SpPointsAnd_AdditionalPoints, 10, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RunningOutOfPointsEndsTheTransformation()
        {
            await new Spec("Running out of points ends the transformation")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(TheCardCostsThreePointsASecond)
                .And(CharacterHas_SpPointsAnd_AdditionalPoints, 0, 2)
                .And(CharacterAttackedJustNow)
                .WhenAsync(ASecondPasses)
                .Then(CharacterShouldHave_SpPointsAnd_AdditionalPoints, 0, 0)
                .And(CharacterShouldNotBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PointsAreKeptWhileRiding()
        {
            await new Spec("Points are kept while riding a mount")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(TheCardCostsThreePointsASecond)
                .And(CharacterHas_SpPointsAnd_AdditionalPoints, 10, 0)
                .And(CharacterAttackedJustNow)
                .And(CharacterIsInVehicle)
                .WhenAsync(ASecondPasses)
                .Then(CharacterShouldHave_SpPointsAnd_AdditionalPoints, 10, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PointsAreKeptOnceTheCharacterHasFallen()
        {
            await new Spec("Points are kept once the character has fallen")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(TheCardCostsThreePointsASecond)
                .And(CharacterHas_SpPointsAnd_AdditionalPoints, 10, 0)
                .And(CharacterAttackedJustNow)
                .And(CharacterHasFallen)
                .WhenAsync(ASecondPasses)
                .Then(CharacterShouldHave_SpPointsAnd_AdditionalPoints, 10, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheGaugesPulseFromTheFirstDrainUntilTheFightEnds()
        {
            CharacterHasSpEquipped();
            CharacterIsTransformed();
            TheCardCostsThreePointsASecond();
            CharacterHas_SpPointsAnd_AdditionalPoints(100, 0);
            CharacterAttackedJustNow();

            await ASecondPasses();
            await ASecondPasses();
            World.Clock.AdvanceSeconds(16);
            await ASecondPasses();

            CollectionAssert.AreEqual(new[] { true, false },
                Session.LastPackets.OfType<ScpIndicatorPacket>().Select(p => p.IsDraining).ToArray());
        }

        [TestMethod]
        public async Task TheGaugesStopPulsingWhenTheCharacterFalls()
        {
            CharacterHasSpEquipped();
            CharacterIsTransformed();
            TheCardCostsThreePointsASecond();
            CharacterHas_SpPointsAnd_AdditionalPoints(100, 0);
            CharacterAttackedJustNow();
            await ASecondPasses();

            CharacterHasFallen();
            await ASecondPasses();

            Assert.IsFalse(Session.LastPackets.OfType<ScpIndicatorPacket>().Last().IsDraining);
        }

        [TestMethod]
        public async Task ThePointsAreSentEveryFiveSecondsWhileDraining()
        {
            CharacterHasSpEquipped();
            CharacterIsTransformed();
            TheCardCostsThreePointsASecond();
            CharacterHas_SpPointsAnd_AdditionalPoints(100, 0);
            CharacterAttackedJustNow();

            for (var second = 0; second < 10; second++)
            {
                await ASecondPasses();
            }

            CollectionAssert.AreEqual(new[] { 85, 70 },
                Session.LastPackets.OfType<SpPacket>().Select(p => p.SpPoint).ToArray());
        }

        [TestMethod]
        public async Task TheLastDrainedPointsAreSentWhenTheFightEnds()
        {
            CharacterHasSpEquipped();
            CharacterIsTransformed();
            TheCardCostsThreePointsASecond();
            CharacterHas_SpPointsAnd_AdditionalPoints(100, 0);
            CharacterAttackedJustNow();

            await ASecondPasses();
            await ASecondPasses();
            World.Clock.AdvanceSeconds(16);
            await ASecondPasses();

            CollectionAssert.AreEqual(new[] { 94 },
                Session.LastPackets.OfType<SpPacket>().Select(p => p.SpPoint).ToArray());
        }

        private void CharacterHasFallen()
        {
            Session.Character.IsAlive = false;
        }

        private void TheCardCostsThreePointsASecond()
        {
            WornCard().Item.SpType = 3;
        }

        private void CharacterHas_SpPointsAnd_AdditionalPoints(int basic, int additional)
        {
            Session.Character.SpPoint = basic;
            Session.Character.SpAdditionPoint = additional;
        }

        private void CharacterAttackedJustNow()
        {
            Session.Character.LastAttack = World.Clock.GetCurrentInstant();
        }

        private void CharacterAttackedSixteenSecondsAgo()
        {
            Session.Character.LastAttack = World.Clock.GetCurrentInstant();
            World.Clock.AdvanceSeconds(16);
        }

        private Task ASecondPasses() => Service.DrainPointsAsync(Session);

        private void CharacterShouldHave_SpPointsAnd_AdditionalPoints(int basic, int additional)
        {
            Assert.AreEqual(basic, Session.Character.SpPoint);
            Assert.AreEqual(additional, Session.Character.SpAdditionPoint);
        }

        private SpecialistInstance WornCard() =>
            (SpecialistInstance)Session.Character.Inventory
                .LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear).NotNull().ItemInstance;

        private void TheCardIsLevelForty()
        {
            WornCard().SpLevel = 40;
        }

        private async Task SpendAsync(long transportId, short damage, short defence, short element, short hp) =>
            Points = await Service.SpendPointsAsync(Session, transportId, damage, defence, element, hp);

        private Task SpendingTenAttackAndFiveHpMp() =>
            SpendAsync(WornCard().TransportId, 10, 0, 0, 5);

        private Task SpendingSixtyOneAttack() =>
            SpendAsync(WornCard().TransportId, 61, 0, 0, 0);

        private Task SpendingPointsWithAnotherTransportId() =>
            SpendAsync(WornCard().TransportId + 1, 10, 0, 0, 0);

        private void TheCardShouldHaveTenAttackAndFiveHpMp()
        {
            Assert.AreEqual(10, WornCard().SlDamage);
            Assert.AreEqual(5, WornCard().SlHp);
            Assert.AreSame(WornCard(), (Points.Value as SpecialistPointsSpent)?.Card);
        }

        private void TheCardShouldHaveNoPointsSpent()
        {
            Assert.AreEqual(0, WornCard().SlDamage + WornCard().SlDefence + WornCard().SlElement + WornCard().SlHp);
        }

        private void TheCardShouldNotBeWorn()
        {
            Assert.AreEqual(SpecialistPointsOutcome.CardNotWorn, Points.Value);
        }

        [TestMethod]
        public async Task TransformingWithoutSpIsRefused()
        {
            await new Spec("Transforming without a specialist card equipped is refused")
                .WhenAsync(AttemptingToTransform)
                .Then(NoCardShouldBeEquipped)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARiderCanTransform()
        {
            await new Spec("A rider gets the transformation bar")
                .Given(CharacterIsInVehicle)
                .And(CharacterHasSpPoints)
                .And(CharacterHasSpEquipped)
                .And(CharacterHasLastSpSet)
                .WhenAsync(AttemptingToTransform)
                .Then(ShouldReceiveDelayPacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATransformedRiderCannotTransformBack()
        {
            await new Spec("A transformed rider gets off before transforming back")
                .Given(CharacterIsTransformed)
                .And(CharacterIsInVehicle)
                .And(CharacterHasSpEquipped)
                .WhenAsync(AttemptingToTransform)
                .Then(ShouldBeRefusedInVehicle)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingWhileSittingShouldBeIgnored()
        {
            await new Spec("Transforming while sitting should be ignored")
                .Given(CharacterIsSitting)
                .WhenAsync(AttemptingToTransform)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RemovingSpWhileTransformedShouldUntransform()
        {
            await new Spec("Removing sp while transformed should untransform")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .WhenAsync(AttemptingToTransformWithWearAndTransform)
                .Then(CharacterShouldNotBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingWithSpPointsAndReputationShouldSucceed()
        {
            await new Spec("Transforming with sp points and reputation should succeed")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasHighReputation)
                .And(CharacterHasSpEquipped)
                .AndAsync(TheTransformationBarHasRun)
                .WhenAsync(AttemptingToTransformWithWearAndTransform)
                .Then(CharacterShouldBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingWhileASkillCoolsIsRefused()
        {
            await new Spec("Transforming while one of the character's skills still cools is refused")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasSpEquipped)
                .And(ASkillWithATenSecondCooldownWasCastJustNow)
                .WhenAsync(AttemptingToTransform)
                .Then(ShouldBeRefusedUntilTheSkillsAreReady)
                .And(TheTransformationBarDoesNotStart)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingOnceTheSkillsAreReadyStartsTheBar()
        {
            await new Spec("Transforming once every skill is ready again starts the bar")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasSpEquipped)
                .And(ASkillWithATenSecondCooldownWasCastJustNow)
                .And(ElevenSecondsPass)
                .WhenAsync(AttemptingToTransform)
                .Then(TheTransformationBarStarts)
                .ExecuteAsync();
        }

        private void ASkillWithATenSecondCooldownWasCastJustNow() =>
            Session.Character.Skills[200] = new NosCore.GameObject.Services.BattleService.CharacterSkill
            {
                SkillVNum = 200,
                Skill = new NosCore.Data.StaticEntities.SkillDto { SkillVNum = 200, Cooldown = 100 },
                LastUse = World.Clock.GetCurrentInstant(),
            };

        private void ElevenSecondsPass() => World.Clock.AdvanceSeconds(11);

        private void ShouldBeRefusedUntilTheSkillsAreReady() =>
            Assert.AreEqual(SpecialistTransformationOutcome.SkillsCoolingDown, Toggle.Value);

        private void TheTransformationBarDoesNotStart() =>
            Assert.IsFalse(Session.LastPackets.OfType<DelayPacket>().Any());

        private void TheTransformationBarStarts() =>
            Assert.AreEqual(DelayPacketType.Locomotion, Session.LastPackets.OfType<DelayPacket>().Single().Type);

        [TestMethod]
        public async Task TransformingWithoutTheBarShouldBeIgnored()
        {
            await new Spec("The bar's follow-up sent without the bar having run should not transform")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasHighReputation)
                .And(CharacterHasSpEquipped)
                .WhenAsync(AttemptingToTransformWithWearAndTransform)
                .Then(CharacterShouldNotBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingBeforeTheBarEndsShouldBeIgnored()
        {
            await new Spec("The bar's follow-up sent before its five seconds have run should not transform")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasHighReputation)
                .And(CharacterHasSpEquipped)
                .AndAsync(AttemptingToTransform)
                .WhenAsync(AttemptingToTransformWithWearAndTransform)
                .Then(CharacterShouldNotBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingWithBadFairyElementShouldFail()
        {
            await new Spec("Transforming with bad fairy element should fail")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasHighReputation)
                .And(CharacterHasSpAndMismatchedFairyEquipped)
                .AndAsync(TheTransformationBarHasRun)
                .WhenAsync(AttemptingToTransformWithWearAndTransform)
                .Then(ShouldReceiveDifferentElementMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingWithLowReputationShouldFail()
        {
            await new Spec("Transforming with low reputation should fail")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasSpEquipped)
                .AndAsync(TheTransformationBarHasRun)
                .WhenAsync(AttemptingToTransformWithWearAndTransform)
                .Then(ShouldReceiveLowReputationMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingDuringCooldownReportsTheSecondsLeft()
        {
            await new Spec("Transforming during cooldown reports the seconds left")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasSpEquipped)
                .And(CharacterHasSpCooldown)
                .WhenAsync(AttemptingToTransformWithWearAndTransform)
                .Then(ShouldBeOnCooldown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingWhileACastWindsUpIsRefused()
        {
            await new Spec("Transforming while a cast winds up is refused")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasSpEquipped)
                .And(ACastWindsUp)
                .WhenAsync(AttemptingToTransform)
                .Then(ShouldEndWith_, SpecialistTransformationOutcome.TransformWhileCasting)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BuffType.Bad, SpecialistTransformationOutcome.UnderBadEffect)]
        [DataRow(BuffType.Good, SpecialistTransformationOutcome.Handled)]
        public async Task UntransformingUnderABadEffectIsRefused(BuffType effect, SpecialistTransformationOutcome outcome)
        {
            await new Spec("Only a bad effect keeps the player transformed")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(CharacterIsUnderA_Effect, effect)
                .WhenAsync(AttemptingToTransform)
                .Then(ShouldEndWith_, outcome)
                .ExecuteAsync();
        }

        private void CharacterIsUnderA_Effect(BuffType effect) =>
            Session.Character.BuffState()?.TryAdd(1, new BuffInstance(1, effect, null, World.Clock.GetCurrentInstant(), NodaTime.Instant.MaxValue, []));

        [TestMethod]
        public async Task UntransformingWhileACastWindsUpIsRefused()
        {
            await new Spec("Untransforming while a cast winds up is refused")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .And(ACastWindsUp)
                .WhenAsync(AttemptingToTransform)
                .Then(ShouldEndWith_, SpecialistTransformationOutcome.CancelWhileCasting)
                .And(CharacterShouldBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCardStaysOnDuringTheSideEffect()
        {
            await new Spec("The card stays on during the side effect")
                .Given(CharacterHasSpEquipped)
                .And(CharacterHasSpCooldown)
                .WhenAsync(TakingTheCardOff)
                .Then(TheCardShouldBeLockedFor_Seconds, 30)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCardComesOffOnceTheSideEffectIsGone()
        {
            await new Spec("The card comes off once the side effect is gone")
                .Given(CharacterHasSpEquipped)
                .And(CharacterHasSpCooldown)
                .And(ThirtySecondsPass)
                .WhenAsync(TakingTheCardOff)
                .Then(ShouldEndWith_, SpecialistTransformationOutcome.Handled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingATransformedCardOffEndsTheTransformation()
        {
            await new Spec("Taking a transformed card off ends the transformation")
                .Given(CharacterHasSpEquipped)
                .And(CharacterIsTransformed)
                .WhenAsync(TakingTheCardOff)
                .Then(CharacterShouldNotBeTransformed)
                .ExecuteAsync();
        }

        private void ACastWindsUp() =>
            Session.Character.CastEndsAt = World.Clock.GetCurrentInstant().Plus(NodaTime.Duration.FromSeconds(2));

        private void ThirtySecondsPass() => World.Clock.AdvanceSeconds(30);

        private async Task TakingTheCardOff() => Toggle = await Service.TakeOffCardAsync(Session);

        private void ShouldEndWith_(SpecialistTransformationOutcome outcome) => Assert.AreEqual(outcome, Toggle.Value);

        private void TheCardShouldBeLockedFor_Seconds(int seconds) =>
            Assert.AreEqual((short)seconds, (Toggle.Value as SpecialistCardLocked)?.SecondsLeft);

        [TestMethod]
        public async Task TransformingWithoutSpPointsIsRefused()
        {
            await new Spec("Transforming without sp points is refused")
                .Given(CharacterHasSpEquipped)
                .And(CharacterHasLastSpSet)
                .WhenAsync(AttemptingToTransformWithWearAndTransform)
                .Then(ShouldBeRefusedForNoPoints)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingShouldShowDelayPacket()
        {
            await new Spec("Transforming should show delay packet")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasSpEquipped)
                .And(CharacterHasLastSpSet)
                .WhenAsync(AttemptingToTransform)
                .Then(ShouldReceiveDelayPacket)
                .ExecuteAsync();
        }

        private void CharacterIsInVehicle()
        {
            Session.Character.Mount();
        }

        private void CharacterHasSpEquipped()
        {
            World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(Item.Create(912, 1), Session.Character.CharacterId));
            var item = Session.Character.Inventory.First();
            item.Value.Type = NoscorePocketType.Wear;
            item.Value.Slot = (byte)EquipmentType.Sp;
        }

        private void CharacterIsSitting()
        {
            Session.Character.IsSitting = true;
        }

        private void CharacterIsTransformed()
        {
            Session.Character.Transform();
        }

        private void CharacterHasSpPoints()
        {
            Session.Character.SpPoint = 1;
        }

        private void CharacterHasHighReputation()
        {
            Session.Character.Reputation = 5000000;
        }

        private void CharacterHasSpAndMismatchedFairyEquipped()
        {
            var spItem = World.InventoryService
                .AddItemToPocket(Session.Character, InventoryItemInstance.Create(Item.Create(912, 1), Session.Character.CharacterId)).NotNull()
                .First();
            var fairy = World.InventoryService
                .AddItemToPocket(Session.Character, InventoryItemInstance.Create(Item.Create(2, 1), Session.Character.CharacterId)).NotNull()
                .First();

            spItem.Type = NoscorePocketType.Wear;
            spItem.Slot = (byte)EquipmentType.Sp;
            fairy.Type = NoscorePocketType.Wear;
            fairy.Slot = (byte)EquipmentType.Fairy;
        }

        private void CharacterHasSpCooldown()
        {
            Session.Character.LastSp = World.Clock.GetCurrentInstant();
            Session.Character.SpCooldown = 30;
        }

        private void CharacterHasLastSpSet()
        {
            Session.Character.LastSp = World.Clock.GetCurrentInstant();
        }

        private async Task AttemptingToTransform()
        {
            Toggle = await Service.ToggleAsync(Session, false);
        }

        private async Task TheTransformationBarHasRun()
        {
            await AttemptingToTransform();
            World.Clock.AdvanceSeconds(5);
            Session.LastPackets.Clear();
        }

        private async Task AttemptingToTransformWithWearAndTransform()
        {
            Toggle = await Service.ToggleAsync(Session, true);
        }

        private void NoCardShouldBeEquipped()
        {
            Assert.AreEqual(SpecialistTransformationOutcome.NoSpecialistCardEquipped, Toggle.Value);
        }

        private void ShouldBeRefusedInVehicle()
        {
            Assert.AreEqual(SpecialistTransformationOutcome.InVehicle, Toggle.Value);
        }

        private void NoPacketShouldBeSent()
        {
            Assert.AreEqual(SpecialistTransformationOutcome.Ignored, Toggle.Value);
            Assert.IsNull(Session.LastPackets.FirstOrDefault());
        }

        private void CharacterShouldNotBeTransformed()
        {
            Assert.IsFalse(Session.Character.UseSp);
        }

        private void CharacterShouldBeTransformed()
        {
            Assert.IsTrue(Session.Character.UseSp);
        }

        private void ShouldReceiveDifferentElementMessage()
        {
            var packet = (MsgiPacket?)Session.LastPackets.FirstOrDefault(s => s is MsgiPacket);
            Assert.IsTrue(packet?.Message == Game18NConstString.SpecialistAndFairyDifferentElement);
        }

        private void ShouldReceiveLowReputationMessage()
        {
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotTransformReputation),
                Session.LastPackets.OfType<MsgiPacket>().Single());
        }

        private void ShouldBeOnCooldown()
        {
            Assert.AreEqual((short)30, (Toggle.Value as SpecialistOnCooldown)?.SecondsLeft);
        }

        private void ShouldBeRefusedForNoPoints()
        {
            Assert.AreEqual(SpecialistTransformationOutcome.NoPoints, Toggle.Value);
        }

        private void ShouldReceiveDelayPacket()
        {
            var packet = (DelayPacket?)Session.LastPackets.FirstOrDefault(s => s is DelayPacket);
            Assert.IsTrue(packet?.Delay == 5000);
        }

        [TestMethod]
        [DataRow(MapInstanceType.SheepFarmInstance)]
        [DataRow(MapInstanceType.DodgeMeteorInstance)]
        [DataRow(MapInstanceType.BushiKingDefenceInstance)]
        public async Task TransformingInAMiniRaidIsIgnored(MapInstanceType map)
        {
            await new Spec("A specialist card does nothing in a mini-raid")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasSpEquipped)
                .And(TheMapIsA_, map)
                .WhenAsync(AttemptingToTransform)
                .Then(ShouldEndWith_, SpecialistTransformationOutcome.Ignored)
                .And(TheTransformationBarDoesNotStart)
                .ExecuteAsync();
        }

        private void TheMapIsA_(MapInstanceType map) => Session.Character.MapInstance.MapInstanceType = map;

        [TestMethod]
        public async Task TransformingWithALentCardOutsideItsTimeSpaceIsRefused()
        {
            await new Spec("Transforming with a card lent for a time-space is refused outside that time-space")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasSpEquipped)
                .And(TheCardIsLentForTimeSpace_, 670)
                .WhenAsync(AttemptingToTransform)
                .Then(ShouldEndWith_, SpecialistTransformationOutcome.OutsideItsTimeSpace)
                .And(TheTransformationBarDoesNotStart)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TransformingWithALentCardInItsTimeSpaceStartsTheBar()
        {
            await new Spec("Transforming with a card lent for a time-space starts the bar inside that time-space")
                .Given(CharacterHasSpPoints)
                .And(CharacterHasSpEquipped)
                .And(TheCardIsLentForTimeSpace_, 670)
                .And(CharacterIsInTimeSpace_, 670)
                .WhenAsync(AttemptingToTransform)
                .Then(TheTransformationBarStarts)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingItsTimeSpaceEndsTheLentCardsTransformation()
        {
            await new Spec("Leaving the time-space a card was lent for ends its transformation")
                .Given(CharacterHasSpEquipped)
                .And(TheCardIsLentForTimeSpace_, 670)
                .And(CharacterIsTransformed)
                .WhenAsync(EndingTransformationsOutsideTheirTimeSpace)
                .Then(CharacterShouldNotBeTransformed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MovingWithinItsTimeSpaceKeepsTheLentCardsTransformation()
        {
            await new Spec("Moving between rooms of the time-space a card was lent for keeps its transformation")
                .Given(CharacterHasSpEquipped)
                .And(TheCardIsLentForTimeSpace_, 670)
                .And(CharacterIsTransformed)
                .And(CharacterIsInTimeSpace_, 670)
                .WhenAsync(EndingTransformationsOutsideTheirTimeSpace)
                .Then(CharacterShouldStayTransformed)
                .ExecuteAsync();
        }

        private void TheCardIsLentForTimeSpace_(int timeSpace) => WornCard().Item.TransformsOnlyInTimeSpace = (short)timeSpace;

        private void CharacterIsInTimeSpace_(int timeSpace)
        {
            var room = Session.Character.MapInstance.MapInstanceId;
            TimeSpaces.Setup(s => s.TimeSpaceOf(room)).Returns((short)timeSpace);
        }

        private Task EndingTransformationsOutsideTheirTimeSpace() => Service.EndOutsideItsTimeSpaceAsync(Session);

        private void CharacterShouldStayTransformed() => Assert.IsTrue(Session.Character.UseSp);
    }
}
