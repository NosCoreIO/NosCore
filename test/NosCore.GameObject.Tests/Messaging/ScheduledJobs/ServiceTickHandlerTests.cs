//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.MailService;
using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MaintenanceService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class ServiceTickHandlerTests
    {
        private TestWorld World;
        private ClientSession _playing;
        private ClientSession _loading;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _playing = await World.CreateSessionAsync();
            _loading = await World.CreateSessionAsync();
            _playing.Life.TryFire(SessionTrigger.StartGame);
            World.Freeze<Mock<ISessionRegistry>>()
                .Setup(s => s.GetSessions(It.IsAny<Func<ClientSession, bool>?>()))
                .Returns(() => new[] { _playing, _loading });
        }

        [TestMethod]
        public async Task ExpiredItemsAreRemovedOnlyFromPlayersInTheGame()
        {
            var expired = World.Freeze<Mock<IExpiredItemService>>();
            var playing = _playing.Character;

            await World.Create<RemoveExpiredItemsHandler>().Handle(new RemoveExpiredItemsMessage());

            expired.Verify(e => e.RemoveExpiredAsync(playing), Times.Once);
            expired.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task APlayerWhoLeftKeepsTheirExpiredItemsUntilNextTime()
        {
            var expired = World.Freeze<Mock<IExpiredItemService>>();
            _playing.ClearPlayerEntity();

            await World.Create<RemoveExpiredItemsHandler>().Handle(new RemoveExpiredItemsMessage());

            expired.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task EachTickReachesItsService()
        {
            var timeSpaces = World.Freeze<Mock<IScriptedInstanceService>>();
            var maintenance = World.Freeze<Mock<IMaintenanceService>>();
            var factionWar = World.Freeze<Mock<IFactionWarService>>();
            var parcels = World.Freeze<Mock<IParcelPostService>>();

            await World.Create<TickTimeSpacesHandler>().Handle(new TickTimeSpacesMessage());
            await World.Create<TickMaintenanceHandler>().Handle(new TickMaintenanceMessage());
            await World.Create<TickFactionWarHandler>().Handle(new TickFactionWarMessage());
            await World.Create<RetryHeldParcelsHandler>().Handle(new RetryHeldParcelsMessage());

            timeSpaces.Verify(t => t.TickAsync(), Times.Once);
            maintenance.Verify(m => m.TickAsync(), Times.Once);
            factionWar.Verify(f => f.TickAsync(), Times.Once);
            parcels.Verify(p => p.RetryAsync(), Times.Once);
        }
    }
}
