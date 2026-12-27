//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class BuffExpiryPacketTests
    {
        private TestWorld World;
        private static readonly CardDto Card = new() { CardId = 136, Duration = 100 };

        private readonly List<IPacket> _broadcast = new();
        private FakeClock _clock;
        private BuffService _service;
        private ClientSession _session;
        private Mock<IGameEventDispatcher> _gameEvents;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var mapSessions = new Mock<ISessionGroup>();
            mapSessions.Setup(s => s.Broadcast(It.IsAny<IPacket[]>()))
                .Callback<IPacket[]>(packets => _broadcast.AddRange(packets))
                .Returns(Task.CompletedTask);
            mapSessions.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((packets, _) => _broadcast.AddRange(packets))
                .Returns(Task.CompletedTask);
            _session.Character.MapInstance.Sessions = mapSessions.Object;
            _clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            _service = new BuffService(_clock, new Mock<ICardCatalog>().Object, new Mock<IRandomProvider>().Object, new Mock<IDebuffResistanceService>().Object, (_gameEvents = new Mock<IGameEventDispatcher>()).Object, new Mock<ITargetResolver>().Object);
        }

        [TestMethod]
        public async Task AnExpiredBuffTakesItsIconDown()
        {
            await _service.ApplyAsync(_session.Character, Card, Array.Empty<BCardDto>(), null);
            _session.LastPackets.Clear();

            _clock.Advance(Duration.FromSeconds(10));
            await _service.TickAsync(_session.Character);

            var bf = _session.LastPackets.OfType<BfPacket>().Single();
            Assert.AreEqual(_session.Character.VisualId, bf.VisualId);
            Assert.AreEqual(Card.CardId, bf.Buff.NotNull().BuffId);
            Assert.AreEqual(0, bf.Buff.NotNull().Duration);
            Assert.IsFalse(_broadcast.OfType<BfePacket>().Any());
        }

        [TestMethod]
        public async Task ACardComesDownAtItsBearersLevel()
        {
            var caster = await World.CreateSessionAsync();
            caster.Character.Level = 71;
            _session.Character.Level = 76;
            await _service.ApplyAsync(_session.Character, Card, Array.Empty<BCardDto>(), caster.Character);
            _session.LastPackets.Clear();

            _clock.Advance(Duration.FromSeconds(10));
            await _service.TickAsync(_session.Character);

            Assert.AreEqual(76, _session.LastPackets.OfType<BfPacket>().Single().BuffLevel);
        }

        [TestMethod]
        public async Task AStunLandingAndEndingBothRefreshTheMovementCondition()
        {
            var stun = new[] { new BCardDto { Type = BCardType.CardType.SpecialAttack, SubType = 11 }, new BCardDto { Type = BCardType.CardType.Move, SubType = 11 } };
            await _service.ApplyAsync(_session.Character, Card, stun, null);
            _clock.Advance(Duration.FromSeconds(10));
            await _service.TickAsync(_session.Character);

            _gameEvents.Verify(b => b.RaiseAsync(It.IsAny<MovementConditionChangedEvent>()), Times.Exactly(2));
        }

        [TestMethod]
        public async Task ASpeedCardThatGrowsRefreshesTheSpeedAtEachInterval()
        {
            var gallop = new[]
            {
                new BCardDto
                {
                    Type = BCardEffect.SummonedMonsterAttackMovementSpeedCapped.Type(),
                    SubType = BCardEffect.SummonedMonsterAttackMovementSpeedCapped.SubType(), FirstData = 1, SecondData = 3, ThirdData = 1,
                },
            };
            await _service.ApplyAsync(_session.Character, Card, gallop, null);
            _clock.Advance(Duration.FromSeconds(2));
            await _service.TickAsync(_session.Character);

            _gameEvents.Verify(b => b.RaiseAsync(It.IsAny<MovementConditionChangedEvent>()), Times.Exactly(2));
        }

        [TestMethod]
        public async Task HidingAndComingOutOfHidingBothRefreshTheSpeed()
        {
            var hide = new[] { new BCardDto { Type = BCardEffect.SpecialActionsHide.Type(), SubType = BCardEffect.SpecialActionsHide.SubType() } };
            await _service.ApplyAsync(_session.Character, Card, hide, null);
            _clock.Advance(Duration.FromSeconds(10));
            await _service.TickAsync(_session.Character);

            _gameEvents.Verify(b => b.RaiseAsync(It.IsAny<MovementConditionChangedEvent>()), Times.Exactly(2));
        }

        [TestMethod]
        public async Task ABuffThatLeavesMovementAloneRefreshesNothing()
        {
            await _service.ApplyAsync(_session.Character, Card, Array.Empty<BCardDto>(), null);
            _clock.Advance(Duration.FromSeconds(10));
            await _service.TickAsync(_session.Character);

            _gameEvents.Verify(b => b.RaiseAsync(It.IsAny<MovementConditionChangedEvent>()), Times.Never);
        }

        [TestMethod]
        public async Task ABuffRunningOutOnAPlayerIsAnnounced()
        {
            await _service.ApplyAsync(_session.Character, Card, Array.Empty<BCardDto>(), null);
            _clock.Advance(Duration.FromSeconds(10));
            await _service.TickAsync(_session.Character);

            _gameEvents.Verify(b => b.RaiseAsync(It.Is<BuffExpiredEvent>(e => e.CardId == Card.CardId)), Times.Once);
        }

        [TestMethod]
        public async Task ABuffTakenOffEarlyIsNotAnnouncedAsRunOut()
        {
            await _service.ApplyAsync(_session.Character, Card, Array.Empty<BCardDto>(), null);
            await _service.RemoveAsync(_session.Character, Card.CardId);
            _clock.Advance(Duration.FromSeconds(10));
            await _service.TickAsync(_session.Character);

            _gameEvents.Verify(b => b.RaiseAsync(It.IsAny<BuffExpiredEvent>()), Times.Never);
        }

        [TestMethod]
        public async Task ABuffStillRunningSendsNothing()
        {
            await _service.ApplyAsync(_session.Character, Card, Array.Empty<BCardDto>(), null);
            _broadcast.Clear();

            _clock.Advance(Duration.FromSeconds(9));
            await _service.TickAsync(_session.Character);

            Assert.AreEqual(0, _broadcast.Count);
        }
    }
}
