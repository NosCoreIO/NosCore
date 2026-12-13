//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.PacketHandlers.Group;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Group
{
    // The rules are tested on GroupInviteService and ReturnPointShareService; these check which one each answer reaches.
    [TestClass]
    public class PJoinPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private ClientSession Target;
        private Mock<IGroupInviteService> Invites;
        private Mock<IReturnPointShareService> Shares;
        private PjoinPacketHandler Handler;
        private long SessionId;
        private long TargetId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Target = await World.CreateSessionAsync();
            Invites = World.Freeze<Mock<IGroupInviteService>>();
            Shares = World.Freeze<Mock<IReturnPointShareService>>();
            Handler = World.Create<PjoinPacketHandler>();
            SessionId = Session.Character.VisualId;
            TargetId = Target.Character.VisualId;
        }

        private Task SendAsync(GroupRequestType type, long characterId) =>
            Handler.ExecuteAsync(new PjoinPacket { RequestType = type, CharacterId = characterId }, Session);

        private Task SendAsync(GroupRequestType type) => SendAsync(type, TargetId);

        [TestMethod]
        [DataRow(GroupRequestType.Invited)]
        [DataRow(GroupRequestType.Requested)]
        public async Task AnInvitationGoesToTheInviteService(GroupRequestType type)
        {
            await SendAsync(type);

            Invites.Verify(s => s.InviteAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == SessionId), It.Is<PlayerComponentBundle>(c => c.VisualId == TargetId)), Times.Once);
        }

        [TestMethod]
        public async Task AcceptingAnInvitationJoinsTheInviter()
        {
            await SendAsync(GroupRequestType.Accepted);

            Invites.Verify(s => s.AcceptAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == SessionId), It.Is<PlayerComponentBundle>(c => c.VisualId == TargetId)), Times.Once);
        }

        [TestMethod]
        public async Task DecliningAnInvitationAnswersTheInviter()
        {
            await SendAsync(GroupRequestType.Declined);

            Invites.Verify(s => s.DeclineAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == SessionId), It.Is<PlayerComponentBundle>(c => c.VisualId == TargetId)), Times.Once);
        }

        [TestMethod]
        public async Task SharingNeedsNoTarget()
        {
            await SendAsync(GroupRequestType.Sharing, 0);

            Shares.Verify(s => s.ShareAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == SessionId)), Times.Once);
        }

        [TestMethod]
        public async Task TakingASharedPointGoesToTheShareService()
        {
            await SendAsync(GroupRequestType.AcceptedShare);

            Shares.Verify(s => s.AcceptAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == SessionId), It.Is<PlayerComponentBundle>(c => c.VisualId == TargetId)), Times.Once);
        }

        [TestMethod]
        public async Task RefusingASharedPointGoesToTheShareService()
        {
            await SendAsync(GroupRequestType.DeclinedShare);

            Shares.Verify(s => s.DeclineAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == SessionId), It.Is<PlayerComponentBundle>(c => c.VisualId == TargetId)), Times.Once);
        }

        [TestMethod]
        public async Task AnAnswerToSomeoneOfflineReachesNoService()
        {
            await SendAsync(GroupRequestType.Invited, 999_999L);

            Invites.VerifyNoOtherCalls();
            Shares.VerifyNoOtherCalls();
        }
    }
}
