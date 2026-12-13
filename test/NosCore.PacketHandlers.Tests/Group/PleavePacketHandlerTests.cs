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
using NosCore.Packets.ClientPackets.Groups;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Group
{
    [TestClass]
    public class PleavePacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IGroupLeaveService> Leave;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Leave = World.Freeze<Mock<IGroupLeaveService>>();
        }

        [TestMethod]
        public async Task PleaveLeavesTheGroup()
        {
            var characterId = Session.Character.VisualId;

            await World.Create<PleavePacketHandler>().ExecuteAsync(new PleavePacket(), Session);

            Leave.Verify(l => l.LeaveAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == characterId)), Times.Once);
        }

        [TestMethod]
        public async Task PleaveDoesNotTakeAMemberOutOfARaidTeam()
        {
            Session.Character.Group.Raid = new NosCore.GameObject.Services.ScriptedInstanceService.ScriptedInstance();

            await World.Create<PleavePacketHandler>().ExecuteAsync(new PleavePacket(), Session);

            Leave.Verify(l => l.LeaveAsync(It.IsAny<PlayerComponentBundle>()), Times.Never);
        }
    }
}
