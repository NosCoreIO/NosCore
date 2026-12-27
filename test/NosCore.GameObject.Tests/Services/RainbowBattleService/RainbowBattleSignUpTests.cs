//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.GameObject.Services.RainbowBattleService;
using RainbowBattle = NosCore.GameObject.Services.RainbowBattleService.RainbowBattleService;

namespace NosCore.GameObject.Tests.Services.RainbowBattleService
{
    [TestClass]
    public class RainbowBattleSignUpTests
    {
        private const byte LevelMinimum = 30;

        private TestWorld World;
        private RainbowBattle _service;
        private ClientSession _player;
        private ClientSession _novice;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            var script = new Mock<IInstanceScript>();
            script.SetupGet(s => s.Definition).Returns(new ScriptedInstanceDefinition
            {
                LevelMinimum = LevelMinimum,
                TeamSizeMinimum = 10,
                TeamSizeMaximum = 30,
            });
            World.Freeze<Mock<IScriptedInstanceService>>()
                .Setup(s => s.LoadScriptAsync(RainbowBattle.Script))
                .ReturnsAsync(script.Object);
            World.UseReal<IRainbowBattleRunHostProvider, RainbowBattleRunHostProvider>();
            _service = World.Create<RainbowBattle>();
            _player = await World.CreateSessionAsync();
            _novice = await World.CreateSessionAsync();
            var map = World.GetBaseMap(0);
            foreach (var session in new[] { _player, _novice })
            {
                session.Character.MapInstance = map;
            }

            _player.Character.Level = 50;
            _novice.Character.Level = LevelMinimum - 1;
        }

