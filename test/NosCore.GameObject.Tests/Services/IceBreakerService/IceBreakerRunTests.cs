//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.PenaltyService;
using NosCore.Data.Enumerations.Interaction;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Algorithm.IceBreakerRewardService;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using IceBreaker = NosCore.GameObject.Services.IceBreakerService.IceBreakerService;

namespace NosCore.GameObject.Tests.Services.IceBreakerService
{
    [TestClass]
    public class IceBreakerRunTests
    {
        private const int FirstBracket = 0;

        private TestWorld World;
        private IceBreaker _service;
        private IIceBreakerRewardService _rewards;
        private Mock<IMapChangeService> _mapChange;
        private ClientSession _winner;
        private ClientSession _loser;
        private ClientSession _veteran;
        private MapInstance _map;
        private readonly Mock<ISessionGroup> _room = new();
        private IInstanceRunHost? _host;
        private ScriptedInstanceRun? _run;

        private sealed class OneRoomIcebreaker : InstanceScript
        {
            public OneRoomIcebreaker() => Definition = InstanceDefinitionBuilder.Named(0, "ice-breaker", "ice-breaker")
                .WithRoom(TestWorld.TestMapId, out _)
                .Build();
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(0);
            _rewards = World.Create<IIceBreakerRewardService>();
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            var scripts = World.Freeze<Mock<IScriptedInstanceService>>();
            var script = new OneRoomIcebreaker();
            scripts.Setup(s => s.LoadScriptAsync(IceBreaker.Script)).ReturnsAsync(script);
            scripts.Setup(s => s.InstantiateAsync(script, MapInstanceType.IceBreakerInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) =>
                {
                    _host = host;
                    _run = World.CreateInstanceRun(
                        host,
                        logic,
                        new Dictionary<int, MapInstance> { [logic.Definition.Rooms[0].Key] = _map });
                    return _run;
                });
            scripts.Setup(s => s.DisposeIfEmptyAsync(It.IsAny<ScriptedInstanceRun>(), null)).ReturnsAsync(true);
            _service = World.Create<IceBreaker>();

            _winner = await World.CreateSessionAsync();
            _loser = await World.CreateSessionAsync();
            _veteran = await World.CreateSessionAsync();
            foreach (var session in new[] { _winner, _loser, _veteran })
            {
                session.Character.MapInstance = _map;
                session.Character.Level = 10;
            }

            // Only the winner and the loser are inside the Icebreaker's room.
            foreach (var session in new[] { _winner, _loser })
            {
                World.SessionRegistry.UpdateCharacter(session.ConnectedChannel.Id, session.Character.CharacterId, _map.MapInstanceId);
            }

            World.SessionRegistry.UpdateCharacter(_veteran.ConnectedChannel.Id, _veteran.Character.CharacterId, Guid.NewGuid());
            _veteran.Character.Level = 50;
            _map.Sessions = _room.Object;
        }

