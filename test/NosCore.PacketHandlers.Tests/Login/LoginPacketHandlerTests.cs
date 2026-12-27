//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Configuration;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.LoginService;
using NosCore.PacketHandlers.Login;
using NosCore.Packets.ClientPackets.Login;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Login
{
    // The rules are tested on LoginService; these check what each login packet asks of it.
    [TestClass]
    public class LoginPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<ILoginService> Login;
        private readonly LoginConfiguration Configuration = new() { Database = new() };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Login = World.Freeze<Mock<ILoginService>>();
            World.Inject<IOptions<LoginConfiguration>>(Options.Create(Configuration));
        }

        [TestMethod]
        public async Task APasswordLoginIsHandedOverWithTheAccountName()
        {
            var version = new ClientVersionSubPacket { Major = 1 };

            await World.Create<NoS0575PacketHandler>().ExecuteAsync(new NoS0575Packet
            {
                Username = "Account",
                Password = "HASH",
                Md5String = "md5",
                ClientVersion = version,
                RegionType = RegionType.FR
            }, Session);

            Login.Verify(s => s.LoginAsync("Account", "md5", version, Session, "HASH", false, RegionType.FR), Times.Once);
        }

        [TestMethod]
        public async Task APasswordLoginWithoutAPasswordIsRefused()
        {
            await World.Create<NoS0575PacketHandler>().ExecuteAsync(new NoS0575Packet { Username = "Account" }, Session);

            TheLoginShouldFailWith(LoginFailType.AccountOrPasswordWrong);
        }

        [TestMethod]
        public async Task APasswordLoginIsRefusedWhenOnlyTokensAreAccepted()
        {
            Configuration.EnforceNewAuth = true;

            await World.Create<NoS0575PacketHandler>().ExecuteAsync(new NoS0575Packet { Username = "Account", Password = "HASH" }, Session);

            TheLoginShouldFailWith(LoginFailType.OldClient);
        }

        [TestMethod]
        public async Task ATokenLoginIsHandedOverWithoutAnAccountName()
        {
            await World.Create<NoS0577PacketHandler>().ExecuteAsync(new NoS0577Packet
            {
                AuthToken = "token",
                Md5String = "md5",
                RegionType = RegionType.DE
            }, Session);

            Login.Verify(s => s.LoginAsync(null, "md5", It.IsAny<ClientVersionSubPacket?>(), Session, "token", true, RegionType.DE),
                Times.Once);
        }

        [TestMethod]
        public async Task ATokenLoginWithoutATokenIsRefused()
        {
            await World.Create<NoS0577PacketHandler>().ExecuteAsync(new NoS0577Packet(), Session);

            TheLoginShouldFailWith(LoginFailType.AccountOrPasswordWrong);
        }

        private void TheLoginShouldFailWith(LoginFailType reason)
        {
            PacketAssert.AreEqual(new FailcPacket { Type = reason }, Session.LastPackets.OfType<FailcPacket>().Single());
            Login.VerifyNoOtherCalls();
        }
    }
}
