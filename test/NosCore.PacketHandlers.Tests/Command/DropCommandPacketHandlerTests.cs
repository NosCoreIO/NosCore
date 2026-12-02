//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.PacketHandlers.Command;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class DropCommandPacketHandlerTests
    {
        private TestWorld World;
        private DropCommandPacketHandler Handler;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Handler = World.Create<DropCommandPacketHandler>();
        }

        [TestMethod]
        public async Task TheItemLiesAtTheGameMastersFeetForAnyone()
        {
            await new Spec("The item lies at the game master's feet for anyone to take")
                .WhenAsync(Dropping_, (short)1012)
                .Then(OneItem_ShouldLieAtTheGameMastersFeet, (short)1012)
                .And(ItsDropShouldNameNoOwner)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownItemShowsAnError()
        {
            await new Spec("An unknown item shows the item does not exist")
                .WhenAsync(Dropping_, (short)9999)
                .Then(ShouldReceiveItemDoesNotExist)
                .And(NothingShouldLieOnTheGround)
                .ExecuteAsync();
        }

        private Task Dropping_(short vnum) => Handler.ExecuteAsync(new DropCommandPacket { VNum = vnum }, Session);

        private void OneItem_ShouldLieAtTheGameMastersFeet(short vnum)
        {
            var item = Session.Character.MapInstance.GetMapItemBundles().Single();
            Assert.AreEqual((vnum, (short)1, Session.Character.PositionX, Session.Character.PositionY),
                (item.VNum, item.Amount, item.PositionX, item.PositionY));
        }

        private void ItsDropShouldNameNoOwner() =>
            Assert.IsNull(Session.Character.MapInstance.LastPackets.OfType<DropPacket>().Single().OwnerId);

        private void ShouldReceiveItemDoesNotExist() =>
            Assert.AreEqual(Game18NConstString.ItemDoesNotExist, Session.LastPackets.OfType<MsgiPacket>().Single().Message);

        private void NothingShouldLieOnTheGround() =>
            Assert.IsFalse(Session.Character.MapInstance.GetMapItemBundles().Any());
    }
}