        [TestMethod]
        public async Task TheSignUpOnlyAsksPlayersOfTheBracket()
        {
            await new Spec("The sign-up asks players of the bracket's levels to join for the entry fee, and nobody else")
                .WhenAsync(TheSignUpOpensAsync)
                .Then(TheWinnerShouldBeAskedToPay_, _rewards.GetEntryFee(0))
                .And(TheVeteranShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenPlayerKeepsTheirGoldAndHearsWhy()
        {
            await new Spec("A player who has just fallen cannot join, pays nothing and is told why")
                .Given(TheWinnerHas_Gold, 1000L)
                .AndAsync(TheSignUpOpensAsync)
                .And(TheWinnerFalls)
                .WhenAsync(TheWinnerJoinsAsync)
                .Then(TheWinnerShouldHave_Gold, 1000L)
                .And(TheWinnerShouldBeTold_, Game18NConstString.CannotRegisterIcebreakerAfterDeath)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoiningPaysTheFeeAndEntersTheIcebreaker()
        {
            await new Spec("A player who joins pays the entry fee and is taken into the Icebreaker")
                .Given(TheWinnerHas_Gold, 1000L)
                .AndAsync(TheSignUpOpensAsync)
                .WhenAsync(TheWinnerJoinsAsync)
                .Then(TheWinnerShouldHave_Gold, 1000L - _rewards.GetEntryFee(0))
                .And(TheWinnerShouldHaveEnteredTheIcebreaker_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerTooLateForAnIcebreakerThatHasClosedPaysNothing()
        {
            await new Spec("A player who joins just as the empty Icebreaker is closed keeps their gold and is told it has started")
                .Given(TheWinnerHas_Gold, 1000L)
                .AndAsync(TheSignUpOpensAsync)
                .And(TheEmptyIcebreakerIsClosed)
                .WhenAsync(TheWinnerJoinsAsync)
                .Then(TheWinnerShouldHave_Gold, 1000L)
                .And(TheWinnerShouldBeTold_, Game18NConstString.CanNotJoinStartedIceBreaker)
                .And(TheWinnerShouldHaveEnteredTheIcebreaker_Times, 0)
                .ExecuteAsync();
        }

        private void TheEmptyIcebreakerIsClosed() => Assert.IsTrue(_run.NotNull().TryCloseIfEmpty());

        [TestMethod]
        public async Task EveryoneIsToldTheyGoBackWhenARewardFails()
        {
            await new Spec("Players are told they go back to where they started also when a reward could not be given")
                .Given(RewardsCannotBeGiven)
                .AndAsync(TheSignUpOpensAsync)
                .WhenAsync(TheIcebreakerEndsWithAFailureAsync)
                .Then(TheRoomShouldBeTold_, Game18NConstString.ReturnToStartingPosition)
                .ExecuteAsync();
        }

        private void RewardsCannotBeGiven()
        {
            World.Freeze<Mock<IPenaltyService>>()
                .Setup(p => p.IsRunningAsync(It.IsAny<long>(), It.IsAny<PenaltyType>()))
                .ThrowsAsync(new TimeoutException());
            _service = World.Create<IceBreaker>();
        }

        private Task TheIcebreakerEndsWithAFailureAsync() =>
            Assert.ThrowsExactlyAsync<TimeoutException>(() => TheIcebreakerEnds_Async(EndStateType.Success));

        [TestMethod]
        public async Task APlayerShortOfTheFeeStaysOut()
        {
            await new Spec("A player who cannot pay the entry fee is told so and stays out")
                .Given(TheWinnerHas_Gold, _rewards.GetEntryFee(0) - 1)
                .AndAsync(TheSignUpOpensAsync)
                .WhenAsync(TheWinnerJoinsAsync)
                .Then(TheWinnerShouldHave_Gold, _rewards.GetEntryFee(0) - 1)
                .And(TheWinnerShouldBeTold_, Game18NConstString.NotEnoughGold)
                .And(TheWinnerShouldHaveEnteredTheIcebreaker_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastPlayerStandingIsRewarded()
        {
            await new Spec("When the Icebreaker ends, the player still standing gets gold, reputation and full dignity, and the frozen one nothing")
                .GivenAsync(TheSignUpOpensAsync)
                .And(TheWinnerHasLostDignity)
                .AndAsync(TheLoserIsFrozenAsync)
                .WhenAsync(TheIcebreakerEnds_Async, EndStateType.Success)
                .Then(TheWinnerShouldHave_Gold, (long)_rewards.GetGold(FirstBracket))
                .And(TheWinnerShouldHaveFullDignity)
                .And(TheWinnerShouldBeTold_, Game18NConstString.EarnedReputationAndReward)
                .And(TheRoomShouldBeTold_, Game18NConstString.IceBreakerOver)
                .And(TheLoserShouldHave_Gold, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWinWithReputationBlockedStillShowsTheDignityBarAndTheNewIcon()
        {
            await World.Create<IPenaltyService>().GiveAsync(_winner.Account.AccountId, PenaltyType.BlockRep,
                World.Clock.GetCurrentInstant() + Duration.FromMinutes(10), "", "Moderator");
            _winner.Character.Ladders = new LadderCatalog(ClientLadders.ReputationLevels(), ClientLadders.DignityLevels(80));
            _winner.Character.Dignity = -100;
            _winner.Character.Reputation = 5_000;
            await TheSignUpOpensAsync();
            await TheLoserIsFrozenAsync();

            await TheIcebreakerEnds_Async(EndStateType.Success);

            Assert.AreEqual(5_000, _winner.Character.Reputation);
            Assert.AreEqual(80, _winner.LastPackets.OfType<FdPacket>().Single().Dignity);
            var shown = Broadcast().OfType<InPacket>().Single(p => p.VisualId == _winner.Character.CharacterId);
            Assert.AreEqual((short)ReputationType.RedExperienced, shown.InCharacterSubPacket.NotNull().ReputIco);
        }

        [TestMethod]
        public async Task AWinnerAlreadyLeavingGetsNoPartOfTheReward()
        {
            await new Spec("A winner whose connection is already closing as the Icebreaker ends gets none of the reward rather than half of it")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(TheWinnerIsLeavingAsync)
                .WhenAsync(TheIcebreakerEnds_Async, EndStateType.Success)
                .Then(TheWinnerShouldHave_Gold, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerOutsideTheBracketStaysOut()
        {
            await new Spec("A player whose level is outside the bracket is not let in, and pays nothing")
                .Given(TheVeteranHas_Gold, 1000L)
                .AndAsync(TheSignUpOpensAsync)
                .WhenAsync(TheVeteranJoinsAsync)
                .Then(TheVeteranShouldHave_Gold, 1000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyIsRewardedWhenEveryoneIsFrozen()
        {
            await new Spec("When everyone is frozen at the end, nobody is rewarded")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(TheLoserIsFrozenAsync)
                .AndAsync(TheWinnerIsFrozenAsync)
                .WhenAsync(TheIcebreakerEnds_Async, EndStateType.Success)
                .Then(TheRoomShouldBeTold_, Game18NConstString.EverybodyIsFrozen)
                .And(TheWinnerShouldHave_Gold, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnIcebreakerThatDoesNotFinishRewardsNobody()
        {
            await new Spec("An Icebreaker that ends without finishing only sends everyone back")
                .GivenAsync(TheSignUpOpensAsync)
                .WhenAsync(TheIcebreakerEnds_Async, EndStateType.Timeout)
                .Then(TheWinnerShouldHave_Gold, 0L)
                .And(TheRoomShouldBeTold_, Game18NConstString.ReturnToStartingPosition)
                .And(TheRoomShouldNotBeTold_, Game18NConstString.IceBreakerOver)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FrozenPlayersShimmerEveryTick()
        {
            await new Spec("Every tick shows the frozen effect on each frozen player")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(TheLoserIsFrozenAsync)
                .WhenAsync(TheIcebreakerTicksAsync)
                .Then(TheFrozenEffectShouldShowOn_Only, _loser)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFrozenPlayerIsShownStandingUpOnceTheirFallIsOver()
        {
            await new Spec("The room sees a frozen player stand up once, after the fall has played")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(TheLoserIsFrozenAsync)
                .WhenAsync(TheIcebreakerTicksAsync)
                .Then(TheLoserShouldStandUp_Times, 0)
                .WhenAsync(_SecondsPassAsync, 2)
                .Then(TheLoserShouldStandUp_Times, 1)
                .WhenAsync(_SecondsPassAsync, 2)
                .Then(TheLoserShouldStandUp_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GoingBackThawsTheFrozenPlayer()
        {
            await new Spec("A frozen player sent back can move and attack again")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(TheLoserIsFrozenAsync)
                .WhenAsync(TheLoserIsSentBackAsync)
                .Then(TheLoserShouldBeFreeToMove)
                .And(TheLoserShouldHaveBeenSentBack)
                .ExecuteAsync();
        }

        private async Task TheSignUpOpensAsync()
        {
            Assert.IsTrue(_service.TryStart(false));
            for (var i = 0; i < 300 && !_winner.LastPackets.OfType<QnamliPacket>().Any(); i++)
            {
                await Task.Delay(10);
            }

            Assert.IsNotNull(_host);
            Assert.IsNotNull(_run);
        }

        private void TheWinnerHas_Gold(long gold) => _winner.Character.Gold = gold;

        private Task TheWinnerIsLeavingAsync() => _winner.Departure.StartAsync(TimeSpan.FromSeconds(5));

        private void TheVeteranHas_Gold(long gold) => _veteran.Character.Gold = gold;

        private Task TheVeteranJoinsAsync() => _service.JoinAsync(_veteran);

        private void TheVeteranShouldHave_Gold(long gold) => Assert.AreEqual(gold, _veteran.Character.Gold);

        private void TheWinnerHasLostDignity() => _winner.Character.Dignity = -50;

        private void TheWinnerFalls() => _winner.Character.IsAlive = false;

        private Task TheWinnerJoinsAsync() => _service.JoinAsync(_winner);

        private Task TheLoserIsFrozenAsync() => _run.NotNull().PlayerDownAsync(_loser.Character);

        private Task TheWinnerIsFrozenAsync() => _run.NotNull().PlayerDownAsync(_winner.Character);

        private Task TheIcebreakerEnds_Async(EndStateType state) => _host.NotNull().EndedAsync(_run.NotNull(), state);

        private Task TheIcebreakerTicksAsync()
        {
            _room.Invocations.Clear();
            return _host.NotNull().TickAsync(_run.NotNull());
        }

        private Task _SecondsPassAsync(int seconds)
        {
            World.Clock.AdvanceSeconds(seconds);
            return TheIcebreakerTicksAsync();
        }

        private async Task TheLoserIsSentBackAsync()
        {
            await _service.FreezeAsync(_loser.Character);
            await _host.NotNull().ReturnAsync(_loser);
        }

        private void TheWinnerShouldBeAskedToPay_(long fee)
        {
            var question = _winner.LastPackets.OfType<QnamliPacket>().Single();
            Assert.AreEqual(QnamlType.IceBreaker, question.Type);
            Assert.AreEqual(Game18NConstString.AskJoinIcebreaker, question.Question);
            Assert.AreEqual(fee.ToString(), question.Game18NArguments[0]?.ToString());
        }

        private void TheVeteranShouldNotBeAsked() =>
            Assert.IsFalse(_veteran.LastPackets.OfType<QnamliPacket>().Any());

        private void TheWinnerShouldHave_Gold(long gold) => Assert.AreEqual(gold, _winner.Character.Gold);

        private void TheLoserShouldHave_Gold(long gold) => Assert.AreEqual(gold, _loser.Character.Gold);

        private void TheWinnerShouldHaveFullDignity() => Assert.IsTrue(_winner.LastPackets.OfType<FdPacket>().Any(p => p.Dignity == 100));

        private void TheWinnerShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_winner.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheRoomShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(Broadcast().OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheRoomShouldNotBeTold_(Game18NConstString message) =>
            Assert.IsFalse(Broadcast().OfType<MsgiPacket>().Any(p => p.Message == message));

        private IEnumerable<IPacket> Broadcast() =>
            _room.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        private void TheWinnerShouldHaveEnteredTheIcebreaker_Times(int times) =>
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(_winner, _map.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()),
                Times.Exactly(times));

        private void TheFrozenEffectShouldShowOn_Only(ClientSession frozen)
        {
            var effects = Broadcast().OfType<EffectPacket>().Where(e => e.Id == IceBreaker.FrozenEffect).ToList();
            Assert.AreEqual(1, effects.Count);
            Assert.AreEqual(frozen.Character.CharacterId, effects[0].VisualEntityId);
        }

        private void TheLoserShouldStandUp_Times(int times) =>
            Assert.AreEqual(times, Broadcast().OfType<RevivePacket>().Count(p => p.VisualId == _loser.Character.CharacterId));

        private void TheLoserShouldBeFreeToMove()
        {
            Assert.IsFalse(_loser.Character.NoMove);
            Assert.IsFalse(_loser.Character.NoAttack);
        }

        private void TheLoserShouldHaveBeenSentBack()
        {
            short mapId = _loser.Character.MapId;
            short mapX = _loser.Character.MapX;
            short mapY = _loser.Character.MapY;
            _mapChange.Verify(m => m.ChangeMapAsync(_loser, mapId, mapX, mapY), Times.Once);
        }
    }
}
