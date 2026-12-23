//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Exchanges;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class BlowEndsOccupationHandlerTests
    {
        private readonly IAliveEntity _monster = new Mock<INonPlayableEntity>().Object;
        private BlowEndsOccupationHandler _handler;
        private CombatRestHandler _restHandler;
        private IExchangeService _exchange;
        private ClientSession _session;
        private ClientSession _partner;

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            _session = await world.CreateSessionAsync();
            _partner = await world.CreateSessionAsync();
            _exchange = world.Create<ExchangeService>();
            world.Inject(_exchange);
            _handler = world.Create<BlowEndsOccupationHandler>();
            _restHandler = world.Create<CombatRestHandler>();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ABlowClosesTheShopAndStandsItsOwnerUpOnce(bool restFirst)
        {
            Assert.IsTrue(_session.Character.TryOpenShop(new Shop()));
            _session.Character.IsSitting = true;
            var blow = Blow(100);

            await (restFirst ? _restHandler.Handle(blow) : _handler.Handle(blow));
            await (restFirst ? _handler.Handle(blow) : _restHandler.Handle(blow));

            Assert.AreEqual(OccupationState.Free, _session.Character.Occupation);
            Assert.IsNull(_session.Character.Shop);
            var seen = _session.Character.MapInstance.LastPackets;
            Assert.IsFalse(seen.OfType<RestPacket>().Single().IsSitting);
            Assert.AreEqual(1, seen.OfType<ShopPacket>().Count());
        }

        [TestMethod]
        public async Task ABlowClosesTheTradeForBothSides()
        {
            Assert.IsTrue(_exchange.OpenExchange(_session.Character, _partner.Character));

            await _handler.Handle(Blow(100));

            Assert.AreEqual(OccupationState.Free, _session.Character.Occupation);
            Assert.AreEqual(OccupationState.Free, _partner.Character.Occupation);
            var closed = new ExcClosePacket { Type = ExchangeResultType.Failure };
            PacketAssert.AreEqual(closed, _session.LastPackets.OfType<ExcClosePacket>().Single());
            PacketAssert.AreEqual(closed, _partner.LastPackets.OfType<ExcClosePacket>().Single());
        }

        [TestMethod]
        public async Task ATradeBeingSettledIsLeftToFinish()
        {
            Assert.IsTrue(_exchange.OpenExchange(_session.Character, _partner.Character));
            _exchange.ConfirmExchange(_partner.Character);
            Assert.IsNotNull(_exchange.ConfirmExchange(_session.Character));

            await _handler.Handle(Blow(100));

            Assert.AreEqual(OccupationState.Trading, _session.Character.Occupation);
            Assert.IsFalse(_session.LastPackets.OfType<ExcClosePacket>().Any());
        }

        [TestMethod]
        public async Task AMissChangesNothing()
        {
            Assert.IsTrue(_session.Character.TryOpenShop(new Shop()));

            await _handler.Handle(Blow(0));

            Assert.AreEqual(OccupationState.KeepingShop, _session.Character.Occupation);
        }

        private EntityDamagedEvent Blow(int damage) => new(_monster, _session.Character, damage, false, 1, damage + 1);
    }
}
