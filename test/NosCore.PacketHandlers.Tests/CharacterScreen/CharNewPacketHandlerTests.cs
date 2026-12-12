//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.PacketHandlers.CharacterScreen;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.CharacterScreen
{
    // The rules are tested on CharacterCreationService; these check what the packet asks of it.
    [TestClass]
    public class CharNewPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<ICharacterCreationService> Creation;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Creation = World.Freeze<Mock<ICharacterCreationService>>();
        }

        [TestMethod]
        public async Task TheNewCharacterIsAskedForAsTyped()
        {
            await World.Create<CharNewPacketHandler>().ExecuteAsync(new CharNewPacket
            {
                Name = "Newcomer",
                Slot = 2,
                Gender = GenderType.Female,
                HairStyle = HairStyleType.HairStyleB,
                HairColor = HairColorType.DarkPurple,
                TargetClass = CharacterClassType.Archer
            }, Session);

            Creation.Verify(s => s.CreateAsync(Session, new CharacterCreationRequest("Newcomer", 2, CharacterClassType.Archer,
                GenderType.Female, HairStyleType.HairStyleB, HairColorType.DarkPurple)), Times.Once);
        }

        [TestMethod]
        public async Task ACharacterWithoutAClassIsAnAdventurer()
        {
            await World.Create<CharNewPacketHandler>().ExecuteAsync(new CharNewPacket { Name = "Newcomer" }, Session);

            Creation.Verify(s => s.CreateAsync(Session,
                It.Is<CharacterCreationRequest>(r => r.Class == CharacterClassType.Adventurer)), Times.Once);
        }
    }
}