        [TestMethod]
        public async Task PlayersOfTheRightLevelAreInvited()
        {
            await new Spec("Opening the sign-up asks every player of the right level whether they want to take part")
                .WhenAsync(TheSignUpOpensAsync)
                .Then(ThePlayerShouldBeInvited)
                .And(TheNoviceShouldNotBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SigningUpOpensTheWaitingWindow()
        {
            await new Spec("A player who signs up sees how long is left before the battle")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(ClockAdvances_Seconds, 10)
                .WhenAsync(ThePlayerSignsUpAsync)
                .Then(ThePlayerShouldSeeTheWaitingWindow_, new BSInfoPacket
                {
                    Mode = BsInfoMode.Open,
                    Title = BscPacketType.RainbowBattle,
                    Time = 19,
                    Text = BsInfoText.WaitForEntry,
                })
                .And(ThePlayerShouldBeTold_, Game18NConstString.SignedToRainbowBattle)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SigningUpTwiceOpensOneWindow()
        {
            await new Spec("Signing up a second time does nothing more")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(ThePlayerSignsUpAsync)
                .WhenAsync(ThePlayerSignsUpAsync)
                .Then(ThePlayerShouldHaveSeen_WaitingWindows, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayersUnderTheLevelCannotSignUp()
        {
            await new Spec("A player under the battle's level is told the level needed")
                .GivenAsync(TheSignUpOpensAsync)
                .WhenAsync(TheNoviceSignsUpAsync)
                .Then(TheNoviceShouldBeToldTheLevelNeeded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CancellingClosesTheWaitingWindow()
        {
            await new Spec("A player who cancels their sign-up sees the waiting window close")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(ThePlayerSignsUpAsync)
                .WhenAsync(ThePlayerCancelsAsync)
                .Then(ThePlayerShouldSeeTheWaitingWindow_, new BSInfoPacket
                {
                    Mode = BsInfoMode.Close,
                    Title = BscPacketType.RainbowBattle,
                    Time = 0,
                    Text = BsInfoText.WaitForEntry,
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TooFewPlayersStartNoBattle()
        {
            await new Spec("When the countdown ends with too few players, those signed up are told nobody is ready")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(ThePlayerSignsUpAsync)
                .WhenAsync(TheCountdownEndsAsync)
                .Then(ThePlayerShouldBeTold_, Game18NConstString.NobodyReadyRainbowBattle)
                .And(TheWaitingWindowShouldHaveClosed)
                .And(TheChannelCanStartAnotherBattle)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWhoLeavesAsTheTeamsAreMadeDoesNotStopTheBattle()
        {
            await new Spec("A player who leaves the game while the teams are made does not keep the others from hearing what comes of it")
                .Given(TheNoviceHasReachedTheLevel)
                .AndAsync(TheSignUpOpensAsync)
                .AndAsync(ThePlayerSignsUpAsync)
                .AndAsync(TheNoviceSignsUpAsync)
                .And(TheNoviceLeavesAsTheWaitingWindowsClose)
                .WhenAsync(TheCountdownEndsAsync)
                .Then(ThePlayerShouldBeTold_, Game18NConstString.NobodyReadyRainbowBattle)
                .ExecuteAsync();
        }

        private void TheNoviceHasReachedTheLevel() => _novice.Character.Level = LevelMinimum;

        private void TheNoviceLeavesAsTheWaitingWindowsClose()
        {
            foreach (var session in new[] { _player, _novice })
            {
                Mock.Get(session.ConnectedChannel).Setup(c => c.SendAsync(It.IsAny<ReadOnlyMemory<byte>>())).Returns(() =>
                {
                    if (session.LastPackets.Last() is BSInfoPacket { Mode: BsInfoMode.Close })
                    {
                        _novice.ClearPlayerEntity();
                    }

                    return default;
                });
            }
        }

        private async Task TheSignUpOpensAsync()
        {
            Assert.IsTrue(_service.TryStart(false));
            for (var i = 0; i < 200 && !Invited(_player); i++)
            {
                await Task.Delay(10);
            }

            Assert.IsTrue(Invited(_player));
        }

        private async Task ClockAdvances_Seconds(int seconds)
        {
            World.Clock.AdvanceSeconds(seconds);
            await Task.Delay(50);
        }

        private async Task TheCountdownEndsAsync()
        {
            for (var i = 0; i < 200 && _service.IsRunning; i++)
            {
                World.Clock.AdvanceSeconds(30);
                await Task.Delay(10);
            }

            Assert.IsFalse(_service.IsRunning);
        }

        private static bool Invited(ClientSession session) =>
            session.LastPackets.OfType<QnamliPacket>().Any(p => p.Type == QnamlType.RainbowBattle);

        private Task ThePlayerSignsUpAsync() => _service.RegisterAsync(_player);

        private Task TheNoviceSignsUpAsync() => _service.RegisterAsync(_novice);

        private Task ThePlayerCancelsAsync() => _service.CancelAsync(_player);

        private void ThePlayerShouldBeInvited()
        {
            var question = _player.LastPackets.OfType<QnamliPacket>().Single();
            Assert.AreEqual(Game18NConstString.WantToTakePartInTheRainbowBattle, question.Question);
        }

        private void TheNoviceShouldNotBeInvited() => Assert.IsFalse(Invited(_novice));

        private void ThePlayerShouldSeeTheWaitingWindow_(BSInfoPacket expected) =>
            PacketAssert.AreEqual(expected, _player.LastPackets.OfType<BSInfoPacket>().Last());

        private void ThePlayerShouldHaveSeen_WaitingWindows(int count) =>
            Assert.AreEqual(count, _player.LastPackets.OfType<BSInfoPacket>().Count(p => p.Mode == BsInfoMode.Open));

        private void ThePlayerShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_player.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheNoviceShouldBeToldTheLevelNeeded()
        {
            var told = _novice.LastPackets.OfType<MsgiPacket>().Single(p => p.Message == Game18NConstString.TooLowLevelToEntry);
            Assert.AreEqual(LevelMinimum.ToString(), told.Game18NArguments[0]?.ToString());
            Assert.IsFalse(_novice.LastPackets.OfType<BSInfoPacket>().Any());
        }

        private void TheWaitingWindowShouldHaveClosed() =>
            Assert.AreEqual(BsInfoMode.Close, _player.LastPackets.OfType<BSInfoPacket>().Last().Mode);

        private void TheChannelCanStartAnotherBattle() => Assert.IsTrue(_service.TryStart(false));
    }
}
