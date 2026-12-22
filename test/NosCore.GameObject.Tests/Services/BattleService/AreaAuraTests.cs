//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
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
    [TestClass]
    public class AreaAuraTests
    {
        private const short AuraCardId = 1959;
        private const short InflictedCardId = 1054;

        private static readonly CardDto AuraCard = new() { CardId = AuraCardId, Duration = 100, BuffType = BuffType.Good };
        private static readonly CardDto InflictedCard = new() { CardId = InflictedCardId, Duration = 20, BuffType = BuffType.Bad };

        private TestWorld World;
        private PlayerComponentBundle _bearer;
        private PlayerComponentBundle _neighbour;
        private PlayerComponentBundle _ally;
        private BuffService _buffs;
        private BCardDto[] _auraBCards = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _bearer = (await World.CreateSessionAsync()).Character;
            _neighbour = (await World.CreateSessionAsync()).Character;
            _neighbour.MaxHp = 1000;
            _neighbour.Hp = 1000;
            _ally = (await World.CreateSessionAsync()).Character;

            var catalog = new Mock<ICardCatalog>();
            catalog.Setup(c => c.GetCard(AuraCardId)).Returns(AuraCard);
            catalog.Setup(c => c.GetCard(InflictedCardId)).Returns(InflictedCard);
            catalog.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            var resolver = new Mock<ITargetResolver>();
            resolver.Setup(r => r.ResolveAround(It.IsAny<IAliveEntity>(), It.IsAny<MapInstance>(), 4))
                .Returns(() => new List<IAliveEntity> { _neighbour });
            resolver.Setup(r => r.ResolveAlliesAround(It.IsAny<IAliveEntity>(), It.IsAny<MapInstance>(), 4))
                .Returns(() => new List<IAliveEntity> { _ally });
            _buffs = new BuffService(World.Clock, catalog.Object, new Mock<IRandomProvider>().Object,
                new Mock<IDebuffResistanceService>().Object, new Mock<IGameEventDispatcher>().Object, resolver.Object);
        }

        [TestMethod]
        public async Task AreaDamageLandsEveryOneAndAHalfSeconds()
        {
            await new Spec("104/21 deals its damage to those around the bearer every 1.5 seconds")
                .GivenAsync(TheBearerHoldsAnAuraOf_Damage, 8)
                .WhenAsync(_MillisecondsPass, 1500)
                .Then(TheNeighbourShouldHave_Hp, 992)
                .AndAsync(_MillisecondsPass, 1000)
                .Then(TheNeighbourShouldHave_Hp, 992)
                .AndAsync(_MillisecondsPass, 500)
                .Then(TheNeighbourShouldHave_Hp, 984)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AreaDamageMarkedPerLevelGrowsWithTheBearer()
        {
            await new Spec("104/21 with a second value per level deals it times the bearer's level")
                .Given(TheBearerIsLevel_, (byte)50)
                .AndAsync(TheBearerHoldsAnAuraOf_DamagePerLevel, 7)
                .WhenAsync(_MillisecondsPass, 1500)
                .Then(TheNeighbourShouldHave_Hp, 650)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AreaDamageNeverTakesTheLastHitPoint()
        {
            await new Spec("104/21 leaves a neighbour on its last hit point")
                .Given(TheNeighbourHas_Hp, 5)
                .AndAsync(TheBearerHoldsAnAuraOf_Damage, 8)
                .WhenAsync(_MillisecondsPass, 1500)
                .Then(TheNeighbourShouldHave_Hp, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AreaCardLandsOnThoseAround()
        {
            await new Spec("104/51 puts its card on those around the bearer once a step has passed")
                .GivenAsync(TheBearerHoldsAnAuraCastingTheCard)
                .WhenAsync(_MillisecondsPass, 1000)
                .Then(TheNeighbourShouldHaveTheCard_, false)
                .AndAsync(_MillisecondsPass, 500)
                .Then(TheNeighbourShouldHaveTheCard_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AllyAreaCardLandsOnAlliesOnly()
        {
            await new Spec("104/52 puts its card on the bearer's allies around, not on its enemies")
                .GivenAsync(TheBearerHoldsAnAllyAuraCastingTheCard)
                .WhenAsync(_MillisecondsPass, 1000)
                .Then(TheAllyShouldHaveTheCard_, false)
                .AndAsync(_MillisecondsPass, 500)
                .Then(TheAllyShouldHaveTheCard_, true)
                .And(TheNeighbourShouldHaveTheCard_, false)
                .ExecuteAsync();
        }

        private void TheNeighbourHas_Hp(int hp) => _neighbour.Hp = hp;

        private Task TheBearerHoldsAnAuraOf_Damage(int damage) => HoldAsync(new BCardDto
        {
            Type = BCardType.CardType.AreaEffectsAndSummons, SubType = 21, FirstData = 4, SecondData = damage,
        });

        private void TheBearerIsLevel_(byte level) => _bearer.Level = level;

        private Task TheBearerHoldsAnAuraOf_DamagePerLevel(int damage) => HoldAsync(new BCardDto
        {
            Type = BCardType.CardType.AreaEffectsAndSummons, SubType = 21, FirstData = 4, SecondData = damage,
            IsSecondLevelScaled = true,
        });

        private Task TheBearerHoldsAnAuraCastingTheCard() => HoldAsync(new BCardDto
        {
            Type = BCardType.CardType.AreaEffectsAndSummons, SubType = 51, FirstData = 4, SecondData = InflictedCardId,
        });

        private Task TheBearerHoldsAnAllyAuraCastingTheCard() => HoldAsync(new BCardDto
        {
            Type = BCardType.CardType.AreaEffectsAndSummons, SubType = 52, FirstData = 4, SecondData = InflictedCardId,
        });

        private Task HoldAsync(BCardDto bCard)
        {
            _auraBCards = [bCard];
            return _buffs.ApplyAsync(_bearer, AuraCard, _auraBCards, _bearer);
        }

        private async Task _MillisecondsPass(int ms)
        {
            World.Clock.Advance(Duration.FromMilliseconds(ms));
            await _buffs.TickAsync(_bearer);
        }

        private void TheNeighbourShouldHave_Hp(int hp) => Assert.AreEqual(hp, _neighbour.Hp);

        private void TheAllyShouldHaveTheCard_(bool has) => Assert.AreEqual(has, _buffs.HasBuff(_ally, InflictedCardId));

        private void TheNeighbourShouldHaveTheCard_(bool has) => Assert.AreEqual(has, _buffs.HasBuff(_neighbour, InflictedCardId));
    }
}
