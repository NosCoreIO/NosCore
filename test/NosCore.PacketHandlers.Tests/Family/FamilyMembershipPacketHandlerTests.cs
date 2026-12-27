//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using AutoFixture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.PacketHandlers.Family;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.AutoFixture;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using FamilyDismissPacket = NosCore.Packets.ClientPackets.Commands.FamilyDismissPacket;

namespace NosCore.PacketHandlers.Tests.Family
{
    [TestClass]
    public class FamilyMembershipPacketHandlerTests
    {
        private TestWorld World;
        private delegate bool TryGetCharacter(Func<PlayerComponentBundle, bool> predicate, out PlayerComponentBundle character);

        private const long FamilyId = 42;
        private ClientSession _head;
        private ClientSession _other;
        private Mock<ISessionRegistry> _sessionRegistry;
        private Mock<IFamilyService> _familyService;
        private Mock<IPubSubHub> _pubSubHub;
        private Mock<IBlacklistHub> _blacklistHub;
        private readonly List<IMessage> _published = new();
        private long _otherId;
        private string _otherName;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IFamilyMembershipService, FamilyMembershipService>();
            _sessionRegistry = World.Freeze<Mock<ISessionRegistry>>();
            World.Inject(_sessionRegistry.Object);
            _familyService = World.Freeze<Mock<IFamilyService>>();
            _pubSubHub = World.PubSubHub;
            _blacklistHub = World.BlacklistHub;
            _head = await World.CreateSessionAsync();
            _other = await World.CreateSessionAsync();
            _other.Character.Family = null;
            _otherId = _other.Character.CharacterId;
            _otherName = _other.Character.Name;
            var characters = new[] { _head.Character, _other.Character };
            _sessionRegistry.Setup(s => s.TryGetCharacter(It.IsAny<Func<PlayerComponentBundle, bool>>(), out It.Ref<PlayerComponentBundle>.IsAny))
                .Returns(new TryGetCharacter((Func<PlayerComponentBundle, bool> predicate, out PlayerComponentBundle character) =>
                {
                    var found = characters.Where(predicate).ToList();
                    character = found.FirstOrDefault();
                    return found.Count > 0;
                }));
            _sessionRegistry.Setup(s => s.GetSessions(It.IsAny<Func<ClientSession, bool>>()))
                .Returns((Func<ClientSession, bool> predicate) => new[] { _head, _other }.Where(predicate));
            _pubSubHub.Setup(s => s.SendMessageAsync(It.IsAny<IMessage>())).Callback<IMessage>(_published.Add).ReturnsAsync(true);
            _familyService.Setup(s => s.AddMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>())).ReturnsAsync(FamilyMemberAddition.Added);
            _familyService.Setup(s => s.RemoveMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>())).ReturnsAsync(true);
            _blacklistHub.Setup(s => s.GetBlacklistedAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>());
            _head.Character.Family = Family((_head.Character.CharacterId, FamilyAuthority.Head));
        }

        private static GameObject.Services.FamilyService.Family Family(params (long CharacterId, FamilyAuthority Authority)[] members) => new()
        {
            FamilyId = FamilyId,
            Name = "Testers",
            MaxSize = 50,
            Members = members.Select(m => new FamilyCharacterDto { FamilyId = FamilyId, CharacterId = m.CharacterId, Authority = m.Authority }).ToList()
        };

        private Task InviteAsync(ClientSession inviter, string name) =>
            World.Create<FamilyInvitePacketHandler>()
                .ExecuteAsync(new FamilyInvitePacket { CharacterName = name }, inviter);

        private Task AnswerAsync(FamilyInviteAnswerType type) =>
            World.Create<JoinFamilyPacketHandler>()
                .ExecuteAsync(new JoinFamilyPacket { Type = type, CharacterId = _head.Character.CharacterId }, _other);

        private static Game18NConstString? LastInfo(ClientSession session) =>
            session.LastPackets.OfType<InfoiPacket>().LastOrDefault()?.Message
            ?? session.LastPackets.OfType<Infoi2Packet>().LastOrDefault()?.Message;

        [TestMethod]
        public async Task AcceptingAnInvitationThatIsGoneSaysSo()
        {
            await AnswerAsync(FamilyInviteAnswerType.Accept);

            Assert.AreEqual(Game18NConstString.YouCanNoLongerAccept, LastInfo(_other));
        }

        [TestMethod]
        public async Task TurningDownAnInvitationThatIsGoneSaysNothing()
        {
            await AnswerAsync(FamilyInviteAnswerType.Decline);

            Assert.IsNull(LastInfo(_other));
            Assert.IsNull(LastInfo(_head));
        }

        [TestMethod]
        public async Task TheHeadInvitesAPlayerWithoutAFamily()
        {
            await InviteAsync(_head, _other.Character.Name);

            var question = _other.LastPackets.OfType<Dlgi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.AskMemberFamily, question.Question);
            Assert.AreEqual(FamilyInviteAnswerType.Accept, ((JoinFamilyPacket)question.YesPacket.NotNull()).Type);
            Assert.AreEqual(_head.Character.CharacterId, ((JoinFamilyPacket)question.YesPacket.NotNull()).CharacterId);
            Assert.IsTrue(_head.Character.FamilyRequestCharacterIds.ContainsKey(_other.Character.CharacterId));
        }

        [TestMethod]
        public async Task APlayerWithoutAFamilyCannotInvite()
        {
            var third = await World.CreateSessionAsync();
            third.Character.Family = null;

            await InviteAsync(_other, third.Character.Name);

            Assert.AreEqual(0, third.LastPackets.OfType<Dlgi2Packet>().Count());
            Assert.IsEmpty(_other.Character.FamilyRequestCharacterIds);
        }

        [TestMethod]
        public async Task NobodyIsInvitedFromGlacernon()
        {
            _head.Character.MapInstance = World.GetBaseMap(1);
            _head.Character.MapInstance.IsAct4 = true;

            await InviteAsync(_head, _other.Character.Name);

            Assert.AreEqual(Game18NConstString.CannotInviteInFamilyInGlacernon, LastInfo(_head));
            Assert.AreEqual(0, _other.LastPackets.OfType<Dlgi2Packet>().Count());
            Assert.IsEmpty(_head.Character.FamilyRequestCharacterIds);
        }

        [TestMethod]
        public async Task APlainMemberCannotInvite()
        {
            _other.Character.Family = Family((_head.Character.CharacterId, FamilyAuthority.Head), (_other.Character.CharacterId, FamilyAuthority.Member));

            await InviteAsync(_other, _head.Character.Name);

            Assert.AreEqual(Game18NConstString.NotAuthorizedToAcceptFamily, LastInfo(_other));
        }

        [TestMethod]
        public async Task AManagerInvitesOnlyWhenTheFamilyAllowsIt()
        {
            _head.Character.Family = Family((_head.Character.CharacterId, FamilyAuthority.Manager));

            await InviteAsync(_head, _other.Character.Name);

            Assert.AreEqual(Game18NConstString.NotAuthorizedToAcceptFamily, LastInfo(_head));
            Assert.AreEqual(0, _other.LastPackets.OfType<Dlgi2Packet>().Count());
        }

        [TestMethod]
        public async Task APlayerInAnotherFamilyCannotBeInvited()
        {
            _other.Character.Family = new GameObject.Services.FamilyService.Family { FamilyId = 7, Name = "Others" };

            await InviteAsync(_head, _other.Character.Name);

            Assert.AreEqual(Game18NConstString.PlayerAlreadyInAnotherFamily, LastInfo(_head));
        }

        [TestMethod]
        public async Task AMemberOfTheSameFamilyCannotBeInvitedAgain()
        {
            _other.Character.Family = _head.Character.Family;

            await InviteAsync(_head, _other.Character.Name);

            Assert.AreEqual(Game18NConstString.PlayerAlreadyInFamily, LastInfo(_head));
            Assert.AreEqual(0, _other.LastPackets.OfType<Dlgi2Packet>().Count());
        }

        [TestMethod]
        public async Task APlayerBlockingFamilyRequestsCannotBeInvited()
        {
            _other.Character.FamilyRequestBlocked = true;

            await InviteAsync(_head, _other.Character.Name);

            Assert.AreEqual(Game18NConstString.PlayerFamilyBlocked, LastInfo(_head));
        }

        [TestMethod]
        public async Task AFullFamilyCannotInvite()
        {
            _head.Character.Family.NotNull().MaxSize = 1;

            await InviteAsync(_head, _other.Character.Name);

            Assert.AreEqual(Game18NConstString.FamilyReachedMaxCapacity, LastInfo(_head));
        }

        [TestMethod]
        public async Task InvitingSomeoneOfflineSaysTheyCannotBeFound()
        {
            await InviteAsync(_head, "Nobody");

            Assert.AreEqual(Game18NConstString.CanNotFind, LastInfo(_head));
        }

        [TestMethod]
        public async Task APlayerWhoBlacklistedTheInviterCannotBeInvited()
        {
            await new Spec("A player who blacklisted the inviter cannot be invited")
                .Given(TheOtherBlacklistedTheHead)
                .WhenAsync(TheHeadInvitesTheOtherAsync)
                .Then(TheHeadIsTold_, Game18NConstString.AlreadyBlacklisted)
                .And(TheOtherIsAsked_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingTheSamePlayerTwiceWithinTheCooldownAsksOnce()
        {
            await new Spec("Inviting the same player twice within the cooldown asks once")
                .WhenAsync(TheHeadInvitesTheOtherAsync)
                .AndAsync(TheHeadInvitesTheOtherAsync)
                .Then(TheOtherIsAsked_Times, 1)
                .And(TheHeadIsTold_, Game18NConstString.CannotSendInvite)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task InvitingTheSamePlayerAfterTheCooldownAsksAgain()
        {
            await new Spec("Inviting the same player after the cooldown asks again")
                .WhenAsync(TheHeadInvitesTheOtherAsync)
                .And(TheCooldownPasses)
                .AndAsync(TheHeadInvitesTheOtherAsync)
                .Then(TheOtherIsAsked_Times, 2)
                .ExecuteAsync();
        }

        private void TheOtherBlacklistedTheHead() =>
            _blacklistHub.Setup(s => s.GetBlacklistedAsync(_otherId))
                .ReturnsAsync(new List<CharacterRelationStatus> { new() { CharacterId = _head.Character.CharacterId } });

        private Task TheHeadInvitesTheOtherAsync() => InviteAsync(_head, _otherName);

        private void TheCooldownPasses() => World.Clock.Advance(Duration.FromSeconds(6));

        private void TheHeadIsTold_(Game18NConstString message) => Assert.AreEqual(message, LastInfo(_head));

        private void TheOtherIsAsked_Times(int times) =>
            Assert.AreEqual(times, _other.LastPackets.OfType<Dlgi2Packet>().Count());

        [TestMethod]
        public async Task JoiningIsAnnouncedWhenTheInviterLeavesMeanwhile()
        {
            await InviteAsync(_head, _other.Character.Name);
            _familyService.Setup(s => s.AddMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()))
                .Returns(async () =>
                {
                    await _head.ClearPlayerEntityAsync();
                    return FamilyMemberAddition.Added;
                });

            await AnswerAsync(FamilyInviteAnswerType.Accept);

            Assert.AreEqual(_otherName, ((FamilyChangedData)_published.Single()).JoinedCharacterName);
        }

        [TestMethod]
        public async Task AcceptingAnInvitationJoinsTheFamily()
        {
            await InviteAsync(_head, _other.Character.Name);

            await AnswerAsync(FamilyInviteAnswerType.Accept);

            var inviterId = _head.Character.CharacterId;
            _familyService.Verify(s => s.AddMemberAsync(FamilyId, inviterId, _otherId), Times.Once);
            var changed = (FamilyChangedData)_published.Single();
            CollectionAssert.AreEqual(new[] { _other.Character.CharacterId }, changed.CharacterIds);
            Assert.AreEqual(_other.Character.Name, changed.JoinedCharacterName);
        }

        [TestMethod]
        public async Task AJoinTheMasterRefusesReloadsTheInvitersFamilyAndAnnouncesNoJoin()
        {
            _familyService.Setup(s => s.AddMemberAsync(FamilyId, It.IsAny<long>(), _otherId)).ReturnsAsync(FamilyMemberAddition.NotAdded);
            await InviteAsync(_head, _other.Character.Name);

            await AnswerAsync(FamilyInviteAnswerType.Accept);

            var reload = (FamilyChangedData)_published.Single();
            Assert.IsNull(reload.JoinedCharacterName);
            CollectionAssert.AreEqual(new[] { _head.Character.CharacterId }, reload.CharacterIds);
        }

        [TestMethod]
        public async Task AFamilyThatFilledUpMeanwhileTellsTheInvitee()
        {
            _familyService.Setup(s => s.AddMemberAsync(FamilyId, It.IsAny<long>(), _otherId)).ReturnsAsync(FamilyMemberAddition.FamilyFull);
            await InviteAsync(_head, _other.Character.Name);

            await AnswerAsync(FamilyInviteAnswerType.Accept);

            Assert.AreEqual(Game18NConstString.FamilyReachedMaxCapacity, LastInfo(_other));
            Assert.AreEqual(0, _published.Count);
        }

        [TestMethod]
        public async Task AnInvitationDoesNotFollowTheInviterIntoAnotherFamily()
        {
            await InviteAsync(_head, _other.Character.Name);
            var otherFamily = Family((_head.Character.CharacterId, FamilyAuthority.Head));
            otherFamily.FamilyId = FamilyId + 1;
            _head.Character.Family = otherFamily;

            await AnswerAsync(FamilyInviteAnswerType.Accept);

            _familyService.Verify(s => s.AddMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task AnInvitationLapsesWhenTheInviterLosesTheRightToInvite()
        {
            await InviteAsync(_head, _other.Character.Name);
            _head.Character.Family = Family((_head.Character.CharacterId, FamilyAuthority.Member));

            await AnswerAsync(FamilyInviteAnswerType.Accept);

            _familyService.Verify(s => s.AddMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task AnsweringWithoutAnInvitationDoesNothing()
        {
            await AnswerAsync(FamilyInviteAnswerType.Accept);

            _familyService.Verify(s => s.AddMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task DecliningTellsTheInviter()
        {
            await InviteAsync(_head, _other.Character.Name);
            _head.LastPackets.Clear();

            await AnswerAsync(FamilyInviteAnswerType.Decline);

            Assert.AreEqual(Game18NConstString.PlayerRefusedFamilyInvite, LastInfo(_head));
            _familyService.Verify(s => s.AddMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task TheHeadCannotLeave()
        {
            await World.Create<FamilyLeavePacketHandler>().ExecuteAsync(new FamilyLeavePacket(), _head);

            Assert.AreEqual(Game18NConstString.FamilyHeadCanNotLeave, LastInfo(_head));
            _familyService.Verify(s => s.RemoveMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task AMemberLeaves()
        {
            _other.Character.Family = Family((_head.Character.CharacterId, FamilyAuthority.Head), (_other.Character.CharacterId, FamilyAuthority.Member));

            await World.Create<FamilyLeavePacketHandler>().ExecuteAsync(new FamilyLeavePacket(), _other);
            await World.Create<FamilyLeavePacketHandler>().ExecuteAsync(new FamilyLeavePacket(), _other);

            _familyService.Verify(s => s.RemoveMemberAsync(FamilyId, _otherId, _otherId), Times.Once);
            Assert.AreEqual(Game18NConstString.LeftFamily, LastInfo(_other));
            Assert.AreEqual(FamilyId, ((FamilyChangedData)_published.Single()).FamilyId);
        }

        [TestMethod]
        public async Task LeavingIsAskedFirst()
        {
            _other.Character.Family = Family((_head.Character.CharacterId, FamilyAuthority.Head), (_other.Character.CharacterId, FamilyAuthority.Member));

            await World.Create<FamilyLeavePacketHandler>().ExecuteAsync(new FamilyLeavePacket(), _other);

            PacketAssert.AreEqual(new QnaiPacket { YesPacket = new FamilyLeavePacket(), Question = Game18NConstString.LeaveFamilyQuestion },
                _other.LastPackets.OfType<QnaiPacket>().Single());
            _familyService.Verify(s => s.RemoveMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task AnOldQuestionIsAskedAgain()
        {
            _other.Character.Family = Family((_head.Character.CharacterId, FamilyAuthority.Head), (_other.Character.CharacterId, FamilyAuthority.Member));

            await World.Create<FamilyLeavePacketHandler>().ExecuteAsync(new FamilyLeavePacket(), _other);
            World.Clock.AdvanceSeconds(31);
            await World.Create<FamilyLeavePacketHandler>().ExecuteAsync(new FamilyLeavePacket(), _other);

            _familyService.Verify(s => s.RemoveMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task SomeoneStillWaitingIsNotInvited()
        {
            _familyService.Setup(s => s.IsWaitingAsync(_otherId)).ReturnsAsync(true);

            await InviteAsync(_head, _other.Character.Name);

            Assert.AreEqual(Game18NConstString.PlayerCanNotJoinFamilyYet, LastInfo(_head));
            Assert.IsFalse(_other.LastPackets.OfType<Dlgi2Packet>().Any());
        }

        [TestMethod]
        public async Task TheInviterIsToldWhenTheMasterStillMakesThePlayerWait()
        {
            _familyService.Setup(s => s.AddMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()))
                .ReturnsAsync(FamilyMemberAddition.StillWaiting);

            await InviteAsync(_head, _other.Character.Name);
            await AnswerAsync(FamilyInviteAnswerType.Accept);

            Assert.AreEqual(Game18NConstString.PlayerCanNotJoinFamilyYet, LastInfo(_head));
            Assert.AreEqual(0, _published.Count);
        }

        [TestMethod]
        public async Task ALeaveTheMasterRefusesReloadsTheFamilyAndSaysNothing()
        {
            _other.Character.Family = Family((_head.Character.CharacterId, FamilyAuthority.Head), (_other.Character.CharacterId, FamilyAuthority.Member));
            _familyService.Setup(s => s.RemoveMemberAsync(FamilyId, It.IsAny<long>(), _otherId)).ReturnsAsync(false);

            await World.Create<FamilyLeavePacketHandler>().ExecuteAsync(new FamilyLeavePacket(), _other);
            await World.Create<FamilyLeavePacketHandler>().ExecuteAsync(new FamilyLeavePacket(), _other);

            Assert.IsNull(LastInfo(_other));
            var reload = (FamilyChangedData)_published.Single();
            Assert.AreEqual(FamilyId, reload.FamilyId);
            CollectionAssert.AreEqual(new[] { _otherId }, reload.CharacterIds);
        }

        private Task DismissAsync(FamilyAuthority actor, FamilyAuthority target)
        {
            _head.Character.Family = Family((_head.Character.CharacterId, actor), (_other.Character.CharacterId, target));
            _familyService.Setup(s => s.FindMemberAsync(It.IsAny<NosCore.GameObject.Services.FamilyService.Family>(), _otherName, It.IsAny<NosCore.Shared.Enumerations.RegionType>()))
                .ReturnsAsync(new CharacterDto { CharacterId = _other.Character.CharacterId, Name = _other.Character.Name });
            return World.Create<FamilyDismissPacketHandler>()
                .ExecuteAsync(new FamilyDismissPacket { CharacterName = _other.Character.Name }, _head);
        }

        [TestMethod]
        [DataRow(FamilyAuthority.Head, FamilyAuthority.Assistant)]
        [DataRow(FamilyAuthority.Head, FamilyAuthority.Member)]
        [DataRow(FamilyAuthority.Assistant, FamilyAuthority.Manager)]
        [DataRow(FamilyAuthority.Assistant, FamilyAuthority.Member)]
        public async Task HigherRanksDismissLowerOnes(FamilyAuthority actor, FamilyAuthority target)
        {
            await DismissAsync(actor, target);

            var actorId = _head.Character.CharacterId;
            _familyService.Verify(s => s.RemoveMemberAsync(FamilyId, actorId, _otherId), Times.Once);
            CollectionAssert.AreEqual(new[] { _other.Character.CharacterId }, ((FamilyChangedData)_published.Single()).CharacterIds);
        }

        [TestMethod]
        [DataRow(FamilyAuthority.Assistant, FamilyAuthority.Head)]
        [DataRow(FamilyAuthority.Assistant, FamilyAuthority.Assistant)]
        public async Task NobodyDismissesTheirOwnRankOrAbove(FamilyAuthority actor, FamilyAuthority target)
        {
            await DismissAsync(actor, target);

            Assert.AreEqual(Game18NConstString.CanNotDismissedDeputy, LastInfo(_head));
            _familyService.Verify(s => s.RemoveMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        [DataRow(FamilyAuthority.Manager)]
        [DataRow(FamilyAuthority.Member)]
        public async Task OnlyTheHeadAndAssistantsDismiss(FamilyAuthority actor)
        {
            await DismissAsync(actor, FamilyAuthority.Member);

            Assert.AreEqual(Game18NConstString.NotAuthorizedToAcceptFamily, LastInfo(_head));
            _familyService.Verify(s => s.RemoveMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task DismissingSomeoneOutsideTheFamilyNamesThemAsNotFound()
        {
            _familyService.Setup(s => s.FindMemberAsync(It.IsAny<NosCore.GameObject.Services.FamilyService.Family>(), _otherName, It.IsAny<NosCore.Shared.Enumerations.RegionType>()))
                .ReturnsAsync(new CharacterDto { CharacterId = _otherId, Name = _otherName });

            await World.Create<FamilyDismissPacketHandler>()
                .ExecuteAsync(new FamilyDismissPacket { CharacterName = _otherName }, _head);

            var refusal = _head.LastPackets.OfType<Infoi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.CanNotFind, refusal.Message);
            CollectionAssert.AreEqual(new object[] { _otherName }, refusal.Game18NArguments.ToArray());
            _familyService.Verify(s => s.RemoveMemberAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        public async Task DismissingWithoutANameDoesNothing()
        {
            await World.Create<FamilyDismissPacketHandler>()
                .ExecuteAsync(new FamilyDismissPacket { CharacterName = " " }, _head);

            Assert.IsNull(LastInfo(_head));
            _familyService.Verify(s => s.FindMemberAsync(It.IsAny<NosCore.GameObject.Services.FamilyService.Family>(), It.IsAny<string>(), It.IsAny<NosCore.Shared.Enumerations.RegionType>()), Times.Never);
        }

        [TestMethod]
        public async Task ADismissTheMasterRefusesReloadsTheDismissersFamily()
        {
            _familyService.Setup(s => s.RemoveMemberAsync(FamilyId, It.IsAny<long>(), _otherId)).ReturnsAsync(false);

            await DismissAsync(FamilyAuthority.Head, FamilyAuthority.Member);

            Assert.IsNull(LastInfo(_head));
            CollectionAssert.AreEqual(new[] { _head.Character.CharacterId }, ((FamilyChangedData)_published.Single()).CharacterIds);
        }
    }
}
