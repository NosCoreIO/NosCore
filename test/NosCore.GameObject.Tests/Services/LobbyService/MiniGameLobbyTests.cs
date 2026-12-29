//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using System;
using System.Linq;
using System.Threading.Tasks;
using BushiKing = NosCore.GameObject.Services.BushiKingDefenceService.BushiKingDefenceService;
using DodgeMeteor = NosCore.GameObject.Services.DodgeMeteorService.DodgeMeteorService;
using SheepFarm = NosCore.GameObject.Services.SheepFarmService.SheepFarmService;

namespace NosCore.GameObject.Tests.Services.LobbyService
{
    [TestClass]
    public class MiniGameLobbyTests
    {
        private TestWorld World;
        private ClientSession _player;
        private BushiKing _bushi;
        private DodgeMeteor _meteor;
        private SheepFarm _farm;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _player = await World.CreateSessionAsync();
            World.Freeze<Mock<IScriptedInstanceService>>().Setup(s => s.LoadScriptAsync(It.IsAny<string>()))
                .ReturnsAsync(Mock.Of<IInstanceScript>());
            World.Freeze<MiniGameService>();
            _bushi = World.Create<BushiKing>();
            _meteor = World.Create<DodgeMeteor>();
            _farm = World.Create<SheepFarm>();
        }

        [TestMethod]
        public async Task APlayerMustWithdrawFromOneGameBeforeJoiningAnother()
        {
            await StartAllAsync(false);
            await _bushi.SignUpAsync(_player);
            await _meteor.CancelAsync(_player);
            await _farm.SignUpAsync(_player);
            Assert.AreEqual(BscPacketType.BushiKingDefence, _player.LastPackets.OfType<BSInfoPacket>().Single().Title);
            Assert.IsTrue(_player.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.YouAreAlreadyRegisteredForAnotherMiniGame));

            var lines = _player.LastPackets.OfType<MsgiPacket>().Count();
            await _bushi.CancelAsync(_player);
            Assert.AreEqual(lines, _player.LastPackets.OfType<MsgiPacket>().Count());
            await _farm.SignUpAsync(_player);
            var windows = _player.LastPackets.OfType<BSInfoPacket>().ToArray();
            Assert.AreEqual(3, windows.Length);
            Assert.AreEqual((BscPacketType.BushiKingDefence, BsInfoMode.Close), (windows[1].Title, windows[1].Mode));
            Assert.AreEqual((BscPacketType.SheepFarm, BsInfoMode.Open), (windows[2].Title, windows[2].Mode));
        }

        [TestMethod]
        public async Task OnlyTheFarmAnnouncesTheCountdownTwice()
        {
            await StartAllAsync(true);
            MessageType[] Lines(Game18NConstString message) =>
                _player.LastPackets.OfType<MsgiPacket>().Where(p => p.Message == message).Select(p => p.Type).ToArray();

            CollectionAssert.AreEqual(new[] { MessageType.Notification, MessageType.Default }, Lines(Game18NConstString.TheSheepFarmRaidStartsSoon));
            CollectionAssert.AreEqual(new[] { MessageType.EventCountdown }, Lines(Game18NConstString.TheBushiKingDefenceRaidStartsSoon));
            CollectionAssert.AreEqual(new[] { MessageType.EventCountdown }, Lines(Game18NConstString.TheDodgeMeteorRaidStartsSoon));
        }

        private async Task StartAllAsync(bool withCountdown)
        {
            var armed = World.Clock.ArmedTimers;
            Assert.IsTrue(_bushi.TryStart(withCountdown));
            Assert.IsTrue(_meteor.TryStart(withCountdown));
            Assert.IsTrue(_farm.TryStart(withCountdown));
            await World.Clock.WhenArmedAsync(armed + 2).WaitAsync(TimeSpan.FromSeconds(10));
        }
    }
}
