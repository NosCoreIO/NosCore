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
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Types 86/2x and 86/5x hand a card to allies around the bearer; 87/41 strips one of the bearer's good cards.
    [TestClass]
    public class AllySpreadCardTests
    {
        private const short BearerCardId = 756;
        private const short SpreadCardId = 757;
        private const short BlessingCardId = 4020;

        private static readonly CardDto BearerCard = new() { CardId = BearerCardId, Duration = 100, BuffType = BuffType.Bad };
        private static readonly CardDto SpreadCard = new() { CardId = SpreadCardId, Duration = 50, BuffType = BuffType.Bad };
        private static readonly CardDto BlessingCard = new() { CardId = BlessingCardId, Duration = 50, BuffType = BuffType.Good };

        private TestWorld World;
        private PlayerComponentBundle _bearer;
        private PlayerComponentBundle _ally;
        private BuffService _buffs;
        private Mock<IRandomProvider> _random;
        private List<IAliveEntity> _allies = [];
        private int _range;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _bearer = (await World.CreateSessionAsync()).Character;
            _ally = (await World.CreateSessionAsync()).Character;

            var catalog = new Mock<ICardCatalog>();
            catalog.Setup(c => c.GetCard(BearerCardId)).Returns(BearerCard);
            catalog.Setup(c => c.GetCard(SpreadCardId)).Returns(SpreadCard);
            catalog.Setup(c => c.GetCard(BlessingCardId)).Returns(BlessingCard);
            catalog.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            var resolver = new Mock<ITargetResolver>();
            resolver.Setup(r => r.ResolveAlliesAround(It.IsAny<IAliveEntity>(), It.IsAny<MapInstance>(), It.IsAny<int>()))
                .Callback<IAliveEntity, MapInstance, int>((_, _, range) => _range = range)
                .Returns(() => _allies);
            _random = new Mock<IRandomProvider>();
            _buffs = new BuffService(World.Clock, catalog.Object, _random.Object,
                new Mock<IDebuffResistanceService>().Object, new Mock<IGameEventDispatcher>().Object, resolver.Object);
        }

        [TestMethod]
        public async Task AnInfectionReachesAnAllyWhenItLands()
        {
            await new Spec("86/51 without an interval passes its card to an ally nearby as it lands")
                .Given(AnAllyStandsNearby)
                .And(TheRollIs_, 0)
                .WhenAsync(TheBearerReceivesACardWith_EveryPulse_, BCardEffect.ApplyToNearbyAllyChance, 0)
                .Then(TheAllyShouldHave_, SpreadCardId, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRollSpreadsNothing()
        {
            await new Spec("A roll above the chance leaves the ally untouched")
                .Given(AnAllyStandsNearby)
                .And(TheRollIs_, 99)
                .WhenAsync(TheBearerReceivesACardWith_EveryPulse_, BCardEffect.ApplyToNearbyAllyChance, 0)
                .Then(TheAllyShouldHave_, SpreadCardId, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATotemBlessesItsAlliesEveryInterval()
        {
            await new Spec("86/21 with an interval hands its card to every ally around at each interval")
                .Given(AnAllyStandsNearby)
                .And(TheRollIs_, 0)
                .AndAsync(TheBearerReceivesACardWith_EveryPulse_, BCardEffect.ApplyToAllianceChance, 1)
                .Then(TheAllyShouldHave_, SpreadCardId, false)
                .WhenAsync(_SecondsPass, 2)
                .Then(TheAllyShouldHave_, SpreadCardId, true)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BearerCardId, 5000, DisplayName = "handed by another card, it starts over")]
        [DataRow(SpreadCardId, 1000, DisplayName = "spreading itself, it runs on")]
        public async Task ACardHandedAgainStartsOverUnlessItSpreadsItself(short spreadBy, int leftMs)
        {
            await new Spec("An ally that still holds the card gets its full time back at each interval")
                .Given(AnAllyStandsNearby)
                .And(TheRollIs_, 0)
                .AndAsync(TheAllyHolds_, SpreadCard)
                .AndAsync(TheBearerReceivesACardOf_, spreadBy)
                .WhenAsync(_SecondsPass, 4)
                .Then(TheAllysCardShouldHave_MillisecondsLeft, leftMs)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlagueReachesEveryAllyInItsRangeAtEachInterval()
        {
            await new Spec("46/31 hands its card to every ally within its range, whatever the roll")
                .Given(AnAllyStandsNearby)
                .And(TheRollIs_, 99)
                .AndAsync(TheBearerReceivesACardWith_EveryPulse_, BCardEffect.SpecialBehaviourInflictOnTeam, 1)
                .Then(TheAllyShouldHave_, SpreadCardId, false)
                .WhenAsync(_SecondsPass, 2)
                .Then(TheAllyShouldHave_, SpreadCardId, true)
                .And(TheRangeShouldBe_, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRemovingSubtypeTakesTheCardFromAllies()
        {
            await new Spec("86/22 takes the named card off the allies around")
                .Given(AnAllyStandsNearby)
                .And(TheRollIs_, 0)
                .AndAsync(TheAllyHolds_, SpreadCard)
                .WhenAsync(TheBearerReceivesACardWith_EveryPulse_, BCardEffect.RemoveFromAllianceChance, 0)
                .Then(TheAllyShouldHave_, SpreadCardId, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ShadowfallStripsAGoodCardFromItsBearer()
        {
            await new Spec("87/41 takes one good card off the bearer as it lands")
                .Given(TheRollIs_, 0)
                .AndAsync(TheBearerHolds_, BlessingCard)
                .WhenAsync(TheBearerReceivesACardWith_EveryPulse_, BCardEffect.RemoveEnemyBuffChance, 0)
                .Then(TheBearerShouldHave_, BlessingCardId, false)
                .ExecuteAsync();
        }

        private void AnAllyStandsNearby() => _allies = [_ally];

        private void TheRollIs_(int roll) => _random.Setup(r => r.Next(0, 100)).Returns(roll);

        private Task TheAllyHolds_(CardDto card) => _buffs.ApplyAsync(_ally, card, [], null);

        private Task TheBearerHolds_(CardDto card) => _buffs.ApplyAsync(_bearer, card, [], null);

        private Task TheBearerReceivesACardWith_EveryPulse_(BCardEffect effect, int interval) =>
            _buffs.ApplyAsync(_bearer, BearerCard,
            [
                new BCardDto
                {
                    Type = effect.Type(), SubType = effect.SubType(), FirstData = 50, SecondData = SpreadCardId,
                    ThirdData = interval,
                },
            ], null);

        private Task TheBearerReceivesACardOf_(short cardId) =>
            _buffs.ApplyAsync(_bearer, BearerCard,
            [
                new BCardDto
                {
                    CardId = cardId, Type = BCardEffect.ApplyToAllianceChance.Type(), SubType = BCardEffect.ApplyToAllianceChance.SubType(),
                    FirstData = 100, SecondData = SpreadCardId, ThirdData = 1,
                },
            ], null);

        private void TheAllysCardShouldHave_MillisecondsLeft(int left) =>
            Assert.AreEqual(Duration.FromMilliseconds(left),
                _buffs.GetActiveBuffs(_ally).Single(b => b.CardId == SpreadCardId).ExpiresAt - World.Clock.GetCurrentInstant());

        private async Task _SecondsPass(int seconds)
        {
            World.Clock.Advance(Duration.FromSeconds(seconds));
            await _buffs.TickAsync(_bearer);
        }

        private void TheRangeShouldBe_(int cells) => Assert.AreEqual(cells, _range);

        private void TheAllyShouldHave_(short cardId, bool has) => Assert.AreEqual(has, _buffs.HasBuff(_ally, cardId));

        private void TheBearerShouldHave_(short cardId, bool has) => Assert.AreEqual(has, _buffs.HasBuff(_bearer, cardId));
    }
}
