//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class TimeoutBuffTests
    {
        private const short FirstCardId = 136;
        private const short FollowUpCardId = 29;

        private static readonly CardDto FirstCard = new()
        {
            CardId = FirstCardId, Duration = 100, TimeoutBuff = FollowUpCardId, TimeoutBuffChance = 30
        };

        private static readonly CardDto FollowUpCard = new() { CardId = FollowUpCardId, Duration = 1200 };

        private FakeClock _clock;
        private Mock<IRandomProvider> _random;
        private BuffService _service;
        private MapWorld _world;
        private IAliveEntity _target;

        [TestInitialize]
        public void Setup()
        {
            _clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            var catalog = new Mock<ICardCatalog>();
            catalog.Setup(c => c.GetCard(FirstCardId)).Returns(FirstCard);
            catalog.Setup(c => c.GetCard(FollowUpCardId)).Returns(FollowUpCard);
            catalog.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            _random = new Mock<IRandomProvider>();
            _world = new MapWorld(_clock);
            _target = new MonsterComponentBundle(
                _world.Exclusive(w => w.Create(
                    new EntityIdentityComponent(1, VisualType.Monster),
                    new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
                    new NpcStateComponent())),
                _world);
            _service = new BuffService(_clock, catalog.Object, _random.Object, new Mock<IDebuffResistanceService>().Object, new Mock<IGameEventDispatcher>().Object, new Mock<ITargetResolver>().Object);
        }

        private void RollGives(int value) => _random.Setup(r => r.Next(0, 100)).Returns(value);

        [TestMethod]
        public async Task AnExpiredCardHandsOverToItsFollowUp()
        {
            RollGives(29);
            await _service.ApplyAsync(_target, FirstCard, Array.Empty<BCardDto>(), null);

            _clock.Advance(Duration.FromSeconds(10));
            await _service.TickAsync(_target);

            Assert.IsFalse(_service.HasBuff(_target, FirstCardId));
            Assert.IsTrue(_service.HasBuff(_target, FollowUpCardId));
        }

        [TestMethod]
        public async Task TheFollowUpKeepsTheLevelOfACasterWhoIsGone()
        {
            RollGives(0);
            var entity = _world.Exclusive(w => w.Create(new NpcDataComponent { Level = 60 }));
            await _service.ApplyAsync(_target, FirstCard, Array.Empty<BCardDto>(), new MonsterComponentBundle(entity, _world));
            _world.DestroyEntity(entity);

            _clock.Advance(Duration.FromSeconds(10));
            await _service.TickAsync(_target);

            Assert.AreEqual((byte)60, _service.GetActiveBuffs(_target).Single().CasterLevel);
        }

        [TestMethod]
        [DataRow(true, false, 5, 300)]
        [DataRow(true, true, 20, 3)]
        [DataRow(false, false, 5, 5)]
        public async Task ACardsValuesFollowTheLevelOfWhoeverGaveIt(bool scaled, bool divided, int value, int expected)
        {
            var line = new BCardDto { FirstData = value, IsLevelScaled = scaled, IsLevelDivided = divided };
            var caster = new MonsterComponentBundle(_world.Exclusive(w => w.Create(new NpcDataComponent { Level = 60 })), _world);

            await _service.ApplyAsync(_target, FirstCard, [line], caster);

            var held = _service.GetActiveBuffs(_target).Single().BCards.Single();
            Assert.AreEqual(expected, BattleStatsProvider.ScaleByLevel(held, 20));
        }

        [TestMethod]
        public async Task ACardNobodyGaveFollowsItsBearersLevel()
        {
            await _service.ApplyAsync(_target, FirstCard, [new BCardDto { FirstData = 5, IsLevelScaled = true }], null);

            var held = _service.GetActiveBuffs(_target).Single().BCards.Single();
            Assert.AreEqual(100, BattleStatsProvider.ScaleByLevel(held, 20));
        }

        [TestMethod]
        public async Task AFailedRollLeavesNoFollowUp()
        {
            RollGives(30);
            await _service.ApplyAsync(_target, FirstCard, Array.Empty<BCardDto>(), null);

            _clock.Advance(Duration.FromSeconds(10));
            await _service.TickAsync(_target);

            Assert.AreEqual(0, _service.GetActiveBuffs(_target).Count);
        }

        [TestMethod]
        public async Task TheFollowUpWaitsForTheCardToRunOut()
        {
            RollGives(0);
            await _service.ApplyAsync(_target, FirstCard, Array.Empty<BCardDto>(), null);

            _clock.Advance(Duration.FromSeconds(9));
            await _service.TickAsync(_target);

            Assert.IsTrue(_service.HasBuff(_target, FirstCardId));
            Assert.IsFalse(_service.HasBuff(_target, FollowUpCardId));
        }

        [TestMethod]
        public async Task AMonsterImmuneToDebuffsGetsNoBadFollowUp()
        {
            RollGives(0);
            var catalog = new Mock<ICardCatalog>();
            catalog.Setup(c => c.GetCard(FirstCardId)).Returns(FirstCard);
            catalog.Setup(c => c.GetCard(FollowUpCardId)).Returns(new CardDto
            {
                CardId = FollowUpCardId, Duration = 1200, BuffType = NosCore.Data.Enumerations.Buff.BuffType.Bad
            });
            catalog.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            var service = new BuffService(_clock, catalog.Object, _random.Object, new Mock<IDebuffResistanceService>().Object, new Mock<IGameEventDispatcher>().Object, new Mock<ITargetResolver>().Object);
            var immune = new MonsterComponentBundle(
                _world.Exclusive(w => w.Create(
                    new EntityIdentityComponent(1, VisualType.Monster),
                    new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
                    new NpcStateComponent { NpcMonster = new NpcMonsterDto { CantDebuff = true } })),
                _world);
            await service.ApplyAsync(immune, FirstCard, Array.Empty<BCardDto>(), null);

            _clock.Advance(Duration.FromSeconds(10));
            await service.TickAsync(immune);

            Assert.AreEqual(0, service.GetActiveBuffs(immune).Count);
        }
    }
}
