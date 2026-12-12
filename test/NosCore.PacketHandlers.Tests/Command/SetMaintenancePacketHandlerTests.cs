//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NodaTime;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MaintenanceService;
using NosCore.PacketHandlers.Command;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class SetMaintenancePacketHandlerTests
    {
        private TestWorld World;
        private SetMaintenancePacketHandler Handler;
        private ClientSession Session;
        private Mock<IMaintenanceService> Maintenance;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Maintenance = World.Freeze<Mock<IMaintenanceService>>();
            Handler = World.Create<SetMaintenancePacketHandler>();
        }

        [TestMethod]
        public async Task SetMaintenancePassesScopeAndModeToTheService()
        {
            await new Spec("Set-maintenance passes its scope and mode to the maintenance service, with no delay")
                .WhenAsync(SettingMaintenance_, true, true)
                .Then(TheServiceShouldBeAskedFor_, true, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SetMaintenanceCanDisableAndScopeLocally()
        {
            await new Spec("Lifting the maintenance on this channel passes (false, false)")
                .WhenAsync(SettingMaintenance_, false, false)
                .Then(TheServiceShouldBeAskedFor_, false, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADelayIsHandedToTheService()
        {
            await new Spec("A delay in seconds is handed to the service, which counts it down")
                .WhenAsync(SettingMaintenance_In_Seconds, false, 300)
                .Then(TheServiceShouldBeAskedFor_In_Seconds, false, 300)
                .ExecuteAsync();
        }

        private async Task SettingMaintenance_(bool isGlobal, bool mode)
        {
            await Handler.ExecuteAsync(new SetMaintenancePacket
            {
                IsGlobal = isGlobal,
                MaintenanceMode = mode,
            }, Session);
        }

        private async Task SettingMaintenance_In_Seconds(bool isGlobal, int seconds)
        {
            await Handler.ExecuteAsync(new SetMaintenancePacket
            {
                IsGlobal = isGlobal,
                MaintenanceMode = true,
                DelayInSeconds = seconds,
            }, Session);
        }

        private void TheServiceShouldBeAskedFor_(bool expectedGlobal, bool expectedMode) =>
            Maintenance.Verify(x => x.SetMaintenanceAsync(expectedGlobal, expectedMode, null), Times.Once);

        private void TheServiceShouldBeAskedFor_In_Seconds(bool expectedGlobal, int seconds) =>
            Maintenance.Verify(x => x.SetMaintenanceAsync(expectedGlobal, true, Duration.FromSeconds(seconds)), Times.Once);
    }
}
