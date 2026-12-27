//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.Data.WebApi;
using NosCore.GameObject.Services.BlackListService;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class TimeSpacePartyJoinTests
    {
        private const short TimeSpaceId = 16;
        private const short SeedOfPower = 1012;

        private TestWorld World;
        private ClientSession _leader;
        private ClientSession _member;
        private ClientSession _third;
        private GameObject.Services.ScriptedInstanceService.ScriptedInstance _entrance;
        private Mock<IScriptedInstanceService> _scripted;
        private Mock<IMapChangeService> _mapChange;
        private MapInstance _firstRoom;
        private ScriptedInstanceRun _run;

        private sealed class Script : InstanceScript
        {
            public Script(short id, byte maximum = 0) => Definition = InstanceDefinitionBuilder.Named(id, "timespace", "timespace")
                .WithRoom(2004, out _).WithRoom(2004, out _).StartingAt(10, 8).Requiring(SeedOfPower, 2).ForTeams(0, maximum).Build();
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _leader = await World.CreateSessionAsync();
            _member = await World.CreateSessionAsync();
            _entrance = Entrance(TimeSpaceId);
            _scripted = World.Freeze<Mock<IScriptedInstanceService>>();
            var blacklist = World.Freeze<Mock<IBlacklistCacheService>>();
            blacklist.Setup(b => b.GetBlacklistedAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>());
            _scripted.Setup(s => s.LoadAsync(It.IsAny<GameObject.Services.ScriptedInstanceService.ScriptedInstance>())).ReturnsAsync(true);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _firstRoom = Room();
        }

        private static GameObject.Services.ScriptedInstanceService.ScriptedInstance Entrance(short id) =>
            new() { ScriptedInstanceId = id, Logic = new Script(id), LevelMinimum = 1 };

        private MapInstance Room() =>
            World.CreateTimeSpaceRoom();

        [TestMethod]
        public async Task TheStoneAsksToJoinAPartyMemberInsideAsync()
        {
            await new Spec("A party member inside this time-space makes the stone ask whether to join them")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberIsInTheLeadersParty)
                .WhenAsync(TheMemberOpensTheStone)
                .Then(TheMemberShouldBeAskedToJoinTheLeader)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SayingNoOpensTheUsualWindowAsync()
        {
            await new Spec("Answering no to the join question opens the time-space window")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberIsInTheLeadersParty)
                .WhenAsync(TheMemberDeclinesToJoin)
                .Then(TheMemberShouldSeeTheWindow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherTimeSpaceDoesNotAskAsync()
        {
            await new Spec("A party member in another time-space does not make this stone ask")
                .Given(TheLeaderIsInARunOf_, (short)(TimeSpaceId + 1))
                .And(TheMemberIsInTheLeadersParty)
                .WhenAsync(TheMemberOpensTheStone)
                .Then(TheMemberShouldSeeTheWindow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneOutsideThePartyDoesNotAskAsync()
        {
            await new Spec("A player outside the party who is inside the time-space does not make the stone ask")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .WhenAsync(TheMemberOpensTheStone)
                .Then(TheMemberShouldSeeTheWindow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoiningPaysTheSeedsAndLandsInTheFirstRoomAsync()
        {
            await new Spec("Joining spends the member's own seeds, says so, and puts them in the run's first room")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberIsInTheLeadersParty)
                .And(TheMemberCarries_Seeds, 3)
                .WhenAsync(TheMemberJoins)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 1)
                .And(TheMemberShouldCarry_Seeds, 1)
                .And(TheMemberShouldBeToldTwoSeedsWereUsed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheAnswerCountsWhicheverMemberInsideItNamesAsync()
        {
            await new Spec("With two party members inside, a yes naming either of them joins the run they are in")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberIsInTheLeadersParty)
                .AndAsync(AThirdPartyMemberIsInsideToo)
                .And(TheMemberCarries_Seeds, 4)
                .WhenAsync(TheMemberJoins)
                .AndAsync(TheMemberJoinsNamingTheThird)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoiningWithoutTheSeedsIsRefusedAsync()
        {
            await new Spec("Without the seeds the member is told what is missing and stays where they are")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberIsInTheLeadersParty)
                .And(TheMemberCarries_Seeds, 1)
                .WhenAsync(TheMemberJoins)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheMemberShouldCarry_Seeds, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoiningWhileTradingIsRefusedAsync()
        {
            await new Spec("A join answer from a member who has started a trade since moves nobody and costs nothing")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberIsInTheLeadersParty)
                .And(TheMemberCarries_Seeds, 2)
                .AndAsync(TheMemberIsTrading)
                .WhenAsync(TheMemberJoins)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheMemberShouldCarry_Seeds, 2)
                .ExecuteAsync();
        }

        private async Task TheMemberIsTrading() =>
            Assert.IsTrue(PlayerOccupation.TryStartTrade(_member.Character, (await World.CreateSessionAsync()).Character));

        [TestMethod]
        public async Task JoiningAfterLeavingThePartyIsRefusedAsync()
        {
            await new Spec("A join answer naming a player who is not in the party moves nobody")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberCarries_Seeds, 2)
                .WhenAsync(TheMemberJoins)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheMemberShouldCarry_Seeds, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStartedRunDoesNotAskAsync()
        {
            await new Spec("Once the party member has started their run, the stone opens its window instead of asking")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberIsInTheLeadersParty)
                .AndAsync(TheLeaderStartsTheRun)
                .WhenAsync(TheMemberOpensTheStone)
                .Then(TheMemberShouldSeeTheWindow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoiningAStartedRunIsRefusedAsync()
        {
            await new Spec("A join answer that arrives after the run started is refused and costs nothing")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberIsInTheLeadersParty)
                .And(TheMemberCarries_Seeds, 2)
                .AndAsync(TheLeaderStartsTheRun)
                .WhenAsync(TheMemberJoins)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheMemberShouldCarry_Seeds, 2)
                .And(TheMemberShouldBeToldTheMissionHasStarted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInvitedPlayerIsAskedAndJoinsAsync()
        {
            await new Spec("A player outside the party who is invited into the run is asked, and saying yes takes them into the first room")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberCarries_Seeds, 2)
                .WhenAsync(TheLeaderInvites_, "")
                .AndAsync(TheMemberAnswersTheInvite_, true)
                .Then(TheMemberShouldBeAskedToAccompanyTheLeader)
                .And(TheLeaderShouldBeTold_, Game18NConstString.CompanyRequested)
                .And(TheMemberShouldBeMovedToTheFirstRoom_Times, 1)
                .And(TheMemberShouldCarry_Seeds, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SayingNoToTheInviteTellsTheInviterAsync()
        {
            await new Spec("Saying no to the invite moves nobody and tells the inviter")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .WhenAsync(TheLeaderInvites_, "")
                .AndAsync(TheMemberAnswersTheInvite_, false)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheLeaderShouldBeToldTheMemberDeclined)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAnswerWithoutAnInviteIsNotTakenAsync()
        {
            await new Spec("A yes from a player who was not invited moves nobody")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberCarries_Seeds, 2)
                .WhenAsync(TheMemberAnswersTheInvite_, true)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheAnswerShouldBeTaken_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcceptingAfterTheRunStartedIsRefusedAsync()
        {
            await new Spec("Accepting the invite after the run started is refused")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberCarries_Seeds, 2)
                .WhenAsync(TheLeaderInvites_, "")
                .AndAsync(TheLeaderStartsTheRun)
                .AndAsync(TheMemberAnswersTheInvite_, true)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheMemberShouldBeToldTheMissionHasStarted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingFromAStartedRunIsRefusedAsync()
        {
            await new Spec("A started run cannot be joined, so inviting from it is refused")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .AndAsync(TheLeaderStartsTheRun)
                .WhenAsync(TheLeaderInvites_, "")
                .Then(TheLeaderShouldBeTold_, Game18NConstString.CannotRequestAccompanyStartedMission)
                .And(TheMemberShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingIntoAFullRunIsRefusedAsync()
        {
            await new Spec("A run that already holds as many players as it takes cannot invite one more")
                .Given(TheLeaderIsInARunOf_For_Players, TimeSpaceId, (byte)2)
                .AndAsync(ASecondPlayerIsInside)
                .WhenAsync(TheLeaderInvites_, "")
                .Then(TheLeaderShouldBeTold_, Game18NConstString.TimeSpaceAlreadyFull)
                .And(TheMemberShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingFromTheOpenWorldIsRefusedAsync()
        {
            await new Spec("Inviting without being in a time-space is refused")
                .WhenAsync(TheLeaderInvites_, "")
                .Then(TheLeaderShouldBeTold_, Game18NConstString.MissionDisappearedAccompanyImpossible)
                .And(TheMemberShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingSomeoneOfflineIsRefusedAsync()
        {
            await new Spec("Inviting a name nobody online has says so")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .WhenAsync(TheLeaderInvites_, "Nobody")
                .Then(TheLeaderShouldReadThatNobodyIsOnline)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoiningAtAnotherLevelIsRefusedAsync()
        {
            await new Spec("A member below the time-space's level is told so, stays where they are and keeps the seeds")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberIsInTheLeadersParty)
                .And(TheMemberCarries_Seeds, 2)
                .And(TheTimeSpaceAsksForLevel_, (byte)99)
                .WhenAsync(TheMemberJoins)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheMemberShouldCarry_Seeds, 2)
                .And(TheMemberShouldBeTold_, Game18NConstString.LevelDoesNotMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringAtAnotherLevelIsRefusedAsync()
        {
            await new Spec("A player below the time-space's level is told so and keeps the seeds")
                .Given(TheMemberCarries_Seeds, 2)
                .And(TheTimeSpaceAsksForLevel_, (byte)99)
                .WhenAsync(TheMemberEnters)
                .Then(TheMemberShouldCarry_Seeds, 2)
                .And(TheMemberShouldBeTold_, Game18NConstString.LevelDoesNotMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoiningAFullRunIsRefusedAsync()
        {
            await new Spec("A run that filled up before the member answered takes nobody else in")
                .Given(TheLeaderIsInARunOf_For_Players, TimeSpaceId, (byte)2)
                .And(TheMemberIsInTheLeadersParty)
                .And(TheMemberCarries_Seeds, 2)
                .And(TheTimeSpaceTakes_Players, (byte)2)
                .AndAsync(ASecondPlayerIsInside)
                .WhenAsync(TheMemberJoins)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheMemberShouldCarry_Seeds, 2)
                .And(TheMemberShouldBeTold_, Game18NConstString.TimeSpaceAlreadyFull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingIntoATimeSpaceForOneIsRefusedAsync()
        {
            await new Spec("Nobody can be invited into a time-space that is completed alone")
                .Given(TheLeaderIsInARunOf_For_Players, TimeSpaceId, (byte)1)
                .WhenAsync(TheLeaderInvites_, "")
                .Then(TheLeaderShouldBeTold_, Game18NConstString.CompleteByYourself)
                .And(TheMemberShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingABusyPlayerIsRefusedAsync()
        {
            await new Spec("A player who is inside another time-space cannot be invited")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberIsInsideAnotherTimeSpace)
                .WhenAsync(TheLeaderInvites_, "")
                .Then(TheLeaderShouldReadInAWindow_, Game18NConstString.PlayerCanNotBeInvited)
                .And(TheMemberShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingSomeoneBlockedIsRefusedAsync()
        {
            await new Spec("A player who has blocked the inviter is not asked")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberHasBlockedTheLeader)
                .WhenAsync(TheLeaderInvites_, "")
                .Then(TheLeaderShouldReadInAWindow_, Game18NConstString.AlreadyBlacklisted)
                .And(TheMemberShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcceptingInTheMiddleOfAFightIsRefusedAsync()
        {
            await new Spec("Accepting the invite while fighting is refused and costs nothing")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .And(TheMemberCarries_Seeds, 2)
                .WhenAsync(TheLeaderInvites_, "")
                .And(TheMemberIsFighting)
                .AndAsync(TheMemberAnswersTheInvite_, true)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheMemberShouldCarry_Seeds, 2)
                .And(TheMemberShouldBeTold_, Game18NConstString.CantEnterInCombat)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcceptingAfterTheRunIsGoneIsRefusedAsync()
        {
            await new Spec("Accepting the invite into a run that no longer exists is refused")
                .Given(TheLeaderIsInARunOf_, TimeSpaceId)
                .WhenAsync(TheLeaderInvites_, "")
                .And(TheRunIsGone)
                .AndAsync(TheMemberAnswersTheInvite_, true)
                .Then(TheMemberShouldBeMovedToTheFirstRoom_Times, 0)
                .And(TheMemberShouldBeTold_, Game18NConstString.MissionDisappearedAccompanyImpossible)
                .ExecuteAsync();
        }

        private void TheTimeSpaceAsksForLevel_(byte level) => _entrance.LevelMinimum = level;

        private void TheTimeSpaceTakes_Players(byte maximum) => _entrance.Logic = new Script(TimeSpaceId, maximum);

        private Task TheMemberEnters() => World.Create<TimeSpaceEntryService>().EnterAsync(_member, _entrance);

        private void TheMemberIsInsideAnotherTimeSpace() => _member.Character.MapInstance = World.CreateTimeSpaceRoom();

        private void TheMemberIsFighting() => _member.Character.LastAttack = World.Clock.GetCurrentInstant();

        private void TheRunIsGone() => _scripted.Setup(s => s.GetRun(_firstRoom.MapInstanceId)).Returns((ScriptedInstanceRun?)null);

        private void TheMemberHasBlockedTheLeader()
        {
            var memberId = _member.Character.CharacterId;
            World.Freeze<Mock<IBlacklistCacheService>>().Setup(b => b.GetBlacklistedAsync(memberId))
                .ReturnsAsync(new List<CharacterRelationStatus> { new() { CharacterId = _leader.Character.CharacterId } });
        }

        private void TheMemberShouldBeTold_(Game18NConstString message) =>
            PacketAssert.AreEqual(_member.Character.GenerateSayi(SayColorType.Yellow, message), _member.LastPackets.OfType<SayiPacket>().Single());

        private void TheLeaderShouldReadInAWindow_(Game18NConstString message) =>
            Assert.AreEqual(message, _leader.LastPackets.OfType<InfoiPacket>().Single().Message);

        private bool _answerTaken;

        private Task TheLeaderInvites_(string name) =>
            World.Create<TimeSpaceEntryService>().InviteAsync(_leader, name.Length == 0 ? _member.Character.Name : name);

        private async Task TheMemberAnswersTheInvite_(bool yes) =>
            _answerTaken = await World.Create<TimeSpaceEntryService>().AnswerInviteAsync(_member, _leader.Character.CharacterId, yes);

        private void TheAnswerShouldBeTaken_(bool taken) => Assert.AreEqual(taken, _answerTaken);

        private void TheMemberShouldNotBeAsked() => Assert.IsFalse(_member.LastPackets.OfType<Dlgi2Packet>().Any());

        private void TheMemberShouldBeAskedToAccompanyTheLeader() =>
            PacketAssert.AreEqual(new Dlgi2Packet
            {
                YesPacket = new WreqPacket { Value = WreqPacketType.TeamTimeSpaceEntry, Param = _leader.Character.CharacterId },
                NoPacket = new WreqPacket { Value = WreqPacketType.DailyTeamTimeSpaceEntry, Param = _leader.Character.CharacterId },
                Question = Game18NConstString.AcceptRequestAccompany,
                ArgumentType = 1,
                Game18NArguments = { _leader.Character.Name }
            }, _member.LastPackets.OfType<Dlgi2Packet>().Single());

        private void TheLeaderShouldBeTold_(Game18NConstString message) =>
            PacketAssert.AreEqual(_leader.Character.GenerateSayi(SayColorType.Yellow, message),
                _leader.LastPackets.OfType<SayiPacket>().Single(p => p.Message == message));

        private void TheLeaderShouldBeToldTheMemberDeclined() =>
            PacketAssert.AreEqual(_leader.Character.GenerateSayi2(SayColorType.Yellow, Game18NConstString.DeclinedAccompanied, 1, _member.Character.Name),
                _leader.LastPackets.OfType<Sayi2Packet>().Single());

        private void TheLeaderShouldReadThatNobodyIsOnline() =>
            Assert.AreEqual(Game18NConstString.PlayerIsNotLoggedIn, _leader.LastPackets.OfType<InfoiPacket>().Single().Message);

        private async Task TheLeaderStartsTheRun()
        {
            await _run.StartAsync();
            Assert.IsTrue(await _run.ConfirmStartAsync(_leader, () => Task.CompletedTask));
        }

        private void TheMemberShouldBeToldTheMissionHasStarted() =>
            PacketAssert.AreEqual(_member.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.MissionAlreadyStarted2),
                _member.LastPackets.OfType<SayiPacket>().Single());

        private async Task ASecondPlayerIsInside()
        {
            var other = await World.CreateSessionAsync();
            World.SessionRegistry.UpdateCharacter(other.Channel?.Id ?? string.Empty, other.Character.CharacterId, _firstRoom.MapInstanceId);
        }

        private async Task AThirdPartyMemberIsInsideToo()
        {
            _third = await World.CreateSessionAsync();
            _third.Character.JoinGroup(_leader.Character.Group);
            _third.Character.MapInstance = _firstRoom;
            World.SessionRegistry.UpdateCharacter(_third.Channel?.Id ?? string.Empty, _third.Character.CharacterId, _firstRoom.MapInstanceId);
        }

        private Task TheMemberJoinsNamingTheThird() =>
            World.Create<TimeSpaceEntryService>().JoinAsync(_member, _entrance, _third.Character.VisualId);

        private void TheLeaderIsInARunOf_(short timeSpaceId) => TheLeaderIsInARunOf_For_Players(timeSpaceId, 0);

        private void TheLeaderIsInARunOf_For_Players(short timeSpaceId, byte maximum)
        {
            var script = new Script(timeSpaceId, maximum);
            var entrance = new GameObject.Services.ScriptedInstanceService.ScriptedInstance { ScriptedInstanceId = timeSpaceId, Logic = script, LevelMinimum = 1 };
            _run = World.CreateInstanceRun(
                World.CreateTimeSpaceRunHost(entrance),
                script,
                new Dictionary<int, MapInstance> { [1] = _firstRoom, [2] = Room() });
            _leader.Character.MapInstance = _firstRoom;
            World.SessionRegistry.UpdateCharacter(_leader.Channel?.Id ?? string.Empty, _leader.Character.CharacterId, _firstRoom.MapInstanceId);
            _scripted.Setup(s => s.GetRun(_firstRoom.MapInstanceId)).Returns(_run);
        }

        private void TheMemberIsInTheLeadersParty()
        {
            var party = new Group(GroupType.Group, World.SessionGroupFactory);
            _leader.Character.JoinGroup(party);
            _member.Character.JoinGroup(party);
        }

        private void TheMemberCarries_Seeds(int amount) =>
            World.InventoryService.AddItemToPocket(_member.Character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(SeedOfPower, (short)amount), _member.Character.CharacterId));

        private Task TheMemberOpensTheStone() => World.Create<TimeSpaceEntryService>().ShowAsync(_member, _entrance);

        private Task TheMemberDeclinesToJoin() =>
            World.Create<TimeSpaceEntryService>().ShowAsync(_member, _entrance, offerToJoin: false);

        private Task TheMemberJoins() =>
            World.Create<TimeSpaceEntryService>().JoinAsync(_member, _entrance, _leader.Character.VisualId);

        private void TheMemberShouldBeAskedToJoinTheLeader() =>
            PacketAssert.AreEqual(new DlgiPacket
            {
                YesPacket = new WreqPacket { Value = WreqPacketType.TeamTimeSpaceEntry, Param = _leader.Character.VisualId },
                NoPacket = new WreqPacket { Value = WreqPacketType.DailyTeamTimeSpaceEntry, Param = 0 },
                Question = Game18NConstString.WantJoinParty
            }, _member.LastPackets.OfType<DlgiPacket>().Single());

        private void TheMemberShouldSeeTheWindow()
        {
            Assert.AreEqual(1, _member.LastPackets.OfType<RbrPacket>().Count());
            Assert.IsFalse(_member.LastPackets.OfType<DlgiPacket>().Any());
        }

        private void TheMemberShouldBeMovedToTheFirstRoom_Times(int times) =>
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(_member, _firstRoom.MapInstanceId, 10, 8), Times.Exactly(times));

        private void TheMemberShouldCarry_Seeds(int amount) =>
            Assert.AreEqual(amount, _member.Character.Inventory.CountItem(SeedOfPower));

        private void TheMemberShouldBeToldTwoSeedsWereUsed() =>
            PacketAssert.AreEqual(_member.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.YouHaveUsed, 2, SeedOfPower, (short)2),
                _member.LastPackets.OfType<SayiPacket>().Single(p => p.Message == Game18NConstString.YouHaveUsed));
    }
}
