//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.PacketHandlers.Command;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    // The new mate's rules are tested on MateService; these check what the command asks of it.
    [TestClass]
    public class MateCommandPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IMateService> Mates;
        private long CharacterId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            CharacterId = Session.Character.VisualId;
            Mates = World.Freeze<Mock<IMateService>>();
        }

        [TestMethod]
        public async Task TheMateIsGivenAtTheLevelAsked()
        {
            await World.Create<MateCommandPacketHandler>().ExecuteAsync(
                new MateCommandPacket { VNum = 317, MateType = MateType.Partner, Level = 30 }, Session);

            Mates.Verify(s => s.GiveAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == CharacterId), 317, MateType.Partner, 30),
                Times.Once);
        }

        [TestMethod]
        public async Task AMateWithoutALevelStartsAtOne()
        {
            await World.Create<MateCommandPacketHandler>().ExecuteAsync(new MateCommandPacket { VNum = 417, MateType = MateType.Pet }, Session);

            Mates.Verify(s => s.GiveAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == CharacterId), 417, MateType.Pet, 1),
                Times.Once);
        }
    }
}
