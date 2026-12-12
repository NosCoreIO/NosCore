//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.PacketHandlers.Game;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Game
{
    [TestClass]
    public class GopPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<ICharacterOptionService> Options;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Options = World.Freeze<Mock<ICharacterOptionService>>();
        }

        [TestMethod]
        public async Task TheOptionAndItsBoxStateArePassedOn()
        {
            await new Spec("The option and the state of its box are passed on as sent")
                .WhenAsync(Ticking_, GopPacketType.ExchangeBlocked)
                .Then(TheServiceSets_, GopPacketType.ExchangeBlocked)
                .ExecuteAsync();
        }

        private Task Ticking_(GopPacketType option) =>
            World.Create<GopPacketHandler>().ExecuteAsync(new GopPacket { Option = option, IsActive = true }, Session);

        private void TheServiceSets_(GopPacketType option) =>
            Options.Verify(s => s.SetAsync(Session, option, true), Times.Once);
    }
}
