//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.RainbowBattle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RainbowBattleService;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.RainbowBattle
{
    [TestClass]
    public class RainbowBattleGuriHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IRainbowBattleService> RainbowBattle;
        private RainbowBattleGuriHandler Handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            RainbowBattle = World.Freeze<Mock<IRainbowBattleService>>();
            Handler = World.Create<RainbowBattleGuriHandler>();
        }

        private bool IsThePlayer(PlayerComponentBundle player) => player.CharacterId == Session.Character.CharacterId;

        private Task SendAsync(GuriPacket packet) => Handler.Handle(new GuriPacketReceivedEvent(Session, packet));

        [TestMethod]
        public async Task TheSignUpAnswerRegistersThePlayer()
        {
            await SendAsync(new GuriPacket { Type = GuriPacketType.RainbowBattleRegistration });

            RainbowBattle.Verify(s => s.RegisterAsync(Session), Times.Once);
        }

        [TestMethod]
        public async Task AFullCaptureBarCompletesTheCaptureOfThatCrystal()
        {
            await SendAsync(new GuriPacket { Type = GuriPacketType.RainbowBattleCapture, Argument = 4 });

            RainbowBattle.Verify(s => s.CompleteCaptureAsync(It.Is<PlayerComponentBundle>(p => IsThePlayer(p)), 4), Times.Once);
        }

        [TestMethod]
        public async Task ACaptureBarWithoutACrystalDoesNothing()
        {
            await SendAsync(new GuriPacket { Type = GuriPacketType.RainbowBattleCapture });

            RainbowBattle.Verify(s => s.CompleteCaptureAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task AFullRescueBarFreesThatTeammate()
        {
            await SendAsync(new GuriPacket { Type = GuriPacketType.RainbowBattleUnfreeze, VisualId = 42 });

            RainbowBattle.Verify(s => s.CompleteRescueAsync(It.Is<PlayerComponentBundle>(p => IsThePlayer(p)), 42), Times.Once);
        }

        [TestMethod]
        public async Task ARescueBarWithoutATeammateDoesNothing()
        {
            await SendAsync(new GuriPacket { Type = GuriPacketType.RainbowBattleUnfreeze });

            RainbowBattle.Verify(s => s.CompleteRescueAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>()), Times.Never);
        }
    }
}
