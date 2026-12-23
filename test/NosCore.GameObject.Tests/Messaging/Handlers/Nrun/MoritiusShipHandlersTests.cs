//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Services.MoritiusShipService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class MoritiusShipHandlersTests
    {
        [TestMethod]
        [DataRow(typeof(GoToMoritiusHandler), NrunRunnerType.GoToMoritius, null, MoritiusShip.Mukrash)]
        [DataRow(typeof(TravelToMoritiusHandler), NrunRunnerType.TravelToMap, 2650, MoritiusShip.SaintMaria)]
        public async Task EachHarbourBoardsItsShip(System.Type type, NrunRunnerType runner, int? option, MoritiusShip ship)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var service = world.Freeze<Mock<IMoritiusShipService>>();
            INrunEventHandler handler = type == typeof(GoToMoritiusHandler)
                ? world.Create<GoToMoritiusHandler>()
                : world.Create<TravelToMoritiusHandler>();

            await handler.HandleAsync(session, null, new NrunPacket { Runner = runner, Type = (short?)option });

            Assert.IsTrue(handler.Handles(runner));
            Assert.AreEqual(option, handler.Option);
            Assert.AreEqual(NrunOrigin.DialogLine, handler.Origin);
            service.Verify(s => s.BoardAsync(session, ship), Times.Once);
        }
    }
}
