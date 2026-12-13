//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.PacketHandlers.Inventory;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Inventory
{
    [TestClass]
    public class GetPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IMapItemPickUpService> PickUp;
        private readonly GetPacket Packet = new() { PickerType = VisualType.Player, VisualId = 1 };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            PickUp = World.Freeze<Mock<IMapItemPickUpService>>();
        }

        [TestMethod]
        public async Task APickUpIsHandedToThePickUpService()
        {
            await new Spec("A pick-up is handed to the pick-up service")
                .WhenAsync(TheCharacterPicksUpAnItem)
                .Then(ThePickUpServiceReceivesIt)
                .ExecuteAsync();
        }

        private Task TheCharacterPicksUpAnItem() => World.Create<GetPacketHandler>().ExecuteAsync(Packet, Session);

        private void ThePickUpServiceReceivesIt() =>
            PickUp.Verify(s => s.PickUpAsync(It.IsAny<ClientSession>(), Packet), Times.Once);
    }
}
