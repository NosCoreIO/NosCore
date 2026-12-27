//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Chats;
using System.Linq;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.Enumerations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.PacketHandlers.Command;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class SizePacketHandlerTests
    {
        private TestWorld World;
        private SizePacketHandler Handler;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Handler = World.Create<SizePacketHandler>();
        }

        [TestMethod]
        public async Task SizeOnPlayerShouldChangePlayerSize()
        {
            await new Spec("Size on player should change player size")
                .Given(CharacterIsOnMap)
                .WhenAsync(ExecutingSizeCommandOnPlayer_, 20)
                .Then(PlayerSizeShouldBe_, 20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SizeOnUnknownVisualTypeShouldShowTheHelp()
        {
            await new Spec("Size on unknown visual type should show the help")
                .Given(CharacterIsOnMap)
                .WhenAsync(ExecutingSizeCommandWithUnknownVisualType)
                .Then(TheHelpShouldBeShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SizeOnNonExistentEntityShouldSayItIsNotFound()
        {
            await new Spec("Size on non existent entity should say it is not found")
                .Given(CharacterIsOnMap)
                .WhenAsync(ExecutingSizeCommandOnNonExistentNpc)
                .Then(ItShouldNotBeFound)
                .ExecuteAsync();
        }

        private void CharacterIsOnMap()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
            Session.LastPackets.Clear();
        }

        private async Task ExecutingSizeCommandOnPlayer_(int newSize)
        {
            await Handler.ExecuteAsync(new SizePacket
            {
                VisualType = VisualType.Player,
                VisualId = Session.Character.CharacterId,
                Size = (byte)newSize
            }, Session);
        }

        private async Task ExecutingSizeCommandWithUnknownVisualType()
        {
            await Handler.ExecuteAsync(new SizePacket
            {
                VisualType = unchecked((VisualType)99),
                VisualId = 1,
                Size = 20
            }, Session);
        }

        private async Task ExecutingSizeCommandOnNonExistentNpc()
        {
            await Handler.ExecuteAsync(new SizePacket
            {
                VisualType = VisualType.Npc,
                VisualId = 999999,
                Size = 20
            }, Session);
        }

        private void PlayerSizeShouldBe_(int expectedSize)
        {
            Assert.AreEqual((byte)expectedSize, Session.Character.Size);
        }

        private void TheHelpShouldBeShown() =>
            Assert.AreEqual(new SizePacket().Help(), Session.LastPackets.OfType<SayPacket>().Single().Message);

        private void ItShouldNotBeFound() =>
            Assert.AreEqual(Game18NConstString.CanNotFind, Session.LastPackets.OfType<Infoi2Packet>().Single().Message);
    }
}
