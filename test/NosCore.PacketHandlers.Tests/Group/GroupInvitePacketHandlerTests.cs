//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.Networking.SessionGroup;
using NosCore.PacketHandlers.Group;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Group
{
    [TestClass]
    public class GroupInvitePacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private ClientSession TargetSession;
        private Mock<NosCore.GameObject.Services.GroupService.IGroupInviteService> Invites;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Invites = World.Freeze<Mock<NosCore.GameObject.Services.GroupService.IGroupInviteService>>();
            Session = await World.CreateSessionAsync();
            TargetSession = await World.CreateSessionAsync();
            foreach (var session in new[] { Session, TargetSession })
            {
                var groupFactory = new Mock<ISessionGroupFactory>();
                groupFactory.Setup(x => x.Create()).Returns(new Mock<ISessionGroup>().Object);
                session.Character.Group = new NosCore.GameObject.Services.GroupService.Group(GroupType.Group, groupFactory.Object);
                session.Character.Group.JoinGroup(session.Character);
            }
        }

        [TestMethod]
        public async Task TypingAConnectedNameInvitesThatPlayer()
        {
            await new Spec("Typing a connected player's name invites them to the party")
                .WhenAsync(Inviting_, (string?)null)
                .Then(TheTargetShouldBeAskedToJoin)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyIsInvitedWhileTrading()
        {
            await new Spec("The invitation is refused while the sender is trading")
                .Given(TheSenderIsInAShop)
                .WhenAsync(Inviting_, (string?)null)
                .Then(TheTargetShouldNotBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownNameIsAnswered()
        {
            await new Spec("A name nobody connected has is answered with the client's own text")
                .WhenAsync(Inviting_, "Nobody")
                .Then(TheSenderShouldBeToldTheCharacterIsUnknown)
                .And(TheTargetShouldNotBeAsked)
                .ExecuteAsync();
        }

        private void TheSenderIsInAShop() => Session.Character.Occupation = OccupationState.KeepingShop;

        private Task Inviting_(string? name) =>
            World.Create<GroupInvitePacketHandler>().ExecuteAsync(
                new GroupInvitePacket { CharacterName = name ?? TargetSession.Character.Name }, Session);

        private void TheTargetShouldBeAskedToJoin()
        {
            var senderId = Session.Character.VisualId;
            var targetId = TargetSession.Character.VisualId;
            Invites.Verify(i => i.InviteAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == senderId),
                It.Is<PlayerComponentBundle>(c => c.VisualId == targetId)), Times.Once);
        }

        private void TheSenderShouldBeToldTheCharacterIsUnknown() =>
            Assert.AreEqual(Game18NConstString.UnknownCharacter, Session.LastPackets.OfType<InfoiPacket>().Last().Message);

        private void TheTargetShouldNotBeAsked() =>
            Invites.Verify(i => i.InviteAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<PlayerComponentBundle>()), Times.Never);
    }
}
