//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.PacketHandlers.Command;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class SetHairColorPacketHandlerTests
    {
        private TestWorld World;
        private SetHairColorPacketHandler Handler;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(1);
            Handler = World.Create<SetHairColorPacketHandler>();
        }

        [TestMethod]
        public async Task ValidHairColorShouldBeApplied()
        {
            await new Spec("Valid hair color should be applied")
                .WhenAsync(SettingHairColor_, (int)(byte)HairColorType.Black)
                .Then(HairColorShouldBe_, (int)(byte)HairColorType.Black)
                .And(EqShouldBeSent)
                .ExecuteAsync();
        }

        private Task SettingHairColor_(int value) =>
            Handler.ExecuteAsync(new SetHairColorPacket { Color = (HairColorType)value }, Session);

        private void HairColorShouldBe_(int value) =>
            Assert.AreEqual((HairColorType)value, Session.Character.HairColor);

        private void EqShouldBeSent() =>
            Assert.IsTrue(Session.LastPackets.OfType<EqPacket>().Any());
    }
}
