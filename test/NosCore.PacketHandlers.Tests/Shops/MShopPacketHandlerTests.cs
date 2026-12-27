//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ShopService;
using NosCore.PacketHandlers.Shops;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Shops
{
    [TestClass]
    public class MShopPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IPersonalShopService> PersonalShop;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            PersonalShop = World.Freeze<Mock<IPersonalShopService>>();
        }

        [TestMethod]
        public async Task OpeningAShopWhereItIsAllowedAsksTheServiceToOpenIt()
        {
            await new Spec("Opening a shop where it is allowed asks the service to open it")
                .Given(ThePlaceAllowsAShop_, true)
                .WhenAsync(Sending_, CreateShopPacketType.Open)
                .Then(TheShopIsOpened)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OpeningAShopWhereItIsRefusedOpensNothing()
        {
            await new Spec("Opening a shop where it is refused opens nothing")
                .Given(ThePlaceAllowsAShop_, false)
                .WhenAsync(Sending_, CreateShopPacketType.Open)
                .Then(NoShopIsOpened)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AskingToCreateAShopShowsTheShopWindow()
        {
            await new Spec("Asking to create a shop shows the shop window")
                .Given(ThePlaceAllowsAShop_, true)
                .WhenAsync(Sending_, CreateShopPacketType.Create)
                .Then(TheShopWindowIsShown)
                .And(NoShopIsOpened)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShopClosesWhereNoneMayBeOpenedAnyMore()
        {
            Session.Character.TryOpenShop(new Shop());
            ThePlaceAllowsAShop_(false);

            await Sending_(CreateShopPacketType.Close);

            Assert.IsFalse(Session.Character.InShop);
        }

        private void ThePlaceAllowsAShop_(bool allowed) =>
            PersonalShop.Setup(s => s.CheckPlaceAsync(Session)).ReturnsAsync(allowed);

        private Task Sending_(CreateShopPacketType type) =>
            World.Create<MShopPacketHandler>().ExecuteAsync(new MShopPacket
            {
                Type = type,
                ItemList = new List<MShopItemSubPacket?> { new() { Type = PocketType.Etc, Slot = 0, Amount = 1, Price = 10 } },
                Name = "TEST SHOP"
            }, Session);

        private void TheShopIsOpened() =>
            PersonalShop.Verify(s => s.OpenAsync(Session, "TEST SHOP", It.IsAny<IEnumerable<MShopItemSubPacket?>>()), Times.Once);

        private void NoShopIsOpened() =>
            PersonalShop.Verify(s => s.OpenAsync(It.IsAny<ClientSession>(), It.IsAny<string?>(), It.IsAny<IEnumerable<MShopItemSubPacket?>>()), Times.Never);

        private void TheShopWindowIsShown() =>
            Assert.IsTrue(Session.LastPackets.OfType<IshopPacket>().Any());
    }
}
