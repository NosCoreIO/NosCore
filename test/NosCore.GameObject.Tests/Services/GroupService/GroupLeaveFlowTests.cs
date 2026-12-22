//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ClientPackets.Groups;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.GroupService
{
    [TestClass]
    public class GroupLeaveFlowTests
    {
        private TestWorld World;
        private readonly Dictionary<int, ClientSession> Sessions = new();
        private IGroupInviteService Invites;
        private GroupLeaveService Leave;
        private GroupDisconnectHandler DisconnectHandler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            var idServer = new IdService<NosCore.GameObject.Services.GroupService.Group>(1);
            for (byte i = 0; i < (byte)(GroupType.Group + 1); i++)
            {
                var session = await World.CreateSessionAsync();
                var mockChannel = new Mock<IChannel>();
                mockChannel.Setup(s => s.Id).Returns(Guid.NewGuid().ToString());
                session.RegisterChannel(mockChannel.Object);
                Sessions.Add(i, session);
                var sessionGroupFactoryMock = new Mock<ISessionGroupFactory>();
                sessionGroupFactoryMock.Setup(x => x.Create()).Returns(new Mock<ISessionGroup>().Object);
                session.Character.Group = new NosCore.GameObject.Services.GroupService.Group(GroupType.Group, sessionGroupFactoryMock.Object);
                session.Character.Group.JoinGroup(session.Character);
            }

            var sessionGroupFactoryForHandler = new Mock<ISessionGroupFactory>();
            sessionGroupFactoryForHandler.Setup(x => x.Create()).Returns(new Mock<ISessionGroup>().Object);
            World.Inject<IIdService<NosCore.GameObject.Services.GroupService.Group>>(idServer);
            World.Inject<ISessionRegistry>(World.SessionRegistry);
            World.Inject(sessionGroupFactoryForHandler.Object);
            World.Inject(new Mock<GameObject.Services.GroupService.ICoupleBuffService>().Object);
            Leave = World.Create<GroupLeaveService>();
            DisconnectHandler = new GroupDisconnectHandler(Leave);

            Invites = World.UseReal<IRespawnService, RespawnService>().UseReal<IGroupLootService, GroupLootService>().Create<GroupInviteService>();
        }

        [TestMethod]
        public async Task LeaveGroupWhenNotGroupedShouldKeepSolo()
        {
            await new Spec("Leave group when not grouped should keep solo")
                .WhenAsync(Session_LeavesGroupAsync, 0)
                .Then(Session_ShouldBeAlone, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeaveGroupWhenGroupedShouldLeave()
        {
            await new Spec("Leave group when grouped should leave")
                .GivenAsync(SessionsAreInFullGroupAsync)
                .WhenAsync(Session_LeavesGroupAsync, 1)
                .Then(Session_ShouldBeAlone, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeaderLeavingShouldTransferLeadership()
        {
            await new Spec("Leader leaving should transfer leadership")
                .GivenAsync(SessionsAreInFullGroupAsync)
                .WhenAsync(Session_LeavesGroupAsync, 1)
                .Then(Session_ShouldBeLeader, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NonLeaderLeavingThreePersonGroupShouldKeepLeader()
        {
            await new Spec("Non leader leaving three person group should keep leader")
                .GivenAsync(SessionsAreInFullGroupAsync)
                .WhenAsync(Session_LeavesGroupAsync, 0)
                .Then(Session_ShouldBeLeader, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheEndOfAGroupOfTwoIsAnnouncedOnceToTheOneLeftBehind()
        {
            await new Spec("The member left behind by a group of two hears once that it was disbanded, the one leaving does not")
                .GivenAsync(TwoSessionsAreGroupedAsync)
                .WhenAsync(Session_LeavesGroupAsync, 0)
                .Then(Session_ShouldNotHearOfTheDisbanding, 0)
                .And(Session_ShouldHearOfTheDisbandingOnce, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeclineGroupJoinShouldKeepBothAlone()
        {
            await new Spec("Decline group join should keep both alone")
                .Given(Session1HasGroupRequestFromSession0)
                .WhenAsync(Session_DeclinesAndLeavesAsync, 0)
                .Then(BothSessionsShouldBeAlone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingTwoPersonGroupShouldDissolve()
        {
            await new Spec("Leaving two person group should dissolve")
                .GivenAsync(TwoSessionsAreGroupedAsync)
                .WhenAsync(Session_LeavesGroupAsync, 0)
                .Then(BothSessionsShouldBeAlone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DisconnectingFromATwoPersonGroupDissolvesIt()
        {
            await new Spec("Disconnecting from a two person group dissolves it")
                .GivenAsync(TwoSessionsAreGroupedAsync)
                .WhenAsync(Session_DisconnectsAsync, 1)
                .Then(Session_ShouldBeAlone, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLeaderDisconnectingHandsTheGroupOn()
        {
            await new Spec("The leader disconnecting hands the group on")
                .GivenAsync(SessionsAreInFullGroupAsync)
                .WhenAsync(Session_DisconnectsAsync, 1)
                .Then(Session_ShouldBeLeader, 0)
                .And(Session_ShouldBeInAGroupOf, 2)
                .ExecuteAsync();
        }

        private async Task Session_DisconnectsAsync(int value)
        {
            await DisconnectHandler.HandleDisconnectAsync(Sessions[value]);
        }

        private void Session_ShouldBeInAGroupOf(int count)
        {
            Assert.AreEqual(count, Sessions[0].Character.Group.Count);
        }

        private async Task SessionsAreInFullGroupAsync()
        {
            for (var i = 1; i < 3; i++)
            {
                Sessions[i].Character.GroupRequestCharacterIds
                    .TryAdd(Sessions[0].Character.CharacterId, World.Clock.GetCurrentInstant());

                await Invites.AcceptAsync(Sessions[0].Character, Sessions[i].Character);
            }
        }

        private void Session1HasGroupRequestFromSession0()
        {
            Sessions[1].Character.GroupRequestCharacterIds
                .TryAdd(Sessions[0].Character.CharacterId, World.Clock.GetCurrentInstant());
        }

        private async Task TwoSessionsAreGroupedAsync()
        {
            Sessions[1].Character.GroupRequestCharacterIds
                .TryAdd(Sessions[0].Character.CharacterId, World.Clock.GetCurrentInstant());

            await Invites.AcceptAsync(Sessions[0].Character, Sessions[1].Character);
        }

        private async Task Session_LeavesGroupAsync(int value)
        {
            await Leave.LeaveAsync(Sessions[value].Character);
        }

        private async Task Session_DeclinesAndLeavesAsync(int value)
        {
            await Invites.DeclineAsync(Sessions[0].Character, Sessions[1].Character);
            await Leave.LeaveAsync(Sessions[0].Character);
        }

        private void Session_ShouldBeAlone(int value)
        {
            Assert.IsTrue(Sessions[value].Character.Group.Count == 1);
        }

        private void Session_ShouldBeLeader(int value)
        {
            Assert.IsTrue(Sessions[value].Character.Group
                .IsGroupLeader(Sessions[value].Character.CharacterId));
        }

        private void Session_ShouldNotHearOfTheDisbanding(int value) =>
            Assert.IsFalse(Sessions[value].LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.PartyDisbanded));

        private void Session_ShouldHearOfTheDisbandingOnce(int value) =>
            Assert.AreEqual(1, Sessions[value].LastPackets.OfType<MsgiPacket>()
                .Count(p => p.Message == Game18NConstString.PartyDisbanded));

        private void BothSessionsShouldBeAlone()
        {
            Assert.IsTrue((Sessions[0].Character.Group.Count == 1)
                && (Sessions[1].Character.Group.Count == 1));
        }
    }
}
