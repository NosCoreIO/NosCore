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
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.CharacterScreen
{
    [TestClass]
    public class CharRenPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<ICharacterRenameService> CharacterRenameService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            CharacterRenameService = World.Freeze<Mock<ICharacterRenameService>>();
        }

        [TestMethod]
        public async Task CharRenIsHandedToTheCharacterRenameService()
        {
            await new Spec("A rename packet hands its slot and name to the character rename service")
                .WhenAsync(RenamingTheSecondSlot)
                .Then(TheCharacterRenameServiceShouldRenameIt)
                .ExecuteAsync();
        }

        private Task RenamingTheSecondSlot() =>
            World.Create<CharRenPacketHandler>().ExecuteAsync(
                new CharRenamePacket { Slot = 2, Name = "NewName" }, Session);

        private void TheCharacterRenameServiceShouldRenameIt() =>
            CharacterRenameService.Verify(s => s.RenameAsync(Session, 2, "NewName"), Times.Once);
    }
}
