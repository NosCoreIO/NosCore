//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Core.Configuration;
using NosCore.Core.Encryption;
using NosCore.Dao.Interfaces;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.AuthService;
using NosCore.GameObject.Services.LoginService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Networking;
using NosCore.Networking.SessionRef;
using NosCore.Packets.ClientPackets.Login;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.LoginService
{
    [TestClass]
    public class PasswordLoginTests
    {
        private TestWorld World;
        private string Password;
        private Mock<IAuthHub> AuthHttpClient;
        private Mock<IPubSubHub> PubSubHub;
        private IOptions<LoginConfiguration> LoginConfiguration;
        private NosCore.GameObject.Services.LoginService.LoginService Login;
        private ClientSession Session;
        private Mock<IChannelHub> ChannelHub;
        private SessionRefHolder SessionRefHolder;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Password = new Sha512Hasher().Hash("test").ToUpperInvariant();
            Session = await World.CreateSessionAsync();
            AuthHttpClient = new Mock<IAuthHub>().WithoutGuessLimit();
            World.Inject(AuthHttpClient.Object);
            PubSubHub = World.PubSubHub;
            LoginConfiguration = Options.Create(new LoginConfiguration { Database = new() });
            SessionRefHolder = new SessionRefHolder();
            ChannelHub = new Mock<IChannelHub>();
            SessionRefHolder[Session.Channel.NotNull().Id] = new RegionTypeMapping(Session.SessionId, RegionType.EN);
            Login = new NosCore.GameObject.Services.LoginService.LoginService(LoginConfiguration,
                    World.AccountDao,
                    AuthHttpClient.Object, PubSubHub.Object, ChannelHub.Object, World.CharacterDao, SessionRefHolder,
                    World.Create<NosCore.GameObject.Services.PenaltyService.PenaltyService>(), World.Create<PasswordSignInService>(), World.Create<IDaoTransactionScope>(), World.Clock);
        }

        [TestMethod]
        public async Task LoginWithOldClientShouldFail()
        {
            await new Spec("Login with old client should fail")
                .Given(ClientVersionIsSet)
                .WhenAsync(LoggingInWithUppercaseNameAsync)
                .Then(ShouldReceiveOldClientError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginWithNoAccountShouldFail()
        {
            await new Spec("Login with no account should fail")
                .WhenAsync(LoggingInWithFakeAccountAsync)
                .Then(ShouldReceiveAccountWrongError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginWithWrongCapsGetsTheSameAnswerAsAnUnknownAccount()
        {
            await new Spec("Login with wrong caps gets the same answer as an unknown account")
                .WhenAsync(LoggingInWithUppercaseNameAsync)
                .Then(ShouldReceiveAccountWrongError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginWithWrongPasswordShouldFail()
        {
            await new Spec("Login with wrong password should fail")
                .WhenAsync(LoggingInWithWrongPasswordAsync)
                .Then(ShouldReceiveAccountWrongError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginWithCorrectCredentialsShouldSucceed()
        {
            await new Spec("Login with correct credentials should succeed")
                .Given(ServerIsAvailable)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(ShouldReceiveNsTestPacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACorrectPasswordLetsTheSessionIntoTheWorld()
        {
            await new Spec("A correct password lets the session into the world")
                .Given(ServerIsAvailable)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(TheWorldShouldExpectTheSessionWithoutMfa)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARightPasswordIsRefusedOnceTheMasterSaysTheGuessesAreSpent()
        {
            await new Spec("A right password is refused once the master says the guesses are spent")
                .Given(ServerIsAvailable)
                .And(TheGuessesAreSpent)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(ShouldReceiveAccountWrongError)
                .ExecuteAsync();
        }

        private void TheWorldShouldExpectTheSessionWithoutMfa() =>
            AuthHttpClient.Verify(s => s.SetAwaitingWorldEntryAsync(Session.Account.Name, Session.SessionId), Times.Once);

        private void TheGuessesAreSpent() =>
            AuthHttpClient.Setup(s => s.TryPasswordGuessAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(false);

        [TestMethod]
        public async Task LoginDuringATimedBanShouldFail()
        {
            await new Spec("Login during a timed ban should fail")
                .Given(ServerIsAvailable)
                .AndAsync(TheAccountIsBannedFor_Days, 3)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(ShouldReceiveBannedError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginAfterATimedBanShouldSucceed()
        {
            await new Spec("Login after a timed ban should succeed")
                .Given(ServerIsAvailable)
                .AndAsync(TheAccountIsBannedFor_Days, 3)
                .And(Time_Passes, NodaTime.Duration.FromDays(3))
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(ShouldReceiveNsTestPacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginWhenTheAccountsSessionDoesNotCloseShouldFail()
        {
            await new Spec("Login when the account's session does not close should fail")
                .Given(AccountIsAlreadyConnected)
                .WhenAsync(LoggingInWhileTimePassesAsync)
                .Then(ShouldReceiveAlreadyConnectedError)
                .And(TheAccountsSessionShouldBeAskedToClose)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginTakesTheAccountOverFromTheSessionHoldingIt()
        {
            await new Spec("Login takes the account over from the session holding it")
                .Given(AccountIsConnectedUntilItsSessionIsAskedToClose)
                .WhenAsync(LoggingInWhileTimePassesAsync)
                .Then(ShouldReceiveNsTestPacket)
                .And(TheAccountsSessionShouldBeAskedToClose)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APasswordAloneDoesNotEndTheSessionOfAnAccountWithASecondFactor()
        {
            await new Spec("A password alone does not end the session of an account with a second factor")
                .Given(AccountIsAlreadyConnected)
                .AndAsync(TheAccountHasASecondFactorAsync)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(ShouldReceiveNsTestPacket)
                .And(NoSessionShouldBeAskedToClose)
                .ExecuteAsync();
        }

        private async Task TheAccountHasASecondFactorAsync()
        {
            var stored = (await World.AccountDao.FirstOrDefaultAsync(a => a.AccountId == Session.Account.AccountId)).NotNull();
            stored.MfaSecret = TestMfa.CreateSecret();
            await World.AccountDao.TryInsertOrUpdateAsync(stored).OrThrowAsync();
        }

        [TestMethod]
        public async Task LoginKeepsWhatTheClosedSessionSavedOnItsAccount()
        {
            await new Spec("Login keeps what the closed session saved on its account")
                .Given(AccountIsConnectedUntilItsSessionIsAskedToClose)
                .And(ClosingTheSessionBanks_Gold, 3000L)
                .WhenAsync(LoggingInWhileTimePassesAsync)
                .Then(ShouldReceiveNsTestPacket)
                .AndAsync(TheStoredBankShouldHold_Gold, 3000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginKeepsWhatASessionSavedWhileThePasswordWasChecked()
        {
            await new Spec("Login keeps what a session on its way out saved while the password was being checked")
                .Given(ServerIsAvailable)
                .And(ASessionBanks_GoldDuringThePasswordCheck, 3000L)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(ShouldReceiveNsTestPacket)
                .AndAsync(TheStoredBankShouldHold_Gold, 3000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginOnAFreeAccountClosesNoSession()
        {
            await new Spec("Login on a free account closes no session")
                .Given(ServerIsAvailable)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(ShouldReceiveNsTestPacket)
                .And(NoSessionShouldBeAskedToClose)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHalfFullChannelShowsItsLoadInTheServerList()
        {
            await new Spec("A half full channel shows its load in the server list")
                .Given(Channel_Has_AccountsConnectedOutOf100, 1L, 50)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(World_ShouldShowColour, 1, 10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelCountsOnlyTheAccountsConnectedToIt()
        {
            await new Spec("A channel counts only the accounts connected to it")
                .Given(Channel_Has_AccountsConnectedOutOf100, 1L, 100)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(World_ShouldShowColour, 1, 20)
                .And(World_ShouldShowColour, 2, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginWithNoServerShouldFail()
        {
            await new Spec("Login with no server should fail")
                .Given(NoServerIsAvailable)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(ShouldReceiveCantConnectError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginDuringMaintenanceShouldFail()
        {
            await new Spec("Login during maintenance should fail")
                .Given(ServerIsInMaintenance)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(ShouldReceiveMaintenanceError)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LoginDuringMaintenanceAsGmShouldSucceed()
        {
            await new Spec("Login during maintenance as gm should succeed")
                .Given(ServerIsInMaintenance)
                .AndAsync(AccountIsGameMasterAsync)
                .WhenAsync(LoggingInCorrectlyAsync)
                .Then(ShouldReceiveNsTestPacket)
                .ExecuteAsync();
        }

        private void ClientVersionIsSet()
        {
            LoginConfiguration.Value.ClientVersion = new ClientVersionSubPacket { Major = 1 };
        }

        private void ServerIsAvailable()
        {
            ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync(new List<ChannelInfo> { new() { ConnectedAccountLimit = 100, Host = "127.0.0.1", Type = ServerType.WorldServer } });
            PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>());
        }

        private void AccountIsAlreadyConnected()
        {
            ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync(new List<ChannelInfo> { new() { ConnectedAccountLimit = 100, Host = "127.0.0.1", Type = ServerType.WorldServer } });
            PubSubHub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(
                new List<Subscriber>
                    { new() { Name = Session.Account.Name } });
            PubSubHub.Setup(s => s.DisconnectAccountAsync(Session.Account.Name)).ReturnsAsync(true);
        }

        private void AccountIsConnectedUntilItsSessionIsAskedToClose()
        {
            var closed = false;
            ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync(new List<ChannelInfo> { new() { ConnectedAccountLimit = 100, Host = "127.0.0.1", Type = ServerType.WorldServer } });
            PubSubHub.Setup(s => s.DisconnectAccountAsync(Session.Account.Name)).ReturnsAsync(() => closed = true);
            PubSubHub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(() => closed
                ? new List<Subscriber>()
                : new List<Subscriber> { new() { Name = Session.Account.Name } });
        }

        private void ClosingTheSessionBanks_Gold(long gold)
        {
            PubSubHub.Setup(s => s.DisconnectAccountAsync(Session.Account.Name)).Returns(async () =>
            {
                await StoreBankAsync(gold);
                PubSubHub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>());
                return true;
            });
        }

        private void ASessionBanks_GoldDuringThePasswordCheck(long gold) =>
            AuthHttpClient.Setup(s => s.ClearPasswordGuessesAsync(It.IsAny<string>(), It.IsAny<string>()))
                .Returns(() => StoreBankAsync(gold));

        private async Task StoreBankAsync(long gold)
        {
            var stored = (await World.AccountDao.FirstOrDefaultAsync(a => a.AccountId == Session.Account.AccountId)).NotNull();
            stored.BankMoney = gold;
            await World.AccountDao.TryInsertOrUpdateAsync(stored).OrThrowAsync();
        }

        private async Task TheStoredBankShouldHold_Gold(long gold)
        {
            var stored = await World.AccountDao.FirstOrDefaultAsync(a => a.AccountId == Session.Account.AccountId);
            Assert.AreEqual(gold, stored.NotNull().BankMoney);
        }

        private void Channel_Has_AccountsConnectedOutOf100(long channelId, int connected)
        {
            ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync(new List<ChannelInfo>
            {
                new() { Id = 1, ServerId = 1, Name = "S1", Host = "127.0.0.1", Type = ServerType.WorldServer, ConnectedAccountLimit = 99 },
                new() { Id = 2, ServerId = 1, Name = "S1", Host = "127.0.0.1", Type = ServerType.WorldServer, ConnectedAccountLimit = 99 },
            });
            PubSubHub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(Enumerable.Range(1, connected)
                .Select(i => new Subscriber { Id = i, Name = $"player{i}", ChannelId = channelId })
                .ToList());
        }

        private void World_ShouldShowColour(int worldId, int colour)
        {
            var nstest = (NsTestPacket?)Session.LastPackets.FirstOrDefault(s => s is NsTestPacket);
            var line = nstest?.SubPacket?.FirstOrDefault(s => s?.WorldCount == 1 && s.WorldId == worldId);
            Assert.AreEqual(colour, line?.Color);
        }

        private void NoServerIsAvailable()
        {
            ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync(new List<ChannelInfo>());
            PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>());
        }

        private void ServerIsInMaintenance()
        {
            ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync(new List<ChannelInfo> { new() { ConnectedAccountLimit = 100, Host = "127.0.0.1", Type = ServerType.WorldServer, IsMaintenance = true } });
            PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>());
        }

        private async Task AccountIsGameMasterAsync()
        {
            Session.Account.Authority = AuthorityType.GameMaster;
            await World.AccountDao.TryInsertOrUpdateAsync(Session.Account).OrThrowAsync();
        }

        private async Task LoggingInWithUppercaseNameAsync()
        {
            await Login.LoginAsync(Session.Account.Name.ToUpperInvariant(), null, null, Session, Password, false, default);
        }

        private Task LoggingInWhileTimePassesAsync() => World.Clock.PassUntilAsync(LoggingInCorrectlyAsync());

        private void TheAccountsSessionShouldBeAskedToClose()
        {
            PubSubHub.Verify(s => s.DisconnectAccountAsync(Session.Account.Name), Times.Once);
        }

        private void NoSessionShouldBeAskedToClose()
        {
            PubSubHub.Verify(s => s.DisconnectAccountAsync(It.IsAny<string>()), Times.Never);
        }

        private async Task LoggingInWithFakeAccountAsync()
        {
            await Login.LoginAsync("noaccount", null, null, Session, Password, false, default);
        }

        private async Task LoggingInWithWrongPasswordAsync()
        {
            var encryption = new Sha512Hasher();
            await Login.LoginAsync(Session.Account.Name, null, null, Session, encryption.Hash("test1").ToUpperInvariant(), false, default);
        }

        private async Task LoggingInCorrectlyAsync()
        {
            await Login.LoginAsync(Session.Account.Name, null, null, Session, Password, false, default);
        }

        private Task TheAccountIsBannedFor_Days(int days)
        {
            var now = World.Clock.GetCurrentInstant();
            return World.PenaltyLogDao.TryInsertOrUpdateAsync(new NosCore.Data.Dto.PenaltyLogDto
            {
                AccountId = Session.Account.AccountId,
                Penalty = NosCore.Data.Enumerations.Interaction.PenaltyType.Banned,
                DateStart = now,
                DateEnd = now.Plus(NodaTime.Duration.FromDays(days)),
                AdminName = "admin",
                Reason = "test",
            });
        }

        private void Time_Passes(NodaTime.Duration time) => World.Clock.Advance(time);

        private void ShouldReceiveBannedError()
        {
            Assert.IsTrue(((FailcPacket?)Session.LastPackets.FirstOrDefault(s => s is FailcPacket))?.Type ==
                LoginFailType.Banned);
            Assert.IsNull(Session.LastPackets.FirstOrDefault(s => s is NsTestPacket));
        }

        private void ShouldReceiveOldClientError()
        {
            Assert.IsTrue(((FailcPacket?)Session.LastPackets.FirstOrDefault(s => s is FailcPacket))?.Type ==
                LoginFailType.OldClient);
        }

        private void NoPacketsShouldBeSent()
        {
            Assert.IsTrue(Session.LastPackets.Count == 0);
        }

        private void ShouldReceiveAccountWrongError()
        {
            Assert.IsTrue(((FailcPacket?)Session.LastPackets.FirstOrDefault(s => s is FailcPacket))?.Type ==
                LoginFailType.AccountOrPasswordWrong);
        }

        private void ShouldReceiveNsTestPacket()
        {
            Assert.IsNotNull((NsTestPacket?)Session.LastPackets.FirstOrDefault(s => s is NsTestPacket));
        }

        private void ShouldReceiveAlreadyConnectedError()
        {
            Assert.IsTrue(((FailcPacket?)Session.LastPackets.FirstOrDefault(s => s is FailcPacket))?.Type ==
                LoginFailType.AlreadyConnected);
        }

        private void ShouldReceiveCantConnectError()
        {
            Assert.IsTrue(((FailcPacket?)Session.LastPackets.FirstOrDefault(s => s is FailcPacket))?.Type ==
                LoginFailType.CantConnect);
        }

        private void ShouldReceiveMaintenanceError()
        {
            Assert.IsTrue(((FailcPacket?)Session.LastPackets.FirstOrDefault(s => s is FailcPacket))?.Type ==
                LoginFailType.Maintenance);
        }
    }
}
