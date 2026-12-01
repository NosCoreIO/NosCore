//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.IceBreakerRewardService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using IceBreaker = NosCore.GameObject.Services.IceBreakerService.IceBreakerService;

namespace NosCore.GameObject.Tests.Services.IceBreakerService
{
    [TestClass]
    public class IceBreakerAnnouncementTests
    {
        private TestWorld World;
        private IceBreaker _service;
        private IIceBreakerRewardService _rewards;
        private ClientSession _player;
        private MapInstance _map;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Freeze<Mock<IScriptedInstanceService>>()
                .Setup(s => s.LoadScriptAsync(IceBreaker.Script))
                .ReturnsAsync(new Mock<IInstanceScript>().Object);
            _service = World.Create<IceBreaker>();
            _rewards = World.Create<IIceBreakerRewardService>();
            _player = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _player.Character.MapInstance = _map;
        }

        [TestMethod]
        public async Task TheFirstAnnouncementNamesTheLevelsFiveMinutesAhead()
        {
            await new Spec("The countdown opens by announcing, five minutes ahead, which levels the Ice Breaker is for")
                .WhenAsync(AnIceBreakerStartsAsync)
                .Then(PlayersShouldHearItStartsIn_MinutesForBracket_, 5, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheAnnouncementIsShownOnScreenOnly()
        {
            await new Spec("Each announcement goes to the middle of the screen, with no copy in the chat")
                .WhenAsync(AnIceBreakerStartsAsync)
                .Then(TheAnnouncementShouldBeSentAs_, MessageType.Notification)
                .And(NoAnnouncementShouldBeSentAs_, MessageType.Default)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNextIceBreakerIsForTheNextBracket()
        {
            await new Spec("Once an Ice Breaker is over, the next one is for the next level bracket")
                .GivenAsync(AnIceBreakerStartsAsync)
                .AndAsync(ItEndsAsync)
                .WhenAsync(AnIceBreakerStartsAsync)
                .Then(PlayersShouldHearItStartsIn_MinutesForBracket_, 5, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoiningOutsideTheSignUpIsRefused()
        {
            await new Spec("Accepting the question when no sign-up is open says the Ice Breaker has already started")
                .WhenAsync(ThePlayerJoinsAsync)
                .Then(ThePlayerShouldBeTold_, Game18NConstString.CanNotJoinStartedIceBreaker)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryoneSeesWhoIsFrozen()
        {
            await new Spec("A frozen player is shown standing again, and everyone on the map is told who is frozen")
                .WhenAsync(ThePlayerIsFrozenAsync)
                .Then(TheMapShouldSeeThePlayerRevived)
                .And(TheMapShouldBeToldThePlayerIsFrozen)
                .And(ThePlayerShouldGetTheirStatsAndConditions)
                .ExecuteAsync();
        }

        private async Task AnIceBreakerStartsAsync()
        {
            var before = Announcements().Count;
            Assert.IsTrue(_service.TryStart(true));
            for (var i = 0; i < 200 && Announcements().Count == before; i++)
            {
                await Task.Delay(10);
            }
        }

        private async Task ItEndsAsync()
        {
            for (var i = 0; i < 200 && _service.IsRunning; i++)
            {
                World.Clock.AdvanceSeconds(30);
                await Task.Delay(10);
            }

            Assert.IsFalse(_service.IsRunning);
        }

        private Task ThePlayerJoinsAsync() => _service.JoinAsync(_player);

        private Task ThePlayerIsFrozenAsync()
        {
            _player.Character.Hp = 0;
            _player.Character.IsAlive = false;
            return _service.FreezeAsync(_player.Character);
        }

        private List<MsgiPacket> Announcements() =>
            _player.LastPackets.OfType<MsgiPacket>()
                .Where(p => p.Message == Game18NConstString.IceBreakerWillStartForLevels)
                .ToList();

        private void PlayersShouldHearItStartsIn_MinutesForBracket_(int minutes, int bracket)
        {
            var announcement = Announcements().Last();
            Assert.AreEqual(9, announcement.ArgumentType);
            CollectionAssert.AreEqual(
                new[]
                {
                    ((int)Game18NConstString.InMinutes).ToString(), minutes.ToString(),
                    _rewards.GetLevelMinimum(bracket).ToString(), _rewards.GetLevelMaximum(bracket).ToString(),
                },
                Enumerable.Range(0, 4).Select(i => announcement.Game18NArguments[i]?.ToString()).ToArray());
        }

        private void TheAnnouncementShouldBeSentAs_(MessageType type) =>
            Assert.IsTrue(Announcements().Any(p => p.Type == type));

        private void NoAnnouncementShouldBeSentAs_(MessageType type) =>
            Assert.IsFalse(Announcements().Any(p => p.Type == type));

        private void ThePlayerShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_player.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheMapShouldSeeThePlayerRevived() =>
            PacketAssert.AreEqual(new RevivePacket { VisualType = VisualType.Player, VisualId = _player.Character.VisualId, Data = 0 },
                _map.LastPackets.OfType<RevivePacket>().Single());

        private void TheMapShouldBeToldThePlayerIsFrozen()
        {
            var told = _map.LastPackets.OfType<Msgi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.IsFrozen, told.Message);
            Assert.AreEqual(_player.Character.Name, told.Game18NArguments[0]?.ToString());
        }

        private void ThePlayerShouldGetTheirStatsAndConditions()
        {
            Assert.IsTrue(_player.LastPackets.OfType<StatPacket>().Any());
            Assert.IsTrue(_player.LastPackets.OfType<CondPacket>().Any());
        }
    }
}
