//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.PacketHandlers.Game;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Game
{
    [TestClass]
    public class FbPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IInstanceExitService> Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Service = World.Freeze<Mock<IInstanceExitService>>();
        }

        [TestMethod]
        public async Task TheTeamWindowsLeaveButtonLeavesTheBattle()
        {
            await new Spec("A Rainbow Battle player pressing leave in the team window leaves the battle")
                .Given(TheCharacterFightsForTheRedTeam)
                .WhenAsync(Pressing_, FbRequestType.Leave)
                .Then(TheCharacterLeavesOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingAnEnteredBattleLeavesIt()
        {
            await new Spec("The same button once the battle has been entered also leaves it")
                .Given(TheCharacterFightsForTheRedTeam)
                .WhenAsync(Pressing_, FbRequestType.LeaveBattle)
                .Then(TheCharacterLeavesOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OutsideABattleNothingHappens()
        {
            await new Spec("A character in no Rainbow Battle is not sent anywhere")
                .WhenAsync(Pressing_, FbRequestType.Leave)
                .Then(TheCharacterStays)
                .ExecuteAsync();
        }

        private void TheCharacterFightsForTheRedTeam() => Session.Character.RainbowBattleTeam = RainbowBattleTeamType.Red;

        private Task Pressing_(FbRequestType type) =>
            World.Create<FbPacketHandler>().ExecuteAsync(new FbPacket { Type = type, CharacterId = 1 }, Session);

        private void TheCharacterLeavesOnce() => Service.Verify(s => s.LeaveAsync(Session), Times.Once);

        private void TheCharacterStays() => Service.Verify(s => s.LeaveAsync(Session), Times.Never);
    }
}
