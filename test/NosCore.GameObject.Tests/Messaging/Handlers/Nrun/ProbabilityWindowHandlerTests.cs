//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ShopService;
using NosCore.Data.Enumerations.Interaction;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class ProbabilityWindowHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private ProbabilityWindowHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var spUpgrade = new Mock<IUpgradeOperation>();
            spUpgrade.SetupGet(o => o.Kind).Returns(UpgradePacketType.UpgradeSpNoProtection);
            spUpgrade.SetupGet(o => o.Window).Returns(NpcDialogWindow.Upgrade);
            spUpgrade.SetupGet(o => o.Service).Returns(NpcService.SpecialistCardUpgrade);
            var protectedUpgrade = new Mock<IUpgradeOperation>();
            protectedUpgrade.SetupGet(o => o.Kind).Returns(UpgradePacketType.UpgradeItemProtected);
            protectedUpgrade.SetupGet(o => o.Window).Returns(NpcDialogWindow.Upgrade);
            protectedUpgrade.SetupGet(o => o.Service).Returns(NpcService.ProtectedEquipmentUpgrade);
            protectedUpgrade.SetupGet(o => o.WindowScroll).Returns(MaterialType.EquipmentProtectionScroll);
            _handler = new ProbabilityWindowHandler(new[] { spUpgrade.Object, protectedUpgrade.Object },
                World.NpcDialogService, World.NpcServiceCatalog);
        }

        [TestMethod]
        public async Task TheWindowOfAHandledUpgradeOpens()
        {
            await RunAsync(9);

            Assert.AreEqual(WindowType.UpgradeSpNoProtection, _session.LastPackets.OfType<WopenPacket>().Single().Type);
        }

        [TestMethod]
        public async Task AnNpcThatDoesNotOfferTheServiceOpensNothing()
        {
            await RunAsync(9, TestWorld.UpgraderShopType);

            Assert.IsFalse(_session.LastPackets.OfType<WopenPacket>().Any());
        }

        [TestMethod]
        public async Task AnNpcWithoutAShopOpensNothing()
        {
            await _handler.HandleAsync(_session, _session.WithNpcAt(1, 1, 1),
                new NrunPacket { Runner = NrunRunnerType.ProbabilityUIs, Type = 9 });

            Assert.IsFalse(_session.LastPackets.OfType<WopenPacket>().Any());
        }

        [TestMethod]
        public async Task AWindowWithoutAHandledUpgradeStaysClosed()
        {
            await RunAsync(41);

            Assert.IsFalse(_session.LastPackets.OfType<WopenPacket>().Any());
        }

        [TestMethod]
        public async Task AnArchaeologistOpensTheRelictExaminationWindow()
        {
            await RunAsync((short)WindowType.ExamineRelics, TestWorld.ArchaeologistShopType);

            Assert.AreEqual(WindowType.ExamineRelics, _session.LastPackets.OfType<WopenPacket>().Single().Type);
            Assert.AreEqual(NpcDialogWindow.RelictExamination, _session.Character.NpcDialog?.Window);
        }

        [TestMethod]
        public async Task AnNpcThatDoesNotExamineRelictsKeepsTheirWindowClosed()
        {
            await RunAsync((short)WindowType.ExamineRelics);

            Assert.IsFalse(_session.LastPackets.OfType<WopenPacket>().Any());
        }

        [TestMethod]
        public async Task WithoutAnNpcNothingOpens()
        {
            await _handler.HandleAsync(_session, null, new NrunPacket { Runner = NrunRunnerType.ProbabilityUIs, Type = 9 });

            Assert.IsFalse(_session.LastPackets.OfType<WopenPacket>().Any());
        }

        [TestMethod]
        public async Task APlayerTakenForTheNpcOpensNothing()
        {
            await _handler.HandleAsync(_session, _session.Character,
                new NrunPacket { Runner = NrunRunnerType.ProbabilityUIs, Type = 9 });

            Assert.IsFalse(_session.LastPackets.OfType<WopenPacket>().Any());
        }

        [TestMethod]
        public async Task TheScrollMenuOpensTheWindowItOffers()
        {
            World.NpcDialogService.OpenRemotely(_session.Character, NpcDialogWindow.ShopMenu, TestWorld.ProtectionScrollShopType);

            await _handler.HandleAsync(_session, _session.Character,
                new NrunPacket { Runner = NrunRunnerType.ProbabilityUIs, Type = (short)UpgradePacketType.UpgradeItemProtected });

            Assert.AreEqual((WindowType)UpgradePacketType.UpgradeItemProtected, _session.LastPackets.OfType<WopenPacket>().Single().Type);
            Assert.AreEqual(TestWorld.ProtectionScrollShopType,
                World.NpcDialogService.FindOpenShopType(_session.Character, NpcDialogWindow.Upgrade));
        }

        [TestMethod]
        public async Task AScrollWindowNamesThePlaceOfItsScroll()
        {
            World.NpcDialogService.OpenRemotely(_session.Character, NpcDialogWindow.ShopMenu, TestWorld.ProtectionScrollShopType);
            _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = 1218, Type = NoscorePocketType.Main, Material = MaterialType.EquipmentProtectionScroll
            }), NoscorePocketType.Main, 4);

            await _handler.HandleAsync(_session, _session.Character,
                new NrunPacket { Runner = NrunRunnerType.ProbabilityUIs, Type = (short)UpgradePacketType.UpgradeItemProtected });

            Assert.AreEqual((short)5, _session.LastPackets.OfType<WopenPacket>().Single().Argument);
        }

        [TestMethod]
        public async Task TheWindowNamesTheScrollItWasOpenedWith()
        {
            var champion = new Item { VNum = 13789, Type = NoscorePocketType.Main, Material = MaterialType.ChampionBlessingScroll };
            World.NpcDialogService.OpenRemotely(_session.Character, NpcDialogWindow.ShopMenu, TestWorld.ProtectionScrollShopType, champion);
            _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = 1218, Type = NoscorePocketType.Main, Material = MaterialType.EquipmentProtectionScroll
            }), NoscorePocketType.Main, 4);
            _session.Character.Hold(new ItemInstance(champion), NoscorePocketType.Main, 6);

            await _handler.HandleAsync(_session, _session.Character,
                new NrunPacket { Runner = NrunRunnerType.ProbabilityUIs, Type = (short)UpgradePacketType.UpgradeItemProtected });

            Assert.AreEqual((short)7, _session.LastPackets.OfType<WopenPacket>().Single().Argument);
            Assert.AreEqual(champion, _session.Character.NpcDialog?.OpenedBy);
        }

        [TestMethod]
        public async Task AnotherTabOfTheScrollMenuOpensFromAnOpenWindow()
        {
            World.NpcDialogService.OpenRemotely(_session.Character, NpcDialogWindow.Upgrade, TestWorld.ProtectionScrollShopType);

            await _handler.HandleAsync(_session, _session.Character,
                new NrunPacket { Runner = NrunRunnerType.ProbabilityUIs, Type = (short)UpgradePacketType.UpgradeItemProtected });

            Assert.AreEqual((WindowType)UpgradePacketType.UpgradeItemProtected, _session.LastPackets.OfType<WopenPacket>().Single().Type);
        }

        [TestMethod]
        public async Task TheScrollMenuOpensNoWindowItDoesNotOffer()
        {
            World.NpcDialogService.OpenRemotely(_session.Character, NpcDialogWindow.ShopMenu, TestWorld.ProtectionScrollShopType);

            await _handler.HandleAsync(_session, _session.Character,
                new NrunPacket { Runner = NrunRunnerType.ProbabilityUIs, Type = 9 });

            Assert.IsFalse(_session.LastPackets.OfType<WopenPacket>().Any());
        }

        private Task RunAsync(short type, byte shopType = TestWorld.AlchemistShopType)
        {
            var npc = _session.WithNpcAt(1, 1, 1);
            npc.Shop = new Shop { ShopType = shopType };
            return _handler.HandleAsync(_session, npc, new NrunPacket { Runner = NrunRunnerType.ProbabilityUIs, Type = type });
        }
    }
}
