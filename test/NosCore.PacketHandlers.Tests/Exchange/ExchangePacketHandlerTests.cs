//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.PacketHandlers.Exchange;
using NosCore.Packets.ClientPackets.Exchanges;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Exchange
{
    [TestClass]
    public class ExchangePacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private ClientSession TargetSession;
        private Mock<ITradeService> Trade;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            TargetSession = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(1);
            TargetSession.Character.MapInstance = Session.Character.MapInstance;
            Trade = World.Freeze<Mock<ITradeService>>();
        }

        [TestMethod]
        public async Task EachRequestTypeReachesItsStep()
        {
            var target = TargetSession.Character.VisualId;

            await SendAsync(RequestExchangeType.Requested, target);
            await SendAsync(RequestExchangeType.List, target);
            await SendAsync(RequestExchangeType.Declined, target);
            await SendAsync(RequestExchangeType.Confirmed, 0);
            await SendAsync(RequestExchangeType.Cancelled, 0);

            Trade.Verify(t => t.RequestAsync(Session, target), Times.Once);
            Trade.Verify(t => t.AcceptAsync(Session, target), Times.Once);
            Trade.Verify(t => t.DeclineAsync(Session, target), Times.Once);
            Trade.Verify(t => t.ConfirmAsync(Session), Times.Once);
            Trade.Verify(t => t.CancelAsync(Session), Times.Once);
        }

        [TestMethod]
        public async Task ConfirmingOrCancellingNamingSomeoneOnTheMapIsIgnored()
        {
            await SendAsync(RequestExchangeType.Confirmed, TargetSession.Character.VisualId);
            await SendAsync(RequestExchangeType.Cancelled, TargetSession.Character.VisualId);

            Trade.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task AnOfferIsPassedOnWithItsGoldAndItems()
        {
            var items = new List<ExcListSubPacket?> { new() { Slot = 0, PocketType = PocketType.Main, Amount = 1 } };

            await World.Create<ExcListPacketHandler>().ExecuteAsync(
                new ExcListPacket { Gold = 5000, BankGold = 2, SubPackets = items }, Session);

            Trade.Verify(t => t.OfferAsync(Session, 5000, 2, items), Times.Once);
        }

        private Task SendAsync(RequestExchangeType type, long visualId) =>
            World.Create<ExchangeRequestPackettHandler>()
                .ExecuteAsync(new ExchangeRequestPacket { RequestType = type, VisualId = visualId }, Session);
    }
}
