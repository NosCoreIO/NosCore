//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MallService;
using NosCore.PacketHandlers.Shops;
using NosCore.Tests.Shared;
using MallPacket = NosCore.Packets.ClientPackets.UI.MallPacket;

namespace NosCore.PacketHandlers.Tests.Shops
{
    // Delivery is tested on MallDeliveryService (MallDeliveryServiceTests, MallParcelArrivalTests).
    [TestClass]
    public class MallPacketHandlerTests
    {
        [TestMethod]
        [DataRow((byte)0)]
        [DataRow((byte)50)]
        [DataRow((byte)255)]
        public async Task EveryMallPacketAsksForThePendingItemsWhateverItsValue(byte value)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var characterId = session.Character.CharacterId;
            var delivery = world.Freeze<Mock<IMallDeliveryService>>();

            await world.Create<MallPacketHandler>().ExecuteAsync(MallPacketWith(value), session);

            delivery.Verify(s => s.DeliverPendingAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == characterId)), Times.Once);
        }

        // The packet's only field is read through its type, so this compiles whatever the field is named.
        private static MallPacket MallPacketWith(byte value)
        {
            var packet = new MallPacket();
            typeof(MallPacket).GetProperties().Single(p => p.PropertyType == typeof(byte)).SetValue(packet, value);
            return packet;
        }
    }
}
