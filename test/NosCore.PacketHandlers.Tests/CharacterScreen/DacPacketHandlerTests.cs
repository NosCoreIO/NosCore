//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Dao;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.AuthService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Shared.Enumerations;
using NosCore.Networking.SessionRef;
using NosCore.PacketHandlers.CharacterScreen;
using NosCore.Packets.ClientPackets.Infrastructure;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.CharacterScreen
{
    [TestClass]
    public class DacPacketHandlerTests
    {
        private TestWorld World;
        private Mock<ILogger<WorldEntryService>> Logger;
        private DacPacketHandler DacPacketHandler;
        private ClientSession Session;
        private Mock<IAuthHub> AuthHttpClient;
        private Mock<IPubSubHub> PubSubHub;
        private Mock<IChannelHub> ChannelHub;
        private string AccountName;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            AccountName = Session.Account.Name;
            await World.CharacterDao.TryInsertOrUpdateAsync(CharacterMapping.Save(Session.Character)).OrThrowAsync();
            Session.ClearPlayerEntity();
            Session.Account = null;
            Logger = World.Freeze<Mock<ILogger<WorldEntryService>>>();
            AuthHttpClient = World.Freeze<Mock<IAuthHub>>();
            PubSubHub = World.PubSubHub;
            ChannelHub = World.ChannelHub;
            ChannelHub.Setup(o => o.GetCommunicationChannels()).ReturnsAsync(new List<ChannelInfo>());
            PubSubHub.Setup(o => o.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>());
            PubSubHub.Setup(o => o.SubscribeAsync(It.IsAny<Subscriber>())).ReturnsAsync(true);
            World.Freeze<Mock<IPenaltyService>>();
            World.Freeze<Mock<NosCore.GameObject.Services.CharacterService.ICharacterSelectionService>>();
            World.Inject<ISessionRefHolder>(new SessionRefHolder());
            World.UseReal<IWorldEntryService, WorldEntryService>();
            DacPacketHandler = World.Create<DacPacketHandler>();
        }

        [TestMethod]
        public async Task ConnectionWithAlreadyConnectedAccountShouldFail()
        {
            await new Spec("Connection with already connected account should fail")
                .Given(AccountIsInWaitingState)
                .And(AccountIsAlreadyConnected)
                .WhenAsync(ConnectingWithAccount)
                .Then(AlreadyConnectedErrorShouldBeLogged)
                .And(AccountShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithInvalidAccountShouldFail()
        {
            await new Spec("Connection with invalid account should fail")
                .WhenAsync(ConnectingWithFakeAccount)
                .Then(InvalidAccountErrorShouldBeLogged)
                .And(AccountShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithNotInWaitingAccountShouldFail()
        {
            await new Spec("Connection with not in waiting account should fail")
                .WhenAsync(ConnectingWithAccount)
                .Then(InvalidPasswordErrorShouldBeLogged)
                .And(AccountShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithAccountTheAuthHubRefusesShouldFail()
        {
            await new Spec("Connection with account the auth hub refuses should fail")
                .Given(AccountIsNotInWaitingState)
                .WhenAsync(ConnectingWithAccount)
                .Then(InvalidPasswordErrorShouldBeLogged)
                .And(AccountShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithWaitingAccountShouldSucceed()
        {
            await new Spec("Connection with waiting account should succeed")
                .Given(AccountIsInWaitingState)
                .WhenAsync(ConnectingWithAccount)
                .Then(AccountShouldBeSet)
                .And(MfaShouldBeValidated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionToAFullChannelShouldFail()
        {
            await new Spec("Connection to a channel holding its account limit should fail")
                .Given(AccountIsInWaitingState)
                .And(TheChannelIsFull)
                .WhenAsync(ConnectingWithAccount)
                .Then(FullChannelShouldBeLogged)
                .And(AccountShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AModeratorEntersAFullChannel()
        {
            await new Spec("A moderator enters a channel holding its account limit")
                .Given(AccountIsInWaitingState)
                .And(TheChannelIsFull)
                .AndAsync(TheAccountIsAModerator)
                .WhenAsync(ConnectingWithAccount)
                .Then(AccountShouldBeSet)
                .ExecuteAsync();
        }

        private void TheChannelIsFull()
        {
            World.WorldConfiguration.Value.ConnectedAccountLimit = 1;
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = "someone-else",
                SessionId = 999,
                Sender = Session,
                AccountName = "someone-else",
                Disconnect = () => Task.CompletedTask,
            });
        }

        private async Task TheAccountIsAModerator()
        {
            var account = (await World.AccountDao.FirstOrDefaultAsync(s => s.Name == AccountName)).NotNull();
            account.Authority = AuthorityType.Moderator;
            await World.AccountDao.TryInsertOrUpdateAsync(account).OrThrowAsync();
        }

        private void FullChannelShouldBeLogged()
        {
            var expected = (string)World.LogLanguageLocalizer[LogLanguageKey.WORLD_ENTRY_REFUSED_FULL];
            Logger.Verify(o => o.Log(
                    LogLevel.Warning,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v != null && v.ToString().NotNull().Contains(expected)),
                    It.IsAny<System.Exception?>(),
                    It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()),
                Times.Once);
        }

        private void AccountIsAlreadyConnected()
        {
            PubSubHub.Setup(o => o.SubscribeAsync(It.Is<Subscriber>(x => x.Name == AccountName))).ReturnsAsync(false);
        }

        private void AccountIsNotInWaitingState()
        {
            AuthHttpClient.Setup(authHttpClient => authHttpClient
                    .RedeemChannelChangeAsync(It.IsAny<string>()))
                .ReturnsAsync((WorldEntryGrant?)null);
        }

        private void AccountIsInWaitingState()
        {
            AuthHttpClient.Setup(authHttpClient => authHttpClient
                    .RedeemChannelChangeAsync(AccountName))
                .ReturnsAsync(new WorldEntryGrant(true));
        }

        private async Task ConnectingWithAccount()
        {
            var packet = new DacPacket(AccountName)
            {
                Slot = 0,
            };
            await DacPacketHandler.ExecuteAsync(packet, Session);
        }

        private async Task ConnectingWithFakeAccount()
        {
            var packet = new DacPacket("fakeName")
            {
                Slot = 2,
            };
            await DacPacketHandler.ExecuteAsync(packet, Session);
        }

        private void AlreadyConnectedErrorShouldBeLogged()
        {
            var expected = (string)World.LogLanguageLocalizer[LogLanguageKey.ALREADY_CONNECTED];
            Logger.Verify(o => o.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v != null && v.ToString().NotNull().Contains(expected)),
                    It.IsAny<System.Exception?>(),
                    It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()),
                Times.Once);
        }

        private void InvalidAccountErrorShouldBeLogged()
        {
            var expected = (string)World.LogLanguageLocalizer[LogLanguageKey.INVALID_ACCOUNT];
            Logger.Verify(o => o.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v != null && v.ToString().NotNull().Contains(expected)),
                    It.IsAny<System.Exception?>(),
                    It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()),
                Times.Once);
        }

        private void InvalidPasswordErrorShouldBeLogged()
        {
            var expected = (string)World.LogLanguageLocalizer[LogLanguageKey.INVALID_PASSWORD];
            Logger.Verify(o => o.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v != null && v.ToString().NotNull().Contains(expected)),
                    It.IsAny<System.Exception?>(),
                    It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()),
                Times.Once);
        }

        private void AccountShouldBeNull()
        {
            Assert.IsFalse(Session.HasAccount);
        }

        private void MfaShouldBeValidated()
        {
            Assert.IsTrue(Session.Auth.MfaValidated);
        }

        private void AccountShouldBeSet()
        {
            Assert.IsTrue(Session.HasAccount);
        }
    }
}
