//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Ticks
{
    [TestClass]
    public class BuffTickTests
    {
        private static readonly CardDto TenSeconds = new() { CardId = 136, Duration = 100 };

        private TestWorld World;
        private ClientSession Session;
        private IBuffService Buffs;
        private Mock<IVitalityService> Vitality;
        private Mock<IHeatService> Heat;
        private BuffTick Tick;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Vitality = World.Freeze<Mock<IVitalityService>>();
            Heat = World.Freeze<Mock<IHeatService>>();
            Buffs = World.UseReal<IBuffService, BuffService>().Create<IBuffService>();
            Tick = World.Create<BuffTick>();
        }

        private async Task ABuffRunsOutAsync()
        {
            await Buffs.ApplyAsync(Session.Character, TenSeconds, Array.Empty<BCardDto>(), null);
            Session.LastPackets.Clear();
            World.Clock.AdvanceSeconds(10);
            await Tick.TickAsync(Session.Character.MapInstance, World.Clock.GetCurrentInstant());
        }

        private bool IsThePlayer(PlayerComponentBundle player) => player.CharacterId == Session.Character.CharacterId;

        [TestMethod]
        public async Task AnExpiredBuffRefreshesThePlayersStats()
        {
            await ABuffRunsOutAsync();

            Assert.IsFalse(Buffs.GetActiveBuffs(Session.Character).Any());
            Assert.AreEqual(1, Session.LastPackets.OfType<ScPacket>().Count());
            Vitality.Verify(v => v.RefreshAndNotifyAsync(It.Is<PlayerComponentBundle>(p => IsThePlayer(p))), Times.Once);
            Heat.Verify(h => h.RefreshAsync(It.Is<PlayerComponentBundle>(p => IsThePlayer(p))), Times.Once);
        }

        [TestMethod]
        public async Task ABuffStillRunningChangesNothing()
        {
            await Buffs.ApplyAsync(Session.Character, TenSeconds, Array.Empty<BCardDto>(), null);
            Session.LastPackets.Clear();
            World.Clock.AdvanceSeconds(5);

            await Tick.TickAsync(Session.Character.MapInstance, World.Clock.GetCurrentInstant());

            Assert.AreEqual(1, Buffs.GetActiveBuffs(Session.Character).Count);
            Assert.IsFalse(Session.LastPackets.OfType<ScPacket>().Any());
            Vitality.Verify(v => v.RefreshAndNotifyAsync(It.IsAny<PlayerComponentBundle>()), Times.Never);
        }

        [TestMethod]
        public async Task ARiderIsToldTheirSpeedAgain()
        {
            Session.Character.Mount();

            await ABuffRunsOutAsync();

            Assert.AreEqual(1, Session.LastPackets.OfType<CondPacket>().Count());
        }

        [TestMethod]
        public async Task SomeoneOnFootIsNotSentTheirSpeed()
        {
            await ABuffRunsOutAsync();

            Assert.IsFalse(Session.LastPackets.OfType<CondPacket>().Any());
        }
    }
}
