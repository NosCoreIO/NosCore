//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RaidService;
using NosCore.PacketHandlers.Raid;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Raid
{
    [TestClass]
    public class ReinvitePacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IRaidTeamService> Raids;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Raids = World.Freeze<Mock<IRaidTeamService>>();
        }

        [TestMethod]
        public async Task AnsweringYesAsksTheServiceToReinvite()
        {
            await new Spec("Agreeing to invite the last team again is passed to the raid service")
                .WhenAsync(AgreeingAsync)
                .Then(TheLastTeamIsReinvited)
                .ExecuteAsync();
        }

        private Task AgreeingAsync() => World.Create<ReinvitePacketHandler>().ExecuteAsync(new ReinvitePacket(), Session);

        private void TheLastTeamIsReinvited() => Raids.Verify(s => s.ReinviteAsync(Session), Times.Once);
    }
}
