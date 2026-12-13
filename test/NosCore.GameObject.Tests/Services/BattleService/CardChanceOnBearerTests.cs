//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Lines without an interval act once on the card's bearer as it lands; 25/1 and 25/3 also at each interval.
    [TestClass]
    public class CardChanceOnBearerTests
    {
        private const short BearerCardId = 3202;
        private const short NamedCardId = 4419;

        private static readonly CardDto NamedCard = new() { CardId = NamedCardId, Duration = 100, BuffType = BuffType.Good };

        private TestWorld World;
        private PlayerComponentBundle _bearer;
        private BuffService _buffs;
        private Mock<IRandomProvider> _random;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _bearer = (await World.CreateSessionAsync()).Character;
            var catalog = World.Freeze<Mock<ICardCatalog>>();
            catalog.Setup(c => c.GetCard(NamedCardId)).Returns(NamedCard);
            catalog.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            _random = World.Freeze<Mock<IRandomProvider>>();
            _buffs = World.Create<BuffService>();
        }

        [TestMethod]
        public async Task ACardWithoutIntervalCausesItsCardAsItLands()
        {
            await new Spec("25/1 without an interval gives the bearer the named card as the card lands")
                .Given(TheRollIs_, 0)
                .WhenAsync(TheBearerReceivesACardWith_Every_Delayed_, BCardEffect.BuffChanceCausing, 0, false)
                .Then(TheBearerShouldHave_, NamedCardId, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRollCausesNothing()
        {
            await new Spec("A roll at or above the chance leaves the bearer without the named card")
                .Given(TheRollIs_, 50)
                .WhenAsync(TheBearerReceivesACardWith_Every_Delayed_, BCardEffect.BuffChanceCausing, 0, false)
                .Then(TheBearerShouldHave_, NamedCardId, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAuraCausesItsCardAtEachInterval()
        {
            await new Spec("25/1 with an interval of 15 gives the named card every 30 seconds, not before")
                .Given(TheRollIs_, 0)
                .AndAsync(TheBearerReceivesACardWith_Every_Delayed_, BCardEffect.BuffChanceCausing, 15, false)
                .Then(TheBearerShouldHave_, NamedCardId, false)
                .WhenAsync(_SecondsPass, 29)
                .Then(TheBearerShouldHave_, NamedCardId, false)
                .WhenAsync(_SecondsPass, 1)
                .Then(TheBearerShouldHave_, NamedCardId, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARemovingCardTakesTheNamedCardEveryInterval()
        {
            await new Spec("25/3 with an interval takes the named card off the bearer at the next interval")
                .Given(TheRollIs_, 0)
                .AndAsync(TheBearerReceivesACardWith_Every_Delayed_, BCardEffect.BuffChanceRemoving, 1, false)
                .AndAsync(TheBearerHoldsTheNamedCard)
                .WhenAsync(_SecondsPass, 2)
                .Then(TheBearerShouldHave_, NamedCardId, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARemovingSideEffectWaitsForTheDelay()
        {
            await new Spec("25/3 in 2ST takes the named card off only once the card's delay has passed")
                .Given(TheRollIs_, 0)
                .AndAsync(TheBearerHoldsTheNamedCard)
                .AndAsync(TheBearerReceivesACardWith_Every_Delayed_, BCardEffect.BuffChanceRemoving, 0, true)
                .Then(TheBearerShouldHave_, NamedCardId, true)
                .WhenAsync(_SecondsPass, 1)
                .Then(TheBearerShouldHave_, NamedCardId, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFlatHpLineWithoutIntervalLandsOnce()
        {
            await new Spec("22/11 without an interval restores its amount once, as the card lands")
                .Given(TheBearerHas_Hp, 100)
                .WhenAsync(TheBearerReceivesACardRestoring_Hp, 50, false)
                .Then(TheBearerShouldHave_Hp, 150)
                .WhenAsync(_SecondsPass, 10)
                .Then(TheBearerShouldHave_Hp, 150)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APercentHpLineWithoutIntervalLandsOnce()
        {
            await new Spec("37/11 without an interval restores its share of maximum HP once, as the card lands")
                .Given(TheBearerHas_Hp, 1)
                .WhenAsync(TheBearerReceivesACardRestoring_Hp, 10, true)
                .Then(TheBearerShouldHave_Hp, 1 + _bearer.MaxHp / 10)
                .ExecuteAsync();
        }

        private void TheBearerHas_Hp(int hp) => _bearer.Hp = hp;

        private void TheBearerShouldHave_Hp(int hp) => Assert.AreEqual(hp, _bearer.Hp);

        private Task TheBearerReceivesACardRestoring_Hp(int amount, bool percent)
        {
            var effect = percent ? BCardEffect.RecoveryAndDamagePercentHpRecovered : BCardEffect.HealingBurningAndCastingRestoreHp;
            return _buffs.ApplyAsync(_bearer, new CardDto { CardId = BearerCardId, Duration = 3000 },
            [
                new BCardDto { CardId = BearerCardId, Type = effect.Type(), SubType = effect.SubType(), FirstData = amount },
            ], null);
        }

        private void TheRollIs_(int roll) => _random.Setup(r => r.Next(0, 100)).Returns(roll);

        private Task TheBearerHoldsTheNamedCard() => _buffs.ApplyAsync(_bearer, NamedCard, [], null);

        private Task TheBearerReceivesACardWith_Every_Delayed_(BCardEffect effect, int interval, bool sideEffect) =>
            _buffs.ApplyAsync(_bearer, new CardDto { CardId = BearerCardId, Duration = 3000, Delay = sideEffect ? 2 : 0 },
            [
                new BCardDto
                {
                    CardId = BearerCardId, Type = effect.Type(), SubType = effect.SubType(), FirstData = 50,
                    SecondData = NamedCardId, ThirdData = interval, IsSideEffect = sideEffect,
                },
            ], null);

        private async Task _SecondsPass(int seconds)
        {
            World.Clock.Advance(Duration.FromSeconds(seconds));
            await _buffs.TickAsync(_bearer);
        }

        private void TheBearerShouldHave_(short cardId, bool has) => Assert.AreEqual(has, _buffs.HasBuff(_bearer, cardId));
    }
}
