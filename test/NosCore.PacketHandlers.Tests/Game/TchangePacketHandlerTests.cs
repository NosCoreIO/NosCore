//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.TattooSwitchService;
using NosCore.PacketHandlers.Game;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests.Game
{
    [TestClass]
    public class TchangePacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<ITattooSwitchService> Tattoos;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Tattoos = World.Freeze<Mock<ITattooSwitchService>>();
            Session.LastPackets.Clear();
        }

        private Task SwitchingAsync() => World.Create<TchangePacketHandler>().ExecuteAsync(new TchangePacket
        {
            Type = TattooChangeType.Skill,
            TattooVNum = 1500,
            Choice = 3,
        }, Session);

        [TestMethod]
        public async Task TheSwitchIsAskedOfTheTattooServiceAndItsPacketsSent()
        {
            var character = Session.Character;
            var answer = new GuriPacket();
            Tattoos.Setup(t => t.SwitchAsync(character, TattooChangeType.Skill, 1500, 3))
                .ReturnsAsync(new List<IPacket> { answer });

            await SwitchingAsync();

            Assert.AreSame(answer, Session.LastPackets.OfType<GuriPacket>().Single());
        }

        [TestMethod]
        public async Task ARefusedSwitchSendsNothing()
        {
            Tattoos.Setup(t => t.SwitchAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<TattooChangeType>(),
                It.IsAny<short>(), It.IsAny<short?>())).ReturnsAsync(new List<IPacket>());

            await SwitchingAsync();

            Assert.AreEqual(0, Session.LastPackets.Count);
        }
    }
}
