//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.WebApi;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.AuthService;
using NosCore.Networking;
using NosCore.Networking.SessionRef;
using NosCore.PacketHandlers.CharacterScreen;
using NosCore.Packets;
using NosCore.Packets.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.CharacterScreen
{
    [TestClass]
    public class EntryPointSequenceTests
    {
        private TestWorld World;
        private const int SessionId = 70;
        private ClientSession Session;
        private IAuthHub AuthHub;
        private WorldPacketHandlingStrategy Strategy;
        private string AccountName;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            AuthHub = new AuthHub(World.Create<AuthCodeService>(), new MasterClientList());
            var sessionRefHolder = new SessionRefHolder();
            var pubSubHub = World.PubSubHub;
            pubSubHub.Setup(o => o.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>());
            pubSubHub.Setup(o => o.SubscribeAsync(It.IsAny<Subscriber>())).ReturnsAsync(true);
            World.Inject(AuthHub);
            World.Inject<ISessionRefHolder>(sessionRefHolder);
            World.UseReal<IWorldEntryService, WorldEntryService>();
            Session = await World.CreateSessionAsync(new List<IPacketHandler>
            {
                World.Create<EntryPointPacketHandler>()
            });
            AccountName = Session.Account.Name;
            Session.ClearPlayerEntity();
            Session.Account = null;
            sessionRefHolder[Session.SessionKey] = new RegionTypeMapping(SessionId, RegionType.EN);
            Strategy = new WorldPacketHandlingStrategy(NullLogger<WorldPacketHandlingStrategy>.Instance,
                World.LogLanguageLocalizer, sessionRefHolder, World.ActionLog.Object, World.Create<ISerializer>());
        }

        [TestMethod]
        public async Task PasswordLoginEntersTheWorld()
        {
            await new Spec("Password login enters the world")
                .GivenAsync(LoginServerAcceptedThePasswordAsync)
                .WhenAsync(ClientSendsItsPasswordAsync)
                .Then(AccountShouldHaveEntered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PasswordLoginTheLoginServerDidNotAcceptIsRefused()
        {
            await new Spec("Password login the login server did not accept is refused")
                .WhenAsync(ClientSendsItsPasswordAsync)
                .Then(AccountShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PasswordLoginWithAWrongPasswordIsRefused()
        {
            await new Spec("Password login with a wrong password is refused")
                .GivenAsync(LoginServerAcceptedThePasswordAsync)
                .WhenAsync(ClientSendsAWrongPasswordAsync)
                .Then(AccountShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LauncherLoginEntersWithTheSessionTheLoginServerAnnounced()
        {
            await new Spec("Launcher login enters with the session the login server announced")
                .GivenAsync(LoginServerAnnouncedTheSessionAsync)
                .WhenAsync(ClientSendsTheLauncherMarkerAsync)
                .Then(AccountShouldHaveEntered)
                .ExecuteAsync();
        }

        private Task LoginServerAcceptedThePasswordAsync() => AuthHub.SetAwaitingWorldEntryAsync(AccountName, SessionId);

        private async Task LoginServerAnnouncedTheSessionAsync()
        {
            var authCode = Guid.NewGuid().ToString();
            await AuthHub.StoreAuthCodeAsync(authCode, AccountName);
            await AuthHub.GetAwaitingConnectionAsync(AccountName, authCode, SessionId);
        }

        private Task ClientSendsItsPasswordAsync() => EnteringTheWorldAsync("test");

        private Task ClientSendsAWrongPasswordAsync() => EnteringTheWorldAsync("wrong");

        private Task ClientSendsTheLauncherMarkerAsync() => EnteringTheWorldAsync("thisisgfmode");

        private async Task EnteringTheWorldAsync(string passwordSlot)
        {
            foreach (var packet in new IPacket[]
                     {
                         new UnresolvedPacket { KeepAliveId = 5000, Header = SessionId.ToString(CultureInfo.InvariantCulture), Body = "" },
                         new UnresolvedPacket { KeepAliveId = 5001, Header = AccountName, Body = "" },
                         new UnresolvedPacket { KeepAliveId = 5002, Header = passwordSlot, Body = "" },
                     })
            {
                await Strategy.HandlePacketAsync(packet, Session, true);
            }
        }

        private void AccountShouldHaveEntered()
        {
            Assert.AreEqual(AccountName, Session.Account?.Name);
        }

        private void AccountShouldBeRefused()
        {
            Assert.IsFalse(Session.HasAccount);
        }
    }
}
