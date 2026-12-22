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
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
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
using NosCore.Packets.ServerPackets.Groups;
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
            })
            {
                cards.Setup(c => c.GetCard(cardId)).Returns(new CardDto
                {
                    CardId = cardId, GroupId = group, Level = (byte)(cardId - group + 1), Duration = 600,
                });
            }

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
                .Then(TheCharacterShouldOnlyHoldSynchronisation_, card)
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

        private static BCardDto Card(BCardEffect effect, int first, int second = 0, short third = 0) => new()
        {
            Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second, ThirdData = third,
        };

        private void TheSpecialistFillsATokenBar() => UseBar(SpecialistGaugeType.MineralTokens, []);

        private void TheSpecialistFillsASynchronisationBar() => UseBar(SpecialistGaugeType.AchillesSynchronisation,
        [
            new() { ItemVNum = SpecialistCard, Points = 100, CardId = LesserSync },
            new() { ItemVNum = SpecialistCard, Points = 200, CardId = NormalSync },
            new() { ItemVNum = SpecialistCard, Points = 300, CardId = HighSync },
        ]);

        private void UseBar(SpecialistGaugeType type, List<SpecialistGaugeTierDto> tiers)
        {
            World.Inject(new List<SpecialistGaugeDto> { new() { ItemVNum = SpecialistCard, Type = type, Maximum = 300 } });
            World.Inject(tiers);
            Gauge = World.Create<ISpecialistGaugeService>();
        }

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
            Spent = await Gauge.SpendTokensAsync(Session.Character, new SkillInfo(Skill, 1, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 0, 0, 0, 0, 0,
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

        private void TheCharacterShouldOnlyHoldSynchronisation_(short expected)
        {
            foreach (var card in new[] { LesserSync, NormalSync, HighSync })
            {
                Assert.AreEqual(card == expected, Buffs.HasBuff(Session.Character, card));
            }
        }

        private void TheBarShouldHaveBeenGiven_(int[] points) => CollectionAssert.AreEqual(points,
            Events.Invocations.SelectMany(i => i.Arguments).OfType<SpecialistGaugeFilledEvent>().Select(e => e.Points).ToArray());

        private void TheAttackShouldBeRaisedBy_Percent(int percent)
        {
            Session.Character.Level = 99;
            World.Freeze<Mock<IEquipmentStatsService>>().Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            var stats = World.Create<BattleStatsProvider>();
            var raised = stats.GetStats(Session.Character).MaxHit;
            Session.Character.GaugePoints = 0;
            var normal = stats.GetStats(Session.Character).MaxHit;

            Assert.IsTrue(normal > 0);
            Assert.AreEqual(normal * (100 + percent) / 100, raised);
        }
    }
}
