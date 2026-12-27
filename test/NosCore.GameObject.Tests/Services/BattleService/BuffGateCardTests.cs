//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.Data.Enumerations.Buff;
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
    public class BuffGateCardTests
    {
        private const short ShieldId = 1439;
        private const short CurseId = 675;
        private const short DebuffId = 10;
        private const short HighDebuffId = 11;
        private const short BlessingId = 20;
        private const short HighBlessingId = 21;
        private const short FragileId = 920;
        private const short PoisonId = 575;
        private const short OneShotId = 1420;
        private const short GlassId = 921;
        private const short SpiritId = 601;
        private const short NextSpiritId = 602;

        private readonly Dictionary<short, (CardDto Card, BCardDto[] BCards)> _cards = new()
        {
            [ShieldId] = (new CardDto { CardId = ShieldId, Duration = 600, BuffType = BuffType.Good, Level = 4 },
                [Card(BCardEffect.BlockBadEffects, 2, 4)]),
            [CurseId] = (new CardDto { CardId = CurseId, Duration = 600, BuffType = BuffType.Bad, Level = 2 },
                [Card(BCardEffect.NegateGoodEffect, 100, 4)]),
            [DebuffId] = (new CardDto { CardId = DebuffId, Duration = 600, BuffType = BuffType.Bad, Level = 3 }, []),
            [HighDebuffId] = (new CardDto { CardId = HighDebuffId, Duration = 600, BuffType = BuffType.Bad, Level = 5 }, []),
            [BlessingId] = (new CardDto { CardId = BlessingId, Duration = 600, BuffType = BuffType.Good, Level = 3 }, []),
            [HighBlessingId] = (new CardDto { CardId = HighBlessingId, Duration = 600, BuffType = BuffType.Good, Level = 4 }, []),
            [FragileId] = (new CardDto { CardId = FragileId, Duration = 600, BuffType = BuffType.Good, Level = 10 },
                [Card(BCardEffect.BuffEndsAfterHitCount, 2, FragileId)]),
            [GlassId] = (new CardDto { CardId = GlassId, Duration = 600, BuffType = BuffType.Good, Level = 10 },
                [Card(BCardEffect.BuffEndsAfterDamageTaken, 500, GlassId)]),
            [SpiritId] = (new CardDto { CardId = SpiritId, Duration = 3000, BuffType = BuffType.Good, Level = 1, TimeoutBuff = NextSpiritId, TimeoutBuffChance = 100 },
                [Card(BCardEffect.SeSpecialistEndsOnDamageTaken, SpiritId, 50)]),
            [NextSpiritId] = (new CardDto { CardId = NextSpiritId, Duration = 1500, BuffType = BuffType.Good, Level = 2 },
                [Card(BCardEffect.SeSpecialistEndsOnDamageTaken, NextSpiritId, 40)]),
            [OneShotId] = (new CardDto { CardId = OneShotId, Duration = 600, BuffType = BuffType.Good, Level = 4 },
                [Card(BCardEffect.SpecialDamageAndExplosionsEffectEndsAfterAttacks, 2, OneShotId)]),
            [PoisonId] = (new CardDto { CardId = PoisonId, Duration = 600, BuffType = BuffType.Bad, Level = 3 },
                [Card(BCardEffect.SniperAttackKillerHpIncreasing, 30, 0)]),
        };

        private BuffService _service;
        private IAliveEntity _target;
        private IAliveEntity _killer;

        private static BCardDto Card(BCardEffect effect, int first, int second) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        [TestInitialize]
        public void Setup()
        {
            var clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            var catalog = new Mock<ICardCatalog>();
            catalog.Setup(c => c.GetCard(It.IsAny<short>())).Returns((short id) => _cards.TryGetValue(id, out var c) ? c.Card : null);
            catalog.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns((short id) => _cards.TryGetValue(id, out var c) ? c.BCards : []);
            var random = new Mock<IRandomProvider>();
            random.Setup(r => r.Next(0, 100)).Returns(0);
            var world = new MapWorld(clock);
            _target = new MonsterComponentBundle(
                world.Exclusive(w => w.Create(
                    new EntityIdentityComponent(1, VisualType.Monster),
                    new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
                    new NpcStateComponent { NpcMonster = new NpcMonsterDto() },
                    new NpcDataComponent(1, 0, 1, 0, 0, 0))),
                world);
            _killer = new MonsterComponentBundle(
                world.Exclusive(w => w.Create(
                    new HealthComponent(400, 1000, true),
                    new ManaComponent(300, 1000),
                    new NpcStateComponent { NpcMonster = new NpcMonsterDto() },
                    new NpcDataComponent(2, 0, 1, 0, 0, 0))),
                world);
            _service = new BuffService(clock, catalog.Object, random.Object, new Mock<IDebuffResistanceService>().Object,
                new Mock<IGameEventDispatcher>().Object, new Mock<ITargetResolver>().Object);
        }

        private Task GiveAsync(short cardId) =>
            _service.ApplyAsync(_target, _cards[cardId].Card, _cards[cardId].BCards, null);

        private Task InflictAsync(short cardId) =>
            _service.InflictCardsAsync(_target, null, [Card(BCardEffect.BuffChanceCausing, 100, cardId)]);

        [TestMethod]
        public async Task TheShieldTurnsAwayItsCountOfBadEffectsThenEnds()
        {
            await GiveAsync(ShieldId);

            await InflictAsync(DebuffId);
            Assert.IsFalse(_service.HasBuff(_target, DebuffId));
            Assert.IsTrue(_service.HasBuff(_target, ShieldId));

            await InflictAsync(DebuffId);
            Assert.IsFalse(_service.HasBuff(_target, DebuffId));
            Assert.IsFalse(_service.HasBuff(_target, ShieldId));

            await InflictAsync(DebuffId);
            Assert.IsTrue(_service.HasBuff(_target, DebuffId));
        }

        [TestMethod]
        public async Task TheShieldLetsHigherLevelEffectsThrough()
        {
            await GiveAsync(ShieldId);

            await InflictAsync(HighDebuffId);

            Assert.IsTrue(_service.HasBuff(_target, HighDebuffId));
        }

        [TestMethod]
        public async Task TheCurseBlocksGoodEffectsBelowItsLevel()
        {
            await GiveAsync(CurseId);

            await InflictAsync(BlessingId);
            await InflictAsync(HighBlessingId);

            Assert.IsFalse(_service.HasBuff(_target, BlessingId));
            Assert.IsTrue(_service.HasBuff(_target, HighBlessingId));
        }

        [TestMethod]
        public async Task ASpiritGivesWayToTheNextOnceItHasTakenItsThousandsOfDamage()
        {
            await GiveAsync(SpiritId);

            await _service.CountDamageTakenAsync(_target, 30000);
            await _service.CountDamageTakenAsync(_target, 19999);
            Assert.IsTrue(_service.HasBuff(_target, SpiritId));
            Assert.IsFalse(_service.HasBuff(_target, NextSpiritId));

            await _service.CountDamageTakenAsync(_target, 45000);
            Assert.IsFalse(_service.HasBuff(_target, SpiritId));
            Assert.IsTrue(_service.HasBuff(_target, NextSpiritId));
        }

        [TestMethod]
        public async Task AFragileCardEndsAfterItsCountOfHits()
        {
            await GiveAsync(FragileId);

            await _service.CountHitTakenAsync(_target, 100);
            Assert.IsTrue(_service.HasBuff(_target, FragileId));

            await _service.CountHitTakenAsync(_target, 100);
            Assert.IsFalse(_service.HasBuff(_target, FragileId));
        }

        [TestMethod]
        public async Task ACardEndsAfterItsCountOfAttacksMade()
        {
            await GiveAsync(OneShotId);

            await _service.CountAttackMadeAsync(_target);
            Assert.IsTrue(_service.HasBuff(_target, OneShotId));

            await _service.CountAttackMadeAsync(_target);
            Assert.IsFalse(_service.HasBuff(_target, OneShotId));
        }

        [TestMethod]
        public async Task AMissDoesNotUseUpACardThatEndsAfterAttacks()
        {
            await GiveAsync(OneShotId);

            await _service.CountAttackMadeAsync(_target);
            await _service.CountAttackMadeAsync(_target, landed: false);

            Assert.IsTrue(_service.HasBuff(_target, OneShotId));
        }

        [TestMethod]
        public async Task APoisonedPlayerHealsTheirKillerByAShareOfTheMissingHp()
        {
            await GiveAsync(PoisonId);

            await _service.ApplyKillerHpCardsAsync(_target, _killer);

            Assert.AreEqual(400 + 600 * 30 / 100, _killer.Hp);
        }

        [TestMethod]
        public async Task ACardEndsOnceItsBearerHasLostEnoughHpToHits()
        {
            await _service.ApplyAsync(_target, _cards[GlassId].Card, _cards[GlassId].BCards, null);

            await _service.CountHitTakenAsync(_target, 300);
            Assert.IsTrue(_service.HasBuff(_target, GlassId));

            await _service.CountHitTakenAsync(_target, 200);
            Assert.IsFalse(_service.HasBuff(_target, GlassId));
        }

        [TestMethod]
        public async Task AnInstantCardTakesAShareOfMaxHpAndMp()
        {
            await _service.ApplyOnceAsync(_killer, [
                Card(BCardEffect.RecoveryAndDamagePercentHpReduced, 10, 0),
                Card(BCardEffect.RecoveryAndDamagePercentMpReduced, 20, 0)]);

            Assert.AreEqual(300, _killer.Hp);
            Assert.AreEqual(100, _killer.Mp);
        }

        [TestMethod]
        public async Task AnInstantCardRestoresAFixedAmountOfHpAndMp()
        {
            await _service.ApplyOnceAsync(_killer, [
                Card(BCardEffect.HealingBurningAndCastingRestoreHp, 150, 0),
                Card(BCardEffect.HealingBurningAndCastingRestoreMp, 900, 0)]);

            Assert.AreEqual(550, _killer.Hp);
            Assert.AreEqual(1000, _killer.Mp);
        }

        [TestMethod]
        public async Task AnInstantCardLeavesTheTargetAtOneHpAtWorst()
        {
            await _service.ApplyOnceAsync(_killer, [Card(BCardEffect.RecoveryAndDamagePercentHpReduced, 90, 0)]);

            Assert.AreEqual(1, _killer.Hp);
        }
    }
}
