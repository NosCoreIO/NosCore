//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Battle;
using NosCore.GameObject.Services.ScriptedInstanceService;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Messaging.Events;
using NosCore.Tests.Shared;
using SpecLight;
using RainbowBattle = NosCore.GameObject.Services.RainbowBattleService.RainbowBattleService;

namespace NosCore.GameObject.Tests.Services.RainbowBattleService
{
    [TestClass]
    public class RainbowBattleServiceTests
    {
        private TestWorld World;
        private RainbowBattle _service;
        private ClientSession _red;
        private ClientSession _blue;
        private MapInstance _map;
        private List<List<(long CharacterId, RainbowBattleTeamType Team)>> _battles = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _service = World.Create<RainbowBattle>();
            _red = await World.CreateSessionAsync();
            _blue = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            foreach (var session in new[] { _red, _blue })
            {
                session.Character.MapInstance = _map;
            }
        }

        [TestMethod]
        public async Task OppositeTeamsFightOnTheBattleMap()
        {
            await new Spec("Players of opposite teams can hit each other on the battle map")
                .Given(TheMapIsARainbowBattle)
                .And(ThePlayersAreOn_And_, RainbowBattleTeamType.Red, RainbowBattleTeamType.Blue)
                .Then(TheyShouldBeOpponents_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TeammatesNeverFight()
        {
            await new Spec("Players of the same team never hit each other")
                .Given(TheMapIsARainbowBattle)
                .And(ThePlayersAreOn_And_, RainbowBattleTeamType.Red, RainbowBattleTeamType.Red)
                .Then(TheyShouldBeOpponents_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFrozenPlayerCannotBeHit()
        {
            await new Spec("A frozen player is out of the fight until they thaw")
                .Given(TheMapIsARainbowBattle)
                .And(ThePlayersAreOn_And_, RainbowBattleTeamType.Red, RainbowBattleTeamType.Blue)
                .And(TheBluePlayerIsFrozen)
                .Then(TheyShouldBeOpponents_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TeamsOnlyFightInsideTheBattle()
        {
            await new Spec("Rainbow Battle teams mean nothing outside the battle map")
                .Given(ThePlayersAreOn_And_, RainbowBattleTeamType.Red, RainbowBattleTeamType.Blue)
                .Then(TheyShouldBeOpponents_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TooFewPlayersStartNothing()
        {
            await new Spec("Fewer registrants than a battle needs start no battle")
                .When(Splitting_Players, 9)
                .Then(ThereShouldBe_Battles, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TeamsAreDealtOutEvenly()
        {
            await new Spec("Ten registrants make one battle of five against five, the strongest on red")
                .When(Splitting_Players, 10)
                .Then(ThereShouldBe_Battles, 1)
                .And(BattleSizesShouldBe_, new[] { 10 })
                .And(EachBattleShouldHaveEvenTeams)
                .And(TheStrongestShouldBeRedAndTheNextTwoBlue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullBattleOpensASecondOne()
        {
            await new Spec("More registrants than one battle holds are shared between two battles of similar size")
                .When(Splitting_Players, 31)
                .Then(ThereShouldBe_Battles, 2)
                .And(BattleSizesShouldBe_, new[] { 16, 15 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BiggerCrystalsScoreMore()
        {
            await new Spec("A large crystal is worth three points, a medium two and a small one")
                .Then(CrystalsShouldScore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARunningBattleIsNotStartedAgain()
        {
            await new Spec("A Rainbow Battle already open on the channel is not started a second time")
                .Given(TheEventScriptIsStillLoading)
                .When(StartingARainbowBattle)
                .Then(StartingAnotherShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodySignsUpWhileNothingIsOpen()
        {
            await new Spec("Asking to sign up while no Rainbow Battle is open does nothing")
                .WhenAsync(TheRedPlayerAsksToSignUp)
                .Then(TheRedPlayerShouldGetNoSearchWindow)
                .ExecuteAsync();
        }

        private void TheMapIsARainbowBattle() => _map.MapInstanceType = MapInstanceType.RainbowBattleInstance;

        [TestMethod]
        public async Task OnlyFamilyMembersOnTheWinningTeamWinTheBattle()
        {
            await new Spec("Family members who finish a battle won by red are all finishers, and only those on red won")
                .When(TheBattleEndsWithTheWinner_, (RainbowBattleTeamType?)RainbowBattleTeamType.Red)
                .Then(TheFinishersShouldBe_, new long[] { 1, 2 })
                .And(TheWinnersShouldBe_, new long[] { 1 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADrawHasNoWinner()
        {
            await new Spec("A drawn battle is finished by every family member and won by none")
                .When(TheBattleEndsWithTheWinner_, (RainbowBattleTeamType?)null)
                .Then(TheFinishersShouldBe_, new long[] { 1, 2 })
                .And(TheWinnersShouldBe_, new long[0])
                .ExecuteAsync();
        }

        private List<RainbowBattleFinisher> _finishers = [];

        private void TheBattleEndsWithTheWinner_(RainbowBattleTeamType? winner) =>
            _finishers = RainbowBattle.Finishers(
            [
                (100, 1, RainbowBattleTeamType.Red),
                (100, 2, RainbowBattleTeamType.Blue),
                (null, 3, RainbowBattleTeamType.Red),
            ], winner);

        private void TheFinishersShouldBe_(long[] characterIds) =>
            CollectionAssert.AreEqual(characterIds, _finishers.Select(s => s.CharacterId).ToArray());

        private void TheWinnersShouldBe_(long[] characterIds) =>
            CollectionAssert.AreEqual(characterIds, _finishers.Where(s => s.Won).Select(s => s.CharacterId).ToArray());

        private void ThePlayersAreOn_And_(RainbowBattleTeamType red, RainbowBattleTeamType blue)
        {
            _red.Character.RainbowBattleTeam = red;
            _blue.Character.RainbowBattleTeam = blue;
        }

        private void TheBluePlayerIsFrozen() =>
            _blue.Character.RainbowBattleThawsAt = World.Clock.GetCurrentInstant().Plus(Duration.FromSeconds(20));

        private void TheyShouldBeOpponents_(bool expected) =>
            Assert.AreEqual(expected, GameObject.Services.BattleService.BattleService.CanAttack(_red.Character, _blue.Character));

        private void Splitting_Players(int count) =>
            _battles = RainbowBattle.Split(
                Enumerable.Range(1, count).Select(i => ((long)i, (byte)(100 - i), (byte)0)).ToList(), 10, 30);

        private void ThereShouldBe_Battles(int count) => Assert.AreEqual(count, _battles.Count);

        private void BattleSizesShouldBe_(int[] sizes) =>
            CollectionAssert.AreEqual(sizes, _battles.Select(b => b.Count).ToArray());

        private void EachBattleShouldHaveEvenTeams()
        {
            foreach (var battle in _battles)
            {
                Assert.AreEqual(battle.Count(p => p.Team == RainbowBattleTeamType.Red),
                    battle.Count(p => p.Team == RainbowBattleTeamType.Blue));
            }
        }

        private void TheStrongestShouldBeRedAndTheNextTwoBlue() =>
            CollectionAssert.AreEqual(
                new[] { RainbowBattleTeamType.Red, RainbowBattleTeamType.Blue, RainbowBattleTeamType.Blue, RainbowBattleTeamType.Red },
                _battles[0].Take(4).Select(p => p.Team).ToArray());

        private void CrystalsShouldScore()
        {
            Assert.AreEqual(RainbowCrystalSize.Large, RainbowBattle.SizeOf(MonsterRole.LargeRainbowCrystal));
            Assert.AreEqual(3, RainbowBattle.PointsOf(RainbowCrystalSize.Large));
            Assert.AreEqual(RainbowCrystalSize.Medium, RainbowBattle.SizeOf(MonsterRole.MediumRainbowCrystal));
            Assert.AreEqual(2, RainbowBattle.PointsOf(RainbowCrystalSize.Medium));
            Assert.AreEqual(RainbowCrystalSize.Small, RainbowBattle.SizeOf(MonsterRole.SmallRainbowCrystal));
            Assert.AreEqual(1, RainbowBattle.PointsOf(RainbowCrystalSize.Small));
        }

        private void TheEventScriptIsStillLoading()
        {
            World.Freeze<Mock<IScriptedInstanceService>>()
                .Setup(s => s.LoadScriptAsync(It.IsAny<string>()))
                .Returns(new TaskCompletionSource<IInstanceScript?>().Task);
            _service = World.Create<RainbowBattle>();
        }

        private void StartingARainbowBattle() => Assert.IsTrue(_service.TryStart(true));

        private void StartingAnotherShouldBeRefused() => Assert.IsFalse(_service.TryStart(true));

        private Task TheRedPlayerAsksToSignUp() => _service.RegisterAsync(_red);

        private void TheRedPlayerShouldGetNoSearchWindow() => Assert.IsFalse(_red.LastPackets.OfType<BSInfoPacket>().Any());

        [TestMethod]
        public async Task AFailingRunIsCountedAndFreesTheChannel()
        {
            using var failures = new FailureCounter("event_run");
            _failures = failures;
            await new Spec("A run that throws is counted, and the channel can start a Rainbow Battle again")
                .Given(TheEventScriptCannotBeLoaded)
                .WhenAsync(ARunFails)
                .Then(TheFailureShouldBeCounted)
                .AndAsync(AnotherRunCanStartAndEnd)
                .ExecuteAsync();
        }

        private FailureCounter _failures;
        private RainbowBattle _failing;

        private void TheEventScriptCannotBeLoaded()
        {
            World.Freeze<Mock<IScriptedInstanceService>>()
                .Setup(s => s.LoadScriptAsync(It.IsAny<string>()))
                .ThrowsAsync(new InvalidOperationException());
            _failing = World.Create<RainbowBattle>();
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
        private sealed class EmptyBattle : InstanceScript
        {
            public EmptyBattle() => Definition = InstanceDefinitionBuilder.Named(0, "rainbow-battle", "rainbow-battle")
                .ForLevels(70, 99)
                .ForTeams(10, 30)
                .WithRoom(TestWorld.TestMapId, out _)
                .Build();
        }

        private RainbowBattle _scheduled;

        private void TheRedPlayerIsOnAWorldMapAndTheBlueOneInATimeSpace()
        {
            var timeSpace = World.GetBaseMap(TestWorld.ShopMapId);
            timeSpace.MapInstanceType = MapInstanceType.TimeSpaceInstance;
            _blue.Character.MapInstance = timeSpace;
            _red.Character.Level = 90;
            _blue.Character.Level = 90;
            World.Freeze<Mock<IScriptedInstanceService>>()
                .Setup(s => s.LoadScriptAsync(RainbowBattle.Script))
                .ReturnsAsync(new EmptyBattle());
            _scheduled = World.Create<RainbowBattle>();
        }

        [TestMethod]
        public async Task TheCountdownSaysTheBattleIsStartingOnWorldMapsOnly()
        {
            await new Spec("The countdown says 'The Rainbow Battle is starting' in 5 minutes, as a notification and in chat, on world maps only")
                .Given(TheRedPlayerIsOnAWorldMapAndTheBlueOneInATimeSpace)
                .WhenAsync(TheCountdownStarts)
                .Then(TheRedPlayerShouldSee_Then_, TheBattleIsStartingInFiveMinutes(MessageType.Notification), TheBattleIsStartingInFiveMinutes(MessageType.Default))
                .And(TheBluePlayerShouldSeeNoMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSignUpAsksEveryoneAndClosesAfter29Seconds()
        {
            await new Spec("The sign-up opens with a notification and asks players even inside a time-space, then closes 29 s later with esf 0")
                .Given(TheRedPlayerIsOnAWorldMapAndTheBlueOneInATimeSpace)
                .WhenAsync(TheSignUpOpens)
                .Then(TheRedPlayerShouldSee_, new MsgiPacket { Type = MessageType.Notification, Message = Game18NConstString.CanSignUpForTheRainbowBattleNow })
                .And(BothShouldBeAskedToTakePart)
                .AndAsync(After29SecondsBothShouldSeeTheSignUpClose)
                .ExecuteAsync();
        }

        private async Task TheCountdownStarts()
        {
            Assert.IsTrue(_scheduled.TryStart(true));
            await UntilAsync(() => _red.LastPackets.OfType<MsgiPacket>().Count() >= 2);
        }

        private async Task TheSignUpOpens()
        {
            var armed = World.Clock.ArmedTimers;
            Assert.IsTrue(_scheduled.TryStart(false));
            await UntilAsync(() => _blue.LastPackets.OfType<QnamliPacket>().Any());
            await World.Clock.WhenArmedAsync(armed);
        }

        private static MsgiPacket TheBattleIsStartingInFiveMinutes(MessageType type) => new()
        {
            Type = type,
            Message = Game18NConstString.TheRainbowBattleIsStarting,
            ArgumentType = 10,
            Game18NArguments = { (int)Game18NConstString.InMinutes, 5 },
        };

        private void TheRedPlayerShouldSee_(MsgiPacket expected) => TheRedPlayerShouldSeeAll(expected);

        private void TheRedPlayerShouldSee_Then_(MsgiPacket first, MsgiPacket second) => TheRedPlayerShouldSeeAll(first, second);

        private void TheRedPlayerShouldSeeAll(params MsgiPacket[] expected)
        {
            var seen = _red.LastPackets.OfType<MsgiPacket>().ToList();
            Assert.AreEqual(expected.Length, seen.Count);
            for (var i = 0; i < expected.Length; i++)
            {
                PacketAssert.AreEqual(expected[i], seen[i]);
            }
        }

        private void TheBluePlayerShouldSeeNoMessage() => Assert.IsFalse(_blue.LastPackets.OfType<MsgiPacket>().Any());

        private void BothShouldBeAskedToTakePart()
        {
            foreach (var session in new[] { _red, _blue })
            {
                var asked = session.LastPackets.OfType<QnamliPacket>().Single();
                Assert.AreEqual(QnamlType.RainbowBattle, asked.Type);
                Assert.AreEqual(Game18NConstString.WantToTakePartInTheRainbowBattle, asked.Question);
            }
        }

        private async Task After29SecondsBothShouldSeeTheSignUpClose()
        {
            await Task.Delay(50);
            World.Clock.AdvanceSeconds(28);
            await Task.Delay(50);
            Assert.IsFalse(_red.LastPackets.OfType<EsfPacket>().Any());
            World.Clock.AdvanceSeconds(1);
            foreach (var session in new[] { _red, _blue })
            {
                await UntilAsync(() => session.LastPackets.OfType<EsfPacket>().Any());
                PacketAssert.AreEqual(new EsfPacket { Event = EsfEventType.RainbowBattle }, session.LastPackets.OfType<EsfPacket>().Single());
            }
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
