//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.GroupService
{
    [TestClass]
    public class GroupInviteServiceTests
    {
        private TestWorld World;
        private readonly Dictionary<int, ClientSession> Sessions = new();
        private GroupInviteService Invites;
        private Mock<IBlacklistHub> BlacklistHub;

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

            BlacklistHub = World.Freeze<Mock<IBlacklistHub>>();
            Invites = World.UseReal<IGroupLootService, GroupLootService>().Create<GroupInviteService>();
        }

        [TestMethod]
        public async Task AcceptGroupJoinRequestShouldSucceed()
        {
            await new Spec("Accept group join request should succeed")
                .Given(Session1HasGroupRequestFromSession0)
                .WhenAsync(Session0AcceptsSession1RequestAsync)
                .Then(BothSessionsShouldBeInSameGroup)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOneWhoInvitedLeadsTheNewGroup()
        {
            await new Spec("The one who invited is told they lead the new group, and does")
                .Given(Session1HasGroupRequestFromSession0)
                .WhenAsync(Session0AcceptsSession1RequestAsync)
                .Then(Session1ShouldLeadTheGroup)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOneWhoAcceptsIsToldTheyJoinedAndHowTheGroupLoots()
        {
            await new Spec("The one who accepts is told they joined a party and how it shares loot")
                .Given(Session1HasGroupRequestFromSession0)
                .WhenAsync(Session0AcceptsSession1RequestAsync)
                .Then(Session0IsToldTheyJoinedAPartyThatLootsInTurn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoiningAnExistingPartyIsWelcomedToo()
        {
            await new Spec("Someone who accepts an invitation into a party that already exists is told they joined it")
                .GivenAsync(Session0And1AreInAPartyAsync)
                .And(Session2HasGroupRequestFromSession1)
                .WhenAsync(Session2AcceptsSession1RequestAsync)
                .Then(Session2IsToldTheyJoinedAParty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BeingPulledIntoAnExistingPartyIsWelcomed()
        {
            await new Spec("A solo player whose request a party member accepts is told they joined the party")
                .GivenAsync(Session0And1AreInAPartyAsync)
                .And(Session2HasGroupRequestFromSession0)
                .WhenAsync(Session0AcceptsSession2RequestAsync)
                .Then(Session2IsToldTheyJoinedAParty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcceptingIntoATeamThatIsNotAPartyWelcomesNobody()
        {
            await new Spec("Accepting an invitation from someone in a team that is not a party joins nothing and says nothing")
                .Given(Session1And2AreInATeam)
                .And(Session1HasGroupRequestFromSession0)
                .WhenAsync(Session0AcceptsSession1RequestAsync)
                .Then(Session0IsNotToldTheyJoinedAParty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidTeamMemberCannotInviteToAParty()
        {
            await new Spec("A raid team member who invites someone to a party is told a team member cannot form one")
                .Given(Session0And2AreInATeam)
                .WhenAsync(Session0InvitesSession1Async)
                .Then(Session0ShouldBeTold_, Game18NConstString.CantPartyAsTeamMember)
                .And(Session1ShouldNotBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidTeamMemberCannotBeInvitedToAParty()
        {
            await new Spec("Inviting a raid team member to a party tells the inviter they are in a raid team")
                .Given(Session1And2AreInATeam)
                .WhenAsync(Session0InvitesSession1Async)
                .Then(Session0ShouldBeTold_, Game18NConstString.PlayerIsRaidMember)
                .And(Session1ShouldNotBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingAPlayerWithAnOpenShopIsRefused()
        {
            await new Spec("Inviting a player whose private shop is open tells the inviter they cannot take them in")
                .Given(Session_HasAShopOpen, 1)
                .WhenAsync(Session0InvitesSession1Async)
                .Then(Session0ShouldBeTold_, Game18NConstString.CannotAcceptCharacterWhileShop)
                .And(Session1ShouldNotBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShopkeeperCannotInviteAnyone()
        {
            await new Spec("A player keeping a private shop who invites someone is told they cannot be a member")
                .Given(Session_HasAShopOpen, 0)
                .WhenAsync(Session0InvitesSession1Async)
                .Then(Session0ShouldBeTold_, Game18NConstString.CannotBeMemberWhileShop)
                .And(Session1ShouldNotBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, Game18NConstString.CannotBeMemberWhileShop)]
        [DataRow(1, Game18NConstString.CannotAcceptCharacterWhileShop)]
        public async Task AcceptingWhileEitherKeepsAShopSaysWhyAndKeepsTheInvitation(int shopkeeper, Game18NConstString message)
        {
            await new Spec("Accepting an invitation while either player keeps a private shop forms no party and says why")
                .Given(Session1HasGroupRequestFromSession0)
                .And(Session_HasAShopOpen, shopkeeper)
                .WhenAsync(Session0AcceptsSession1RequestAsync)
                .Then(Session0ShouldBeTold_, message)
                .And(NeitherSessionShouldBeInAParty)
                .ExecuteAsync();
            await new Spec("Once the shop is closed the same invitation can still be accepted")
                .Given(Session_ClosesTheirShop, shopkeeper)
                .WhenAsync(Session0AcceptsSession1RequestAsync)
                .Then(BothSessionsShouldBeInTheSameParty)
                .ExecuteAsync();
        }

        private void Session_ClosesTheirShop(int session) => Sessions[session].Character.CloseShop(Sessions[session].Character.Shop ?? new());

        private void BothSessionsShouldBeInTheSameParty() =>
            Assert.AreSame(Sessions[0].Character.Group, Sessions[1].Character.Group);

        [TestMethod]
        public async Task AMemberOfAFullPartyIsToldSoInsteadOfInviting()
        {
            await GroupIsFullAsync();

            await Invites.InviteAsync(Sessions[1].Character, Sessions[3].Character);

            Assert.AreEqual(Game18NConstString.YourGroupIsFull, Sessions[1].LastPackets.OfType<InfoiPacket>().Last().Message);
            Assert.IsFalse(Sessions[3].LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task JoinFullGroupShouldFail()
        {
            await new Spec("Join full group should fail")
                .GivenAsync(GroupIsFullAsync)
                .WhenAsync(Session_RequestsToJoinAsync, 3)
                .Then(Session_ShouldNotJoinGroup, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AcceptNotRequestedGroupShouldFail()
        {
            await new Spec("Accept not requested group should fail")
                .WhenAsync(Session0AcceptsSession1RequestAsync)
                .Then(BothSessionsShouldBeAlone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheInviterReadsWhoRejectedTheInvitation()
        {
            await new Spec("Declining an invitation tells the one who invited, by the decliner's name, and not the decliner")
                .Given(Session1HasGroupRequestFromSession0)
                .WhenAsync(Session0DeclinesSession1RequestAsync)
                .Then(Session1ReadsThatSession0Rejected)
                .And(Session0IsNotToldOfARejection)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(5)]
        [DataRow(40)]
        [DataRow(90)]
        [DataRow(180)]
        [DataRow(332)]
        [DataRow(720)]
        public async Task APartyInvitationCanStillBeAcceptedWhileTheQuestionIsOpen(int seconds)
        {
            await Invites.InviteAsync(Sessions[1].Character, Sessions[0].Character);
            World.Clock.AdvanceSeconds(seconds);

            await Session0AcceptsSession1RequestAsync();

            BothSessionsShouldBeInSameGroup();
            Session1ShouldHaveNoPendingInvitation();
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        public async Task ChangingPartiesWhileTheBlacklistIsCheckedCancelsTheInvitation(int changing)
        {
            var sender = Sessions[1].Character;
            var recipient = Sessions[0].Character;
            var lookup = new TaskCompletionSource<List<CharacterRelationStatus>>(TaskCreationOptions.RunContinuationsAsynchronously);
            BlacklistHub.Setup(h => h.GetBlacklistedAsync(sender.VisualId)).Returns(lookup.Task);

            var sending = Invites.InviteAsync(sender, recipient);
            Assert.IsFalse(sending.IsCompleted);
            Sessions[changing].Character.JoinGroup(Sessions[2].Character.Group);
            lookup.SetResult([]);
            await sending;
            await Invites.AcceptAsync(recipient, sender);

            Assert.AreNotSame(sender.Group, recipient.Group);
            Assert.IsEmpty(Sessions[0].LastPackets.OfType<Dlgi2Packet>());
            Assert.IsNull(sender.LastGroupRequest);
        }

        [TestMethod]
        public async Task AnAnswerWaitingForTheBlacklistCannotConsumeAReplacementInvitation()
        {
            var sender = Sessions[1].Character;
            var recipient = Sessions[0].Character;
            var lookup = new TaskCompletionSource<List<CharacterRelationStatus>>(TaskCreationOptions.RunContinuationsAsynchronously);
            BlacklistHub.Setup(h => h.GetBlacklistedAsync(sender.VisualId)).Returns(lookup.Task);
            Invites.RegisterInvite(sender, recipient);

            var answering = Invites.AcceptAsync(recipient, sender);
            Assert.IsFalse(answering.IsCompleted);
            Invites.RegisterInvite(sender, recipient);
            lookup.SetResult([]);

            Assert.AreEqual(GroupAcceptOutcome.Ignored, (await answering).Outcome);
            NeitherSessionShouldBeInAParty();
            await Invites.AcceptAsync(recipient, sender);
            BothSessionsShouldBeInSameGroup();
        }

        [TestMethod]
        public async Task APlayerWhoseBlacklistIsStillLoadingCannotJoinSomeoneTheyBlocked()
        {
            Session1HasGroupRequestFromSession0();
            Session1BlacklistedSession0();

            await Session0AcceptsSession1RequestAsync();

            NeitherSessionShouldBeInAParty();
            Session1ShouldHaveNoPendingInvitation();
        }

        [TestMethod]
        [DataRow(0, 1)]
        [DataRow(1, 0)]
        public async Task BlockingEitherPlayerInvalidatesThePendingInvitation(int blocker, int blocked)
        {
            await Invites.InviteAsync(Sessions[1].Character, Sessions[0].Character);
            Sessions[blocker].Character.Blacklist = [new() { CharacterId = Sessions[blocked].Character.CharacterId }];

            await Session0AcceptsSession1RequestAsync();

            NeitherSessionShouldBeInAParty();
            Session1ShouldHaveNoPendingInvitation();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task OnlyTheNewestOfTwoQuestionsCanAdmitThePlayer(bool acceptNewest)
        {
            var sender = Sessions[1].Character;
            var recipient = Sessions[0].Character;
            var third = Sessions[2].Character;
            await Invites.InviteAsync(sender, recipient);
            World.Clock.AdvanceSeconds(10);
            await Invites.InviteAsync(sender, third);
            await Invites.AcceptAsync(third, sender);
            World.Clock.AdvanceSeconds(10);
            await Invites.InviteAsync(sender, recipient);
            Assert.AreEqual(2, Sessions[0].LastPackets.OfType<Dlgi2Packet>().Count());

            if (acceptNewest)
            {
                await Invites.AcceptAsync(recipient, sender);
                Assert.AreSame(sender.Group, recipient.Group);
                await Invites.DeclineAsync(recipient, sender);
            }
            else
            {
                await Invites.DeclineAsync(recipient, sender);
                Assert.AreEqual(GroupAcceptOutcome.Ignored, (await Invites.AcceptAsync(recipient, sender)).Outcome);
                Assert.IsTrue(Sessions[0].LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.YouCanNoLongerAccept));
                Assert.AreEqual(1, recipient.Group.Count);
            }

            await Invites.DeclineAsync(recipient, sender);
            Assert.AreSame(sender.Group, third.Group);
            Assert.AreEqual(acceptNewest ? 3 : 2, sender.Group.Count);
            Session1ReadsThatSession0Rejected();
            Session1ShouldHaveNoPendingInvitation();
        }

        [TestMethod]
        public async Task DecliningALongStandingInvitationTellsTheInviterOnlyOnce()
        {
            await Invites.InviteAsync(Sessions[1].Character, Sessions[0].Character);
            World.Clock.AdvanceMinutes(5);

            await Session0DeclinesSession1RequestAsync();
            await Session0DeclinesSession1RequestAsync();

            Session1ReadsThatSession0Rejected();
            Session1ShouldHaveNoPendingInvitation();
        }

        [TestMethod]
        public async Task DeclineNotRequestedGroupShouldFail()
        {
            await new Spec("Decline not requested group should fail")
                .WhenAsync(Session0DeclinesSession1RequestAsync)
                .Then(BothSessionsShouldBeAlone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LastRequestNotNullAfterOne()
        {
            await new Spec("Last request not null after one")
                .WhenAsync(Session_InvitesMultipleSessionsAsync, 0)
                .Then(LastGroupRequestShouldNotBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoRequestsLess5SecDelayShouldOnlyAddOne()
        {
            await new Spec("Two requests less 5 sec delay should only add one")
                .WhenAsync(Session_InvitesWithShortDelayAsync, 0)
                .Then(OnlyOneRequestShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoRequestsMore5SecDelayShouldAddBoth()
        {
            await new Spec("Two requests more 5 sec delay should add both")
                .WhenAsync(Session_InvitesWithLongDelayAsync, 0)
                .Then(TwoRequestsShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingPlayerWhoBlocksGroupRequestsShouldBeRefused()
        {
            await new Spec("Inviting a player who blocks group requests should be refused")
                .Given(Session1BlocksGroupRequests)
                .WhenAsync(Session0InvitesSession1Async)
                .Then(Session0ShouldBeToldTargetBlocksGroups)
                .And(Session1ShouldNotBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingPlayerWhoAllowsGroupRequestsShouldSendInvite()
        {
            await new Spec("Inviting a player who allows group requests should send the invite")
                .Given(Session1AllowsGroupRequests)
                .WhenAsync(Session0InvitesSession1Async)
                .Then(Session1ShouldBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingPlayerWhoBlacklistedTheInviterShouldBeRefused()
        {
            await new Spec("Inviting a player who blacklisted the inviter should be refused")
                .Given(Session1BlacklistedSession0)
                .WhenAsync(Session0InvitesSession1Async)
                .Then(Session0ShouldBeToldOfTheBlacklist)
                .And(Session1ShouldNotBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAngelCannotInviteADemonInGlacernon()
        {
            await new Spec("In Glacernon an angel cannot invite a demon into a party")
                .Given(Session0And1AreOf_And_InGlacernon_, FactionType.Angel, FactionType.Demon, true)
                .WhenAsync(Session0InvitesSession1Async)
                .Then(Session0ShouldBeTold_, Game18NConstString.NoPartyWithOtherFaction)
                .And(Session1ShouldNotBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoAngelsPartyInGlacernon()
        {
            await new Spec("Two angels in Glacernon can make a party")
                .Given(Session0And1AreOf_And_InGlacernon_, FactionType.Angel, FactionType.Angel, true)
                .WhenAsync(Session0InvitesSession1Async)
                .Then(Session1ShouldBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAngelInvitesADemonOutsideGlacernon()
        {
            await new Spec("Outside Glacernon an angel can invite a demon")
                .Given(Session0And1AreOf_And_InGlacernon_, FactionType.Angel, FactionType.Demon, false)
                .WhenAsync(Session0InvitesSession1Async)
                .Then(Session1ShouldBeInvited)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInvitationAcceptedAfterReachingGlacernonOnOppositeSidesFormsNoParty()
        {
            await new Spec("A pending invitation between an angel and a demon accepted in Glacernon forms no party")
                .Given(Session1HasGroupRequestFromSession0)
                .And(Session0And1AreOf_And_InGlacernon_, FactionType.Demon, FactionType.Angel, true)
                .WhenAsync(Session0AcceptsSession1RequestAsync)
                .Then(NeitherSessionShouldBeInAParty)
                .ExecuteAsync();
        }

        private void Session0And1AreOf_And_InGlacernon_(FactionType first, FactionType second, bool inGlacernon)
        {
            Sessions[0].Character.Faction = first;
            Sessions[1].Character.Faction = second;
            Sessions[0].Character.MapInstance = World.GetBaseMap(1);
            Sessions[1].Character.MapInstance = World.GetBaseMap(1);
            World.GetBaseMap(1).IsAct4 = inGlacernon;
        }

        private void NeitherSessionShouldBeInAParty()
        {
            Assert.AreEqual(1, Sessions[0].Character.Group.Count);
            Assert.AreEqual(1, Sessions[1].Character.Group.Count);
        }

        private void Session1BlacklistedSession0()
        {
            var targetId = Sessions[1].Character.VisualId;
            BlacklistHub.Setup(s => s.GetBlacklistedAsync(targetId))
                .ReturnsAsync(new List<CharacterRelationStatus> { new() { CharacterId = Sessions[0].Character.CharacterId } });
        }

        private void Session0ShouldBeToldOfTheBlacklist() =>
            Assert.AreEqual(Game18NConstString.AlreadyBlacklisted, Sessions[0].LastPackets.OfType<InfoiPacket>().Last().Message);

        private void Session1BlocksGroupRequests() => Sessions[1].Character.GroupRequestBlocked = true;

        private void Session1AllowsGroupRequests() => Sessions[1].Character.GroupRequestBlocked = false;

        private async Task Session0InvitesSession1Async()
        {
            await Invites.InviteAsync(Sessions[0].Character, Sessions[1].Character);
        }

        private void Session0ShouldBeToldTargetBlocksGroups()
        {
            var packet = Sessions[0].LastPackets.OfType<MsgiPacket>().FirstOrDefault();
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.TargetGroupBlocked, packet.Message);
        }

        private void Session1ShouldNotBeInvited()
        {
            Assert.IsFalse(Sessions[1].LastPackets.OfType<Dlgi2Packet>().Any());
            Assert.IsFalse(Sessions[0].Character.GroupRequestCharacterIds.ContainsKey(Sessions[1].Character.CharacterId));
        }

        private void Session1ShouldBeInvited()
        {
            var packet = Sessions[1].LastPackets.OfType<Dlgi2Packet>().FirstOrDefault();
            Assert.IsNotNull(packet);
            Assert.AreEqual(Game18NConstString.GroupInvite, packet.Question);
        }

        private async Task Session0And1AreInAPartyAsync()
        {
            Session1HasGroupRequestFromSession0();
            await Session0AcceptsSession1RequestAsync();
            Sessions[0].LastPackets.Clear();
            Sessions[1].LastPackets.Clear();
        }






        private void Session0ShouldBeTold_(Game18NConstString message) =>
            Assert.AreEqual(message, Sessions[0].LastPackets.OfType<InfoiPacket>().Last().Message);



        private void Session1HasGroupRequestFromSession0()
        {
            Invites.RegisterInvite(Sessions[1].Character, Sessions[0].Character);
        }

        private async Task GroupIsFullAsync()
        {
            for (var i = 1; i < 3; i++)
            {
                Invites.RegisterInvite(Sessions[i].Character, Sessions[0].Character);

                await Invites.AcceptAsync(Sessions[0].Character, Sessions[i].Character);
            }
        }

        private async Task Session0AcceptsSession1RequestAsync()
        {
            await Invites.AcceptAsync(Sessions[0].Character, Sessions[1].Character);
        }

        private void Session1ReadsThatSession0Rejected()
        {
            var line = Sessions[1].LastPackets.OfType<Sayi2Packet>().Single(p => p.Message == Game18NConstString.GroupInviteRejected);
            Assert.AreEqual(Sessions[0].Character.Name, line.Game18NArguments.Single()?.ToString());
        }

        private void Session0IsNotToldOfARejection() =>
            Assert.IsFalse(Sessions[0].LastPackets.OfType<Sayi2Packet>().Any(p => p.Message == Game18NConstString.GroupInviteRejected));

        private async Task Session0DeclinesSession1RequestAsync()
        {
            await Invites.DeclineAsync(Sessions[0].Character, Sessions[1].Character);
        }

        private async Task Session_RequestsToJoinAsync(int value)
        {
            Invites.RegisterInvite(Sessions[3].Character, Sessions[0].Character);

            await Invites.AcceptAsync(Sessions[0].Character, Sessions[3].Character);
        }

        private async Task Session_InvitesMultipleSessionsAsync(int value)
        {
            for (var i = 1; i < 3; i++)
            {
                await Invites.InviteAsync(Sessions[0].Character, Sessions[i].Character);
            }
        }

        private async Task Session_InvitesWithShortDelayAsync(int value)
        {
            for (var i = 1; i < 3; i++)
            {
                World.Clock.AdvanceSeconds(1);
                await Invites.InviteAsync(Sessions[0].Character, Sessions[i].Character);
            }
        }

        private async Task Session_InvitesWithLongDelayAsync(int value)
        {
            for (var i = 1; i < 3; i++)
            {
                if (i == 2)
                {
                    World.Clock.AdvanceMinutes(6);
                }

                await Invites.InviteAsync(Sessions[0].Character, Sessions[i].Character);
            }
        }

        private void Session1ShouldLeadTheGroup()
        {
            Assert.IsTrue(Sessions[1].LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.YouAreGroupLeader));
            Assert.IsTrue(Sessions[1].Character.Group.IsGroupLeader(Sessions[1].Character.CharacterId));
            Assert.IsFalse(Sessions[0].Character.Group.IsGroupLeader(Sessions[0].Character.CharacterId));
        }

        private void Session2HasGroupRequestFromSession1() =>
            Invites.RegisterInvite(Sessions[1].Character, Sessions[2].Character);

        private async Task Session2AcceptsSession1RequestAsync() =>
            await Invites.AcceptAsync(Sessions[2].Character, Sessions[1].Character);

        private void Session2HasGroupRequestFromSession0() =>
            Invites.RegisterInvite(Sessions[2].Character, Sessions[0].Character);

        private async Task Session0AcceptsSession2RequestAsync() =>
            await Invites.AcceptAsync(Sessions[0].Character, Sessions[2].Character);

        private void Session0And2AreInATeam()
        {
            var sessionGroupFactory = new Mock<ISessionGroupFactory>();
            sessionGroupFactory.Setup(x => x.Create()).Returns(new Mock<ISessionGroup>().Object);
            var team = new NosCore.GameObject.Services.GroupService.Group(GroupType.Team, sessionGroupFactory.Object);
            Sessions[0].Character.JoinGroup(team);
            Sessions[2].Character.JoinGroup(team);
        }

        private void Session_HasAShopOpen(int session) => Sessions[session].Character.TryOpenShop(new NosCore.GameObject.Services.ShopService.Shop());

        private void Session1And2AreInATeam()
        {
            var sessionGroupFactory = new Mock<ISessionGroupFactory>();
            sessionGroupFactory.Setup(x => x.Create()).Returns(new Mock<ISessionGroup>().Object);
            var team = new NosCore.GameObject.Services.GroupService.Group(GroupType.Team, sessionGroupFactory.Object);
            Sessions[1].Character.JoinGroup(team);
            Sessions[2].Character.JoinGroup(team);
        }

        private void Session0IsNotToldTheyJoinedAParty()
        {
            Assert.AreEqual(1, Sessions[0].Character.Group.Count);
            Assert.IsFalse(Sessions[0].LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.JoinedParty));
        }

        private void Session2IsToldTheyJoinedAParty()
        {
            Assert.AreEqual(Sessions[1].Character.Group.GroupId, Sessions[2].Character.Group.GroupId);
            Assert.IsTrue(Sessions[2].LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.JoinedParty));
        }

        private void Session0IsToldTheyJoinedAPartyThatLootsInTurn()
        {
            Assert.IsTrue(Sessions[0].LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.JoinedParty));
            Assert.IsTrue(Sessions[0].LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.LootInTurn));
        }

        private void BothSessionsShouldBeInSameGroup()
        {
            Assert.IsTrue((Sessions[0].Character.Group.Count > 1)
                && (Sessions[1].Character.Group.Count > 1)
                && (Sessions[0].Character.Group.GroupId
                    == Sessions[1].Character.Group.GroupId));
        }

        private void Session_ShouldNotJoinGroup(int value)
        {
            Assert.IsTrue(Sessions[3].Character.Group.Count == 1);
        }

        private void Session1ShouldHaveNoPendingInvitation() =>
            Assert.IsTrue(Sessions[1].Character.GroupRequestCharacterIds.IsEmpty);

        private void BothSessionsShouldBeAlone()
        {
            Assert.IsTrue((Sessions[0].Character.Group.Count == 1)
                && (Sessions[1].Character.Group.Count == 1));
        }

        private void LastGroupRequestShouldNotBeNull()
        {
            Assert.IsNotNull(Sessions[0].Character.LastGroupRequest);
        }

        private void OnlyOneRequestShouldExist()
        {
            Assert.IsTrue(Sessions[0].Character.GroupRequestCharacterIds.Count == 1);
        }

        private void TwoRequestsShouldExist()
        {
            Assert.IsTrue(Sessions[0].Character.GroupRequestCharacterIds.Count == 2);
        }
    }
}
