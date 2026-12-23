//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.PacketHandlers.Bazaar;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Bazaar
{
    [TestClass]
    public class BazaarPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<INpcDialogService> Dialogs;
        private Mock<IBazaarRegisterService> Register;
        private Mock<IBazaarPurchaseService> Purchase;
        private Mock<IBazaarClaimService> Claim;
        private Mock<IBazaarListService> Lists;
        private readonly CRegPacket _listing = new() { Inventory = 1, Slot = 0, Amount = 1, Price = 50 };
        private readonly CBuyPacket _purchase = new() { BazaarId = 1, Price = 50, Amount = 1, VNum = 1012 };
        private readonly CScalcPacket _claim = new() { BazaarId = 1, Price = 50, Amount = 1, VNum = 1012 };
        private readonly CModPacket _change = new() { BazaarId = 1, NewPrice = 70, Amount = 1, VNum = 1012 };
        private readonly CBListPacket _search = new() { Index = 0 };
        private readonly CSListPacket _ownListings = new() { Index = 0 };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Dialogs = World.Freeze<Mock<INpcDialogService>>();
            Register = World.Freeze<Mock<IBazaarRegisterService>>();
            Purchase = World.Freeze<Mock<IBazaarPurchaseService>>();
            Claim = World.Freeze<Mock<IBazaarClaimService>>();
            Lists = World.Freeze<Mock<IBazaarListService>>();
        }

        [TestMethod]
        public async Task EveryBazaarPacketIsPassedOnWhileTheBazaarWindowIsOpen()
        {
            Dialogs.Setup(d => d.IsOpen(It.IsAny<PlayerComponentBundle>(), NpcDialogWindow.Bazaar)).Returns(true);

            await SendEveryBazaarPacketAsync();

            Register.Verify(t => t.ListAsync(Session, _listing), Times.Once);
            Purchase.Verify(t => t.BuyAsync(Session, _purchase), Times.Once);
            Claim.Verify(t => t.ClaimAsync(Session, _claim), Times.Once);
            Register.Verify(t => t.ChangePriceAsync(Session, _change), Times.Once);
            Lists.Verify(l => l.SearchAsync(Session, _search), Times.Once);
            Lists.Verify(l => l.SendOwnListingsAsync(Session, _ownListings), Times.Once);
        }

        [TestMethod]
        public async Task NoBazaarPacketIsPassedOnWithTheBazaarWindowClosed()
        {
            Dialogs.Setup(d => d.IsOpen(It.IsAny<PlayerComponentBundle>(), NpcDialogWindow.Bazaar)).Returns(false);

            await SendEveryBazaarPacketAsync();

            Register.VerifyNoOtherCalls();
            Purchase.VerifyNoOtherCalls();
            Claim.VerifyNoOtherCalls();
            Lists.VerifyNoOtherCalls();
        }

        private async Task SendEveryBazaarPacketAsync()
        {
            await World.Create<CRegPacketHandler>().ExecuteAsync(_listing, Session);
            await World.Create<CBuyPacketHandler>().ExecuteAsync(_purchase, Session);
            await World.Create<CScalcPacketHandler>().ExecuteAsync(_claim, Session);
            await World.Create<CModPacketHandler>().ExecuteAsync(_change, Session);
            await World.Create<CBListPacketHandler>().ExecuteAsync(_search, Session);
            await World.Create<CSListPacketHandler>().ExecuteAsync(_ownListings, Session);
        }
    }
}
