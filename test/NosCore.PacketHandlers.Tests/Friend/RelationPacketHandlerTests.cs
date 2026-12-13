//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.FriendService;
using NosCore.PacketHandlers.Friend;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Friend
{
    // The rules are tested on FriendRequestService and BlacklistRequestService; these check what each packet asks of them.
    [TestClass]
    public class RelationPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IFriendRequestService> Friends;
        private Mock<IBlacklistRequestService> Blacklist;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Friends = World.Freeze<Mock<IFriendRequestService>>();
            Blacklist = World.Freeze<Mock<IBlacklistRequestService>>();
        }

        [TestMethod]
        public async Task AFriendAnswerIsHandedOverAsSent()
        {
            var packet = new FinsPacket { CharacterId = 7, Type = FinsPacketType.Accepted };

            await World.Create<FinsPacketHandler>().ExecuteAsync(packet, Session);

            Friends.Verify(s => s.RequestAsync(Session, packet), Times.Once);
        }

        [TestMethod]
        public async Task TheFriendCommandInvitesByName()
        {
            await World.Create<FlCommandPacketHandler>().ExecuteAsync(new FlCommandPacket { CharacterName = "Someone" }, Session);

            Friends.Verify(s => s.InviteAsync(Session, "Someone"), Times.Once);
        }

        [TestMethod]
        public async Task TheFriendCommandWithoutANameInvitesAnEmptyName()
        {
            await World.Create<FlCommandPacketHandler>().ExecuteAsync(new FlCommandPacket(), Session);

            Friends.Verify(s => s.InviteAsync(Session, string.Empty), Times.Once);
        }

        [TestMethod]
        public async Task TheFriendWindowInvitesByName()
        {
            await World.Create<FriendInvitePacketHandler>().ExecuteAsync(new FriendInvitePacket { CharacterName = "Someone" }, Session);

            Friends.Verify(s => s.InviteAsync(Session, "Someone"), Times.Once);
        }

        [TestMethod]
        public async Task DeletingAFriendNamesTheCharacter()
        {
            await World.Create<FdelPacketHandler>().ExecuteAsync(new FdelPacket { CharacterId = 7 }, Session);

            Friends.Verify(s => s.DeleteAsync(Session, 7), Times.Once);
        }

        [TestMethod]
        public async Task TheBlacklistCommandBlocksByName()
        {
            await World.Create<BlPacketHandler>().ExecuteAsync(new BlPacket { CharacterName = "Someone" }, Session);

            Blacklist.Verify(s => s.BlacklistAsync(Session, "Someone"), Times.Once);
        }

        [TestMethod]
        public async Task BlockingIsHandedOverAsSent()
        {
            var packet = new BlInsPacket { CharacterId = 7 };

            await World.Create<BlInsPackettHandler>().ExecuteAsync(packet, Session);

            Blacklist.Verify(s => s.BlacklistAsync(Session, packet), Times.Once);
        }

        [TestMethod]
        public async Task UnblockingNamesTheCharacter()
        {
            await World.Create<BlDelPacketHandler>().ExecuteAsync(new BlDelPacket { CharacterId = 7 }, Session);

            Blacklist.Verify(s => s.UnblacklistAsync(Session, 7), Times.Once);
        }
    }
}
