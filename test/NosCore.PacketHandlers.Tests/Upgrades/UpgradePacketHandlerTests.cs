//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Services.ShopService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.PacketHandlers.Upgrades;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.PacketHandlers.Tests.Upgrades
{
    [TestClass]
    public class UpgradePacketHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<IUpgradeOperation> _matchingOperation;
        private Mock<IUpgradeOperation> _otherOperation;
        private Mock<ILogger<UpgradePacketHandler>> _logger;
        private UpgradePacketHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.WithNpcAt(100, 1, 1);
            _session.WithWindowOpenedAt(100, NpcDialogWindow.Upgrade);
            _matchingOperation = new Mock<IUpgradeOperation>();
            _matchingOperation.Setup(o => o.Kind).Returns(UpgradePacketType.SumResistance);
            _matchingOperation.Setup(o => o.Window).Returns(NpcDialogWindow.Upgrade);
            _matchingOperation.Setup(o => o.ExecuteAsync(It.IsAny<ClientSession>(), It.IsAny<UpgradePacket>()))
                .ReturnsAsync((IReadOnlyList<IPacket>)new IPacket[0]);
            _otherOperation = new Mock<IUpgradeOperation>();
            _otherOperation.Setup(o => o.Kind).Returns(UpgradePacketType.RarifyItem);
            _otherOperation.Setup(o => o.Window).Returns(NpcDialogWindow.Upgrade);
            _logger = new Mock<ILogger<UpgradePacketHandler>>();
            _handler = new UpgradePacketHandler(
                new[] { _otherOperation.Object, _matchingOperation.Object },
                _logger.Object,
                World.LogLanguageLocalizer, World.NpcDialogService, World.NpcServiceCatalog);
        }

        [TestMethod]
        public async Task DispatchesToOperationWithMatchingKind()
        {
            await new Spec("Dispatches to the operation whose Kind matches the packet's UpgradeType")
                .WhenAsync(SumResistancePacketIsHandled)
                .Then(MatchingOperationShouldHaveExecutedExactlyOnce)
                .And(OtherOperationShouldNotHaveExecuted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnknownUpgradeTypeIsLoggedAndIgnored()
        {
            await new Spec("Unknown UpgradeType logs a warning and dispatches to nothing")
                .WhenAsync(UnknownUpgradeTypePacketIsHandled)
                .Then(NoOperationShouldHaveExecuted)
                .And(WarningShouldHaveBeenLogged)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnknownUpgradeTypeWithoutAWindowIsNotLogged()
        {
            await new Spec("An unknown UpgradeType sent with no upgrade window open logs nothing")
                .Given(NoWindowIsOpen)
                .WhenAsync(UnknownUpgradeTypePacketIsHandled)
                .Then(NoOperationShouldHaveExecuted)
                .And(NoWarningShouldHaveBeenLogged)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UpgradeWithoutAnUpgradeWindowIsIgnored()
        {
            await new Spec("An upgrade with no upgrade window opened at an NPC runs nothing")
                .Given(NoWindowIsOpen)
                .WhenAsync(SumResistancePacketIsHandled)
                .Then(NoOperationShouldHaveExecuted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UpgradeAfterWalkingAwayFromTheNpcIsIgnored()
        {
            await new Spec("An upgrade after walking away from the NPC that opened the window runs nothing")
                .Given(CharacterWalksTo_, (short)30, (short)30)
                .WhenAsync(SumResistancePacketIsHandled)
                .Then(NoOperationShouldHaveExecuted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UpgradeFromAnotherNpcWindowIsIgnored()
        {
            await new Spec("An upgrade while another kind of NPC window is open runs nothing")
                .Given(TheBankIsOpenAtTheNpcInstead)
                .WhenAsync(SumResistancePacketIsHandled)
                .Then(NoOperationShouldHaveExecuted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AScrollWindowRunsNoNpcUpgrade()
        {
            await new Spec("An upgrade window opened by a scroll does not run an upgrade an NPC offers")
                .Given(AScrollWindowIsOpenInstead)
                .WhenAsync(SumResistancePacketIsHandled)
                .Then(NoOperationShouldHaveExecuted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnNpcWhoseShopOffersTheServiceRunsTheUpgrade()
        {
            await new Spec("An upgrade an NPC's shop type offers runs at that NPC")
                .Given(TheUpgradeIsAnNpcService)
                .And(TheNpcsShopTypeIs_, TestWorld.AlchemistShopType)
                .WhenAsync(SumResistancePacketIsHandled)
                .Then(MatchingOperationShouldHaveExecutedExactlyOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnNpcWhoseShopDoesNotOfferTheServiceRunsNothing()
        {
            await new Spec("An upgrade sent from an NPC whose shop type does not offer it runs nothing")
                .Given(TheUpgradeIsAnNpcService)
                .And(TheNpcsShopTypeIs_, TestWorld.UpgraderShopType)
                .WhenAsync(SumResistancePacketIsHandled)
                .Then(NoOperationShouldHaveExecuted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnNpcWithoutAShopRunsNoNpcService()
        {
            await new Spec("An upgrade sent from an NPC without a shop runs nothing")
                .Given(TheUpgradeIsAnNpcService)
                .WhenAsync(SumResistancePacketIsHandled)
                .Then(NoOperationShouldHaveExecuted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AScrollMenuThatOffersTheServiceRunsTheUpgrade()
        {
            await new Spec("An upgrade the protection scroll's menu offers runs away from any NPC")
                .Given(TheUpgradeIsTheProtectedUpgrade)
                .And(TheUpgradeWindowWasOpenedFromTheMenu_, (byte?)TestWorld.ProtectionScrollShopType)
                .WhenAsync(SumResistancePacketIsHandled)
                .Then(MatchingOperationShouldHaveExecutedExactlyOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARemoteWindowWithoutAMenuRunsNoNpcService()
        {
            await new Spec("An upgrade window opened away from an NPC and without a menu runs no NPC service")
                .Given(TheUpgradeIsTheProtectedUpgrade)
                .And(TheUpgradeWindowWasOpenedFromTheMenu_, (byte?)null)
                .WhenAsync(SumResistancePacketIsHandled)
                .Then(NoOperationShouldHaveExecuted)
                .ExecuteAsync();
        }

        // --- Givens ---

        private void TheUpgradeIsTheProtectedUpgrade() =>
            _matchingOperation.Setup(o => o.Service).Returns(NpcService.ProtectedEquipmentUpgrade);

        private void TheUpgradeWindowWasOpenedFromTheMenu_(byte? shopType) =>
            World.NpcDialogService.OpenRemotely(_session.Character, NpcDialogWindow.Upgrade, shopType);

        private void TheUpgradeIsAnNpcService() =>
            _matchingOperation.Setup(o => o.Service).Returns(NpcService.ResistanceSum);

        private void TheNpcsShopTypeIs_(byte shopType)
        {
            var npc = _session.Character.MapInstance.GetNpcById(100).NotNull();
            npc.Shop = new Shop { ShopType = shopType };
        }

        private void NoWindowIsOpen() => _session.Character.NpcDialog = null;

        private void CharacterWalksTo_(short x, short y) => _session.WalkTo(x, y);

        private void AScrollWindowIsOpenInstead() =>
            World.NpcDialogService.OpenRemotely(_session.Character, NpcDialogWindow.UpgradeScroll);

        private void TheBankIsOpenAtTheNpcInstead() => _session.WithWindowOpenedAt(100, NpcDialogWindow.Bank);

        // --- Whens ---

        private Task SumResistancePacketIsHandled() =>
            _handler.ExecuteAsync(new UpgradePacket
            {
                UpgradeType = UpgradePacketType.SumResistance,
                InventoryType = PocketType.Equipment,
                Slot = 0,
            }, _session);

        private Task UnknownUpgradeTypePacketIsHandled() =>
            _handler.ExecuteAsync(new UpgradePacket
            {
                UpgradeType = UpgradePacketType.FusionItem,
                InventoryType = PocketType.Equipment,
                Slot = 0,
            }, _session);

        // --- Thens ---

        private void MatchingOperationShouldHaveExecutedExactlyOnce() =>
            _matchingOperation.Verify(o => o.ExecuteAsync(_session, It.IsAny<UpgradePacket>()), Times.Once);

        private void OtherOperationShouldNotHaveExecuted() =>
            _otherOperation.Verify(o => o.ExecuteAsync(It.IsAny<ClientSession>(), It.IsAny<UpgradePacket>()), Times.Never);

        private void NoOperationShouldHaveExecuted()
        {
            _matchingOperation.Verify(o => o.ExecuteAsync(It.IsAny<ClientSession>(), It.IsAny<UpgradePacket>()), Times.Never);
            _otherOperation.Verify(o => o.ExecuteAsync(It.IsAny<ClientSession>(), It.IsAny<UpgradePacket>()), Times.Never);
        }

        private void WarningShouldHaveBeenLogged() =>
            _logger.Verify(l => l.Log(
                    LogLevel.Warning,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => true),
                    It.IsAny<System.Exception?>(),
                    It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()),
                Times.AtLeastOnce);

        private void NoWarningShouldHaveBeenLogged() =>
            _logger.Verify(l => l.Log(
                    LogLevel.Warning,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => true),
                    It.IsAny<System.Exception?>(),
                    It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()),
                Times.Never);
    }
}
