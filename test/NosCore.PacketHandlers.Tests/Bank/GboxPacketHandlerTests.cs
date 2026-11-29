//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BankService;
using NosCore.PacketHandlers.Bank;
using NosCore.Packets.ClientPackets.Bank;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Bank
{
    [TestClass]
    public class GboxPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IBankGoldService> BankGoldService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            BankGoldService = World.Freeze<Mock<IBankGoldService>>();
        }

        [TestMethod]
        public async Task GboxIsHandedToTheBankGoldService()
        {
            await new Spec("A gbox packet hands its action, units and confirmation to the bank gold service")
                .WhenAsync(AConfirmedWithdrawalIsSent)
                .Then(TheBankGoldServiceShouldMoveTheGold)
                .ExecuteAsync();
        }

        private Task AConfirmedWithdrawalIsSent() =>
            World.Create<GboxPacketHandler>().ExecuteAsync(
                new GboxPacket { Type = BankActionType.WithdrawGold, Amount = 500, Mode = true }, Session);

        private void TheBankGoldServiceShouldMoveTheGold() =>
            BankGoldService.Verify(s => s.MoveGoldAsync(Session, BankActionType.WithdrawGold, 500, true), Times.Once);
    }
}
