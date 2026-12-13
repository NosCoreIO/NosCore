//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Exchanges;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Map
{
    [TestClass]
    public class TradeMapExitHandlerTests
    {
        private TestWorld World;
        private IExchangeService _exchange;
        private TradeMapExitHandler _handler;
        private ClientSession _trader;
        private ClientSession _partner;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _exchange = World.Create<GameObject.Services.ExchangeService.ExchangeService>();
            World.Inject(_exchange);
            _handler = World.Create<TradeMapExitHandler>();
            _trader = await World.CreateSessionAsync();
            _partner = await World.CreateSessionAsync();
        }

        [TestMethod]
        public async Task ChangingMapClosesAnOpenTrade()
        {
            await new Spec("A player who changes map in the middle of a trade leaves it, and both windows close")
                .Given(TheTwoPlayersAreTrading)
                .WhenAsync(TheTraderChangesMap)
                .Then(NeitherPlayerIsTradingAnyMore)
                .And(BothPlayersAreToldTheTradeClosed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingMapOutsideATradeSendsNothing()
        {
            await new Spec("A player who is not trading changes map without a trade line")
                .WhenAsync(TheTraderChangesMap)
                .Then(NoTradeLineIsSent)
                .ExecuteAsync();
        }

        private void TheTwoPlayersAreTrading()
        {
            Assert.IsTrue(_exchange.OpenExchange(_trader.Character, _partner.Character));
            _trader.LastPackets.Clear();
            _partner.LastPackets.Clear();
        }

        private Task TheTraderChangesMap() =>
            _handler.Handle(new MapInstanceEnteredEvent(_trader, World.GetBaseMap(1), World.GetBaseMap(0)));

        private void NeitherPlayerIsTradingAnyMore()
        {
            Assert.IsFalse(_trader.Character.InExchange);
            Assert.IsFalse(_partner.Character.InExchange);
        }

        private void BothPlayersAreToldTheTradeClosed()
        {
            var expected = new ExcClosePacket { Type = ExchangeResultType.Failure };
            PacketAssert.AreEqual(expected, _trader.LastPackets.OfType<ExcClosePacket>().Single());
            PacketAssert.AreEqual(expected, _partner.LastPackets.OfType<ExcClosePacket>().Single());
        }

        private void NoTradeLineIsSent() =>
            Assert.IsFalse(_trader.LastPackets.OfType<ExcClosePacket>().Any());
    }
}
