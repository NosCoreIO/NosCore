//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ScriptedInstanceService;
using Moq;
using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.IceBreakerService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;
using SpecLight;
using IceBreaker = NosCore.GameObject.Services.IceBreakerService.IceBreakerService;

namespace NosCore.GameObject.Tests.Services.IceBreakerService
{
    [TestClass]
    public class IceBreakerServiceTests
    {
        private TestWorld World;
        private IceBreaker _service;
        private ClientSession _attacker;
        private ClientSession _defender;
        private ClientSession _third;
        private MapInstance _map;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _service = World.Create<IceBreaker>();
            _attacker = await World.CreateSessionAsync();
            _defender = await World.CreateSessionAsync();
            _third = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            foreach (var session in new[] { _attacker, _defender, _third })
            {
                session.Character.MapInstance = _map;
            }
        }

        [TestMethod]
        public async Task PlayersFightOnceTheMapTurnsToPvp()
        {
            await new Spec("Two players fight each other once the Icebreaker opens PvP")
                .Given(TheMapIsAnIcebreakerWithPvp)
                .Then(TheyShouldBeOpponents_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyFightsBeforePvpOpens()
        {
            await new Spec("Players waiting in the Icebreaker cannot hit each other yet")
                .Then(TheyShouldBeOpponents_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GroupMatesFightOnTheSameSide()
        {
            await new Spec("Members of the same group never hit each other")
                .Given(TheMapIsAnIcebreakerWithPvp)
                .And(TheAttackerAndDefenderAreGrouped)
                .Then(TheyShouldBeOpponents_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenPlayerIsFrozen()
        {
            await new Spec("A player who falls is frozen on the spot with full HP, and cannot be hit any more")
                .Given(TheMapIsAnIcebreakerWithPvp)
                .WhenAsync(TheDefenderIsFrozen)
                .Then(TheDefenderShouldBeFrozenWithFullHp)
                .And(TheyShouldBeOpponents_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyJoinsOutsideTheSignUp()
        {
            await new Spec("Accepting the question once sign-up is over costs nothing")
                .Given(TheDefenderHas_Gold, 1000L)
                .WhenAsync(TheDefenderAcceptsTheQuestion)
                .Then(TheDefenderShouldHave_Gold, 1000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARunningIcebreakerIsNotStartedAgain()
        {
            await new Spec("An Icebreaker already running on the channel is not started a second time")
                .When(StartingAnIcebreaker)
                .Then(StartingAnotherShouldBeRefused)
                .ExecuteAsync();
        }

        private void TheMapIsAnIcebreakerWithPvp()
        {
            _map.MapInstanceType = MapInstanceType.IceBreakerInstance;
            _map.IsPvp = true;
        }

        private void TheAttackerAndDefenderAreGrouped()
        {
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            _attacker.Character.JoinGroup(group);
            _defender.Character.JoinGroup(group);
        }

        private Task TheDefenderIsFrozen()
        {
            _defender.Character.Hp = 0;
            _defender.Character.IsAlive = false;
            return _service.FreezeAsync(_defender.Character);
        }

        private void TheDefenderShouldBeFrozenWithFullHp()
        {
            var defender = _defender.Character;
            Assert.IsTrue(defender.IsAlive);
            Assert.AreEqual(defender.MaxHp, defender.Hp);
            Assert.IsTrue(defender.NoMove);
            Assert.IsTrue(defender.NoAttack);
        }

        private void TheyShouldBeOpponents_(bool expected) =>
            Assert.AreEqual(expected, GameObject.Services.BattleService.BattleService.CanAttack(_attacker.Character, _defender.Character));

        private void TheDefenderHas_Gold(long gold) => _defender.Character.Gold = gold;

        private Task TheDefenderAcceptsTheQuestion() => _service.JoinAsync(_defender);

        private void TheDefenderShouldHave_Gold(long gold) => Assert.AreEqual(gold, _defender.Character.Gold);

        private void StartingAnIcebreaker() => Assert.IsTrue(_service.TryStart(true));

        private void StartingAnotherShouldBeRefused() => Assert.IsFalse(_service.TryStart(true));

        [TestMethod]
        public async Task AFailingRunIsCountedAndFreesTheChannel()
        {
            using var failures = new FailureCounter("event_run");
            _failures = failures;
            await new Spec("A run that throws is counted, and the channel can start an Ice Breaker again")
                .Given(TheEventScriptCannotBeLoaded)
                .WhenAsync(ARunFails)
                .Then(TheFailureShouldBeCounted)
                .AndAsync(AnotherRunCanStartAndEnd)
                .ExecuteAsync();
        }

        private FailureCounter _failures;
        private IceBreaker _failing;

        private void TheEventScriptCannotBeLoaded()
        {
            World.Freeze<Mock<IScriptedInstanceService>>()
                .Setup(s => s.LoadScriptAsync(It.IsAny<string>()))
                .ThrowsAsync(new InvalidOperationException());
            _failing = World.Create<IceBreaker>();
        }

        private async Task ARunFails()
        {
            Assert.IsTrue(_failing.TryStart(true));
            await TheRunEndsAsync();
        }

        private async Task TheRunEndsAsync()
        {
            for (var i = 0; i < 200 && _failing.IsRunning; i++)
            {
                await Task.Delay(10);
            }
            Assert.IsFalse(_failing.IsRunning);
        }

        private void TheFailureShouldBeCounted() => Assert.IsTrue(_failures.Count >= 1);

        private async Task AnotherRunCanStartAndEnd()
        {
            Assert.IsTrue(_failing.TryStart(true));
            await TheRunEndsAsync();
        }

        // A player who stays out.
        private sealed class EmptyIcebreaker : InstanceScript
        {
            public EmptyIcebreaker() => Definition = InstanceDefinitionBuilder.Named(0, "ice-breaker", "ice-breaker")
                .WithRoom(TestWorld.TestMapId, out _)
                .Build();
        }

        private IceBreaker _scheduled;

        private void TheIcebreakerScriptIsLoaded()
        {
            var scripts = World.Freeze<Mock<IScriptedInstanceService>>();
            var script = new EmptyIcebreaker();
            scripts.Setup(s => s.LoadScriptAsync(IceBreaker.Script)).ReturnsAsync(script);
            scripts.Setup(s => s.InstantiateAsync(script, MapInstanceType.IceBreakerInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) => new ScriptedInstanceRun(
                    host, logic, new Dictionary<int, MapInstance> { [logic.Definition.Rooms[0].Key] = _map },
                    new GameObject.Services.BattleService.NpcMonsterCatalog([]), new GameObject.Services.BattleService.RandomProvider(), World.Clock,
                    World.SessionRegistry, World.Create<GameObject.Services.BattleService.AggroService>(),
                    World.Create<GameObject.Services.MapItemGenerationService.ItemThrowService>(), NullLogger.Instance,
                    World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30)));
            scripts.Setup(s => s.DisposeIfEmptyAsync(It.IsAny<ScriptedInstanceRun>())).ReturnsAsync(true);
            _scheduled = World.Create<IceBreaker>();
        }

        [TestMethod]
        public async Task TheFirstCountdownIsForLevelsOneToTwentyFiveAsANotificationOnly()
        {
            await new Spec("The first Icebreaker counts down 'in 5 minutes' for levels 1 to 25, as a notification with no chat copy")
                .Given(TheIcebreakerScriptIsLoaded)
                .WhenAsync(TheCountdownStarts)
                .Then(TheDefenderShouldSeeOnly_, new MsgiPacket
                {
                    Type = MessageType.Notification,
                    Message = Game18NConstString.IceBreakerWillStartForLevels,
                    ArgumentType = 9,
                    Game18NArguments = { (int)Game18NConstString.InMinutes, 5, 1, 25 },
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodySigningUpEndsTheIcebreakerNineSecondsAfterItsStart()
        {
            await new Spec("An Icebreaker nobody joins ends 9 s after its start with 'time has elapsed', and the next one counts from then")
                .Given(TheIcebreakerScriptIsLoaded)
                .WhenAsync(TheSignUpOpens)
                .Then(TheDefenderShouldSeeOnly_, Notification(Game18NConstString.IcebreakerStarted))
                .And(TheIcebreakerShouldBeUnderWay)
                .AndAsync(NineSecondsLaterTheDefenderShouldSee_, Notification(Game18NConstString.IcebreakerTimeElapsed))
                .AndAsync(TheIcebreakerShouldBeFreeSinceNow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadPlayerCannotSignUp()
        {
            await new Spec("A player who has just died is told they cannot register, and pays nothing")
                .Given(TheIcebreakerScriptIsLoaded)
                .And(TheDefenderHas_Gold, 1000L)
                .And(TheDefenderIsDead)
                .WhenAsync(TheSignUpOpens)
                .AndAsync(TheDefenderAcceptsTheScheduledQuestion)
                .Then(TheDefenderShouldHave_Gold, 1000L)
                .And(TheDefenderShouldBeTold_, new MsgiPacket { Message = Game18NConstString.CannotRegisterIcebreakerAfterDeath })
                .ExecuteAsync();
        }

        private void TheDefenderIsDead() => _defender.Character.IsAlive = false;

        private Task TheDefenderAcceptsTheScheduledQuestion() => _scheduled.JoinAsync(_defender);

        private void TheDefenderShouldBeTold_(MsgiPacket expected) =>
            PacketAssert.AreEqual(expected, _defender.LastPackets.OfType<MsgiPacket>().Last());

        [TestMethod]
        public void TheTopBracketAsksTwentyThousandGold()
        {
            new Spec("The 80-99 Icebreaker asks 20000 gold to join")
                .Then(TheFeeFromLevel_ShouldBe_, (byte)80, 20000L)
                .Execute();
        }

        private void TheFeeFromLevel_ShouldBe_(byte level, long fee) => Assert.AreEqual(fee, IceBreaker.EntryFee(level));

        private async Task TheCountdownStarts()
        {
            Assert.IsTrue(_scheduled.TryStart(true));
            await UntilAsync(() => _defender.LastPackets.OfType<MsgiPacket>().Any());
        }

        private async Task TheSignUpOpens()
        {
            Assert.IsTrue(_scheduled.TryStart(false));
            await UntilAsync(() => _defender.LastPackets.OfType<MsgiPacket>().Any());
        }

        private static MsgiPacket Notification(Game18NConstString message) =>
            new() { Type = MessageType.Notification, Message = message };

        private void TheDefenderShouldSeeOnly_(MsgiPacket expected) =>
            PacketAssert.AreEqual(expected, _defender.LastPackets.OfType<MsgiPacket>().Single());

        private void TheIcebreakerShouldBeUnderWay() => Assert.IsNull(_scheduled.FreeSince);

        private async Task NineSecondsLaterTheDefenderShouldSee_(MsgiPacket expected)
        {
            await Task.Delay(50);
            _defender.LastPackets.Clear();
            World.Clock.AdvanceSeconds(9);
            await UntilAsync(() => _defender.LastPackets.OfType<MsgiPacket>().Any());
            TheDefenderShouldSeeOnly_(expected);
        }

        private async Task TheIcebreakerShouldBeFreeSinceNow()
        {
            await UntilAsync(() => _scheduled.FreeSince != null);
            Assert.AreEqual(World.Clock.GetUtcNow(), _scheduled.FreeSince);
        }

        private static async Task UntilAsync(Func<bool> condition)
        {
            for (var i = 0; i < 300 && !condition(); i++)
            {
                await Task.Delay(10);
            }

            Assert.IsTrue(condition());
        }
    }
}
