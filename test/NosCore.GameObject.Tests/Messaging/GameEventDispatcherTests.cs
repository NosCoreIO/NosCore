//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging
{
    [TestClass]
    public class GameEventDispatcherTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Handled _handled;
        private GameEventDispatcher _dispatcher;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _handled = new Handled();
            var services = new ServiceCollection().AddSingleton(_handled).BuildServiceProvider();
            _dispatcher = new GameEventDispatcher(services, NullLogger<GameEventDispatcher>.Instance,
                TestLocalizers.Log);
        }

        [TestMethod]
        public void AnEventAboutAPlayerInTheWorldIsKept()
        {
            Assert.IsFalse(new NpcTalkedEvent(_session.Character, new Mock<INonPlayableEntity>().Object).PlayerHasLeft);
            Assert.IsFalse(new MapInstanceEnteredEvent(_session, _session.Character.MapInstance, _session.Character.MapInstance).PlayerHasLeft);
        }

        [TestMethod]
        public void AnEventAboutAPlayerWhoLeftIsDropped()
        {
            var character = _session.Character;
            var map = character.MapInstance;

            _session.ClearPlayerEntity();

            Assert.IsTrue(new NpcTalkedEvent(character, new Mock<INonPlayableEntity>().Object).PlayerHasLeft);
            Assert.IsTrue(new ItemWornEvent(character, 1).PlayerHasLeft);
            Assert.IsTrue(new MapInstanceEnteredEvent(_session, map, map).PlayerHasLeft);
        }

        [TestMethod]
        public async Task AnEventAboutAPlayerWhoLeftIsNotHandled()
        {
            await _dispatcher.RaiseAsync(new Probe("left", PlayerHasLeft: true));
            await _dispatcher.RaiseAsync(new Probe("here", PlayerHasLeft: false));

            CollectionAssert.AreEqual(new List<string> { "first here", "second here", "third here" }, _handled.Names);
        }

        [TestMethod]
        public async Task EveryHandlerRunsInItsOrderBeforeTheRaiseReturns()
        {
            await _dispatcher.RaiseAsync(new Probe("raised", PlayerHasLeft: false));

            CollectionAssert.AreEqual(new List<string> { "first raised", "second raised", "third raised" }, _handled.Names);
        }

        [TestMethod]
        public async Task AHandlerThatFailsDoesNotStopTheOthers()
        {
            await _dispatcher.RaiseAsync(new Probe("fail", PlayerHasLeft: false));

            CollectionAssert.AreEqual(new List<string> { "first fail", "third fail" }, _handled.Names);
        }

        [TestMethod]
        public async Task AFailingHandlerIsCountedAsAGameEventFailure()
        {
            using var failures = new FailureCounter("game_event");

            await _dispatcher.RaiseAsync(new Probe("fail", PlayerHasLeft: false));

            Assert.IsGreaterThanOrEqualTo(1, failures.Count);
        }

        [TestMethod]
        public async Task ARequestThatNeedsTheMasterTellsWhoeverRaisedItThatTheMasterIsUnavailable() =>
            await Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => _dispatcher.RaiseAsync(new Request()));

        [TestMethod]
        public Task AnythingElseGoesOnWithoutTheMaster() => _dispatcher.RaiseAsync(new Report());

        [TestMethod]
        public void AKillIsRewardedBeforeItCountsForAQuest()
        {
            var handlers = GameEventDispatcher.HandlerTypesOf<EntityDiedEvent>().ToList();

            var reward = handlers.IndexOf(typeof(RewardDistributionHandler));
            Assert.IsTrue(reward >= 0 && reward < handlers.IndexOf(typeof(OnEntityDiedHandler)));
        }

        [TestMethod]
        public void AMateIsKnockedOutAfterEveryOtherHandlerReadIt()
        {
            var handlers = GameEventDispatcher.HandlerTypesOf<EntityDiedEvent>();

            Assert.AreEqual(typeof(MateDeathHandler), handlers[^1]);
        }

        [TestMethod]
        public async Task AnEventRaisedOutsideAnyMapIsHandledOnItsSubjectsMap()
        {
            await _dispatcher.RaiseAsync(new Probe("away", PlayerHasLeft: false, _session.Character));

            CollectionAssert.Contains(_handled.Names, "on its map away");
        }

        [TestMethod]
        public async Task AnEventFollowsAPlayerWhoChangedMapWhileItWaited()
        {
            var left = _session.Character.MapInstance;
            var entered = World.CreateTimeSpaceRoom();
            var waiting = new TaskCompletionSource();
            var moving = MapExecutor.RunExclusiveAsync(left.Executor, entered.Executor, async () =>
            {
                await waiting.Task;
                Assert.IsTrue(MapChangeService.MovePlayer(_session, left, entered, null, null));
            });

            var raised = _dispatcher.RaiseAsync(new Probe("moved", PlayerHasLeft: false, _session.Character));
            waiting.SetResult();
            await moving;
            await raised;

            CollectionAssert.AreEqual(new List<string> { "first moved", "second moved", "third moved", "on its map moved" }, _handled.Names);
        }

        [TestMethod]
        public async Task AnEventWithoutASubjectIsHandledWhereItWasRaised()
        {
            await _dispatcher.RaiseAsync(new Probe("nowhere", PlayerHasLeft: false));

            CollectionAssert.DoesNotContain(_handled.Names, "on its map nowhere");
        }

        [TestMethod]
        public async Task AKeyedEventReachesOnlyTheHandlersOfItsKeyAndThoseWithoutAKey()
        {
            await _dispatcher.RaiseAsync(new KeyedProbe(2));

            CollectionAssert.AreEqual(new List<string> { "any 2", "blue or red 2" }, _handled.Names);
        }

        [TestMethod]
        public async Task AKeyedEventWithNoMatchingKeyReachesOnlyTheHandlersWithoutAKey()
        {
            await _dispatcher.RaiseAsync(new KeyedProbe(9));

            CollectionAssert.AreEqual(new List<string> { "any 9" }, _handled.Names);
        }

        [TestMethod]
        public async Task AHandlerIsBuiltOnceAndKeptForTheNextEvents()
        {
            await _dispatcher.RaiseAsync(new Counted());
            await _dispatcher.RaiseAsync(new Counted());

            Assert.AreEqual((1, 2), (_handled.Built, _handled.Names.Count));
        }

        [TestMethod]
        public void EveryHandlerOfAKeyedEventIsStillListed()
        {
            CollectionAssert.AreEquivalent(
                new[] { typeof(AnyColourHandler), typeof(BlueOrRedHandler), typeof(GreenHandler) },
                GameEventDispatcher.HandlerTypesOf<KeyedProbe>().ToList());
        }

        public sealed record KeyedProbe(int Colour) : IKeyedGameEvent
        {
            public IAliveEntity? Subject => null;

            public IEnumerable<GameEventKey> RouteKeys => [new(typeof(OnColourAttribute), Colour)];
        }

        public sealed class OnColourAttribute(int colour) : GameEventKeyAttribute<KeyedProbe>
        {
            public int Colour { get; } = colour;
        }

        public sealed class AnyColourHandler(Handled handled)
        {
            public void Handle(KeyedProbe probe) => handled.Names.Add("any " + probe.Colour);
        }

        [OnColour(1)]
        [OnColour(2)]
        public sealed class BlueOrRedHandler(Handled handled)
        {
            public void Handle(KeyedProbe probe) => handled.Names.Add("blue or red " + probe.Colour);
        }

        [OnColour(3)]
        public sealed class GreenHandler(Handled handled)
        {
            public void Handle(KeyedProbe probe) => handled.Names.Add("green " + probe.Colour);
        }

        public sealed record Probe(string Name, bool PlayerHasLeft, IAliveEntity? Subject = null) : IGameEvent, IPlayerEvent;

        public sealed record Request : IGameEvent, IPlayerRequestEvent
        {
            public IAliveEntity? Subject => null;

            public bool PlayerHasLeft => false;
        }

        public sealed record Report : IGameEvent
        {
            public IAliveEntity? Subject => null;
        }

        public sealed class MasterDownHandler
        {
            public void Handle(Request request) => throw new MasterUnavailableException(nameof(Request));

            public void Handle(Report report) => throw new MasterUnavailableException(nameof(Report));
        }

        public sealed class Handled
        {
            public List<string> Names { get; } = [];

            public int Built { get; set; }
        }

        public sealed record Counted : IGameEvent
        {
            public IAliveEntity? Subject => null;
        }

        public sealed class CountedHandler
        {
            private readonly Handled _handled;

            public CountedHandler(Handled handled)
            {
                _handled = handled;
                handled.Built++;
            }

            public void Handle(Counted counted) => _handled.Names.Add("counted");
        }

        [GameEventOrder(-1)]
        public sealed class ZFirstProbeHandler(Handled handled)
        {
            public void Handle(Probe probe) => handled.Names.Add("first " + probe.Name);
        }

        public sealed class ASecondProbeHandler(Handled handled)
        {
            public async Task HandleAsync(Probe probe)
            {
                await Task.Yield();
                if (probe.Name == "fail")
                {
                    throw new InvalidOperationException();
                }

                handled.Names.Add("second " + probe.Name);
            }
        }

        public sealed class BThirdProbeHandler(Handled handled)
        {
            public void Handle(Probe probe)
            {
                handled.Names.Add("third " + probe.Name);
                if (probe.Subject?.MapInstance.Executor.IsCurrent == true)
                {
                    handled.Names.Add("on its map " + probe.Name);
                }
            }
        }
    }
}
