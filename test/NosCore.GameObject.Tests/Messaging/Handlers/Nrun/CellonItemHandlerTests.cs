//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class CellonItemHandlerTests
    {
        private const byte JewellerShopType = 40;

        private TestWorld World;
        private ClientSession Session;
        private CellonItemHandler Handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            var services = new NpcServiceCatalog(
            [
                new ShopTypeServiceDto { ShopTypeServiceId = 1, ShopType = JewellerShopType, Service = NpcService.AccessoryOption },
            ]);
            Handler = new CellonItemHandler(World.NpcDialogService, services);
        }

        private Task TalkToAsync(byte shopType)
        {
            var npc = Session.WithNpcAt(1, 1, 1);
            npc.Shop = new Shop { ShopType = shopType };
            return Handler.HandleAsync(Session, npc, new NrunPacket { Runner = NrunRunnerType.CellonItem });
        }

        [TestMethod]
        public async Task AJewellerOpensTheCellonWindow()
        {
            await TalkToAsync(JewellerShopType);

            Assert.AreEqual(WindowType.CellonItem, Session.LastPackets.OfType<WopenPacket>().Single().Type);
            Assert.AreEqual(NpcDialogWindow.Upgrade, Session.Character.NpcDialog?.Window);
        }

        [TestMethod]
        public async Task AnNpcThatDoesNotSetCellonsOpensNothing()
        {
            await TalkToAsync(TestWorld.UpgraderShopType);

            Assert.IsFalse(Session.LastPackets.OfType<WopenPacket>().Any());
            Assert.IsNull(Session.Character.NpcDialog);
        }

        [TestMethod]
        public async Task APlayerTakenForTheNpcOpensNothing()
        {
            await Handler.HandleAsync(Session, Session.Character, new NrunPacket { Runner = NrunRunnerType.CellonItem });

            Assert.IsFalse(Session.LastPackets.OfType<WopenPacket>().Any());
        }
    }
}
