//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NodaTime.Testing;
using NosCore.Core;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Services.AuthService;
using SpecLight;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class AuthHubTests
    {
        private const string AccountName = "Account";
        private readonly string TokenGuid = Guid.NewGuid().ToString();
        private IAuthCodeService AuthCodeService;
        private AuthHub Hub;
        private const string ChannelKey = "world-channel-2";
        private const string OtherChannelKey = "world-channel-3";
        private string? Result;
        private WorldEntryGrant? Grant;
        private FakeClock Clock;
        private string? SessionIp;
        private static readonly Guid FirstSession = Guid.NewGuid();
        private static readonly Guid NextSession = Guid.NewGuid();
        private Exception? Failure;

        [TestInitialize]
        public void Setup()
        {
            Clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            AuthCodeService = new AuthCodeService(Clock);
            var masterClientList = new MasterClientList();
            masterClientList.Channels[ChannelKey] = new ChannelInfo { Host = "127.0.0.1", Id = 2 };
            masterClientList.Channels[OtherChannelKey] = new ChannelInfo { Host = "127.0.0.1", Id = 3 };
            Hub = new AuthHub(AuthCodeService, masterClientList);
        }

        [TestMethod]
        public async Task GetAwaitingConnectionShouldReturnNullWhenTokenNull()
        {
            await new Spec("Get awaiting connection should return null when token null")
                .WhenAsync(GettingAwaitingConnectionWithNullToken)
                .Then(ShouldReturnNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetAwaitingConnectionShouldReturnNullWhenNoAuthCode()
        {
            await new Spec("Get awaiting connection should return null when no auth code")
                .WhenAsync(GettingAwaitingConnectionWithInvalidAuthCode)
                .Then(ShouldReturnNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetAwaitingConnectionShouldReturnAccountNameWhenAuthCode()
        {
            await new Spec("Get awaiting connection should return account name when auth code")
                .Given(AuthCodeIsStored)
                .WhenAsync(GettingAwaitingConnectionWithValidAuthCode)
                .Then(ShouldReturnAccountName)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetAwaitingConnectionShouldReturnNullWhenNoneSessionTicket()
        {
            await new Spec("Get awaiting connection should return null when none session ticket")
                .WhenAsync(GettingAwaitingConnectionWithNoneSessionTicket)
                .Then(ShouldReturnNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AuthCodeIsAcceptedOnlyOnce()
        {
            await new Spec("Auth code is accepted only once")
                .Given(AuthCodeIsStored)
                .AndAsync(AuthCodeWasRedeemed)
                .WhenAsync(GettingAwaitingConnectionWithValidAuthCode)
                .Then(ShouldReturnNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RedeemedAuthCodeLetsTheIssuedSessionEnterTheWorld()
        {
            await new Spec("Redeemed auth code lets the issued session enter the world")
                .Given(AuthCodeIsStored)
                .AndAsync(AuthCodeWasRedeemed)
                .WhenAsync(RedeemingWorldEntry)
                .Then(EntryShouldBeGranted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WorldEntryIsRefusedForASessionLoginDidNotIssue()
        {
            await new Spec("World entry is refused for a session login did not issue")
                .Given(AuthCodeIsStored)
                .AndAsync(AuthCodeWasRedeemed)
                .WhenAsync(RedeemingWorldEntryWithAnotherSession)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AuthCodeIsAcceptedOnceAmongConcurrentRequests()
        {
            await new Spec("Auth code is accepted once among concurrent requests")
                .Given(AuthCodeIsStored)
                .WhenAsync(SixteenRequestsRedeemTheAuthCodeAtOnce)
                .Then(ExactlyOneRequestShouldSucceed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WorldEntryIsGrantedOnceAmongConcurrentRequests()
        {
            await new Spec("World entry is granted once among concurrent requests")
                .Given(AuthCodeIsStored)
                .AndAsync(AuthCodeWasRedeemed)
                .WhenAsync(SixteenRequestsRedeemTheWorldEntryAtOnce)
                .Then(ExactlyOneRequestShouldSucceed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeIsGrantedOnceAmongConcurrentRequests()
        {
            await new Spec("Channel change is granted once among concurrent requests")
                .GivenAsync(AccountIsMovingToChannel2)
                .WhenAsync(SixteenRequestsRedeemTheChannelChangeAtOnce)
                .Then(ExactlyOneRequestShouldSucceed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WorldEntryIsGrantedOnlyOnce()
        {
            await new Spec("World entry is granted only once")
                .Given(AuthCodeIsStored)
                .AndAsync(AuthCodeWasRedeemed)
                .AndAsync(WorldEntryWasRedeemed)
                .WhenAsync(RedeemingWorldEntry)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WorldEntryIsRefusedWithoutLogin()
        {
            await new Spec("World entry is refused without login")
                .WhenAsync(RedeemingWorldEntry)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeIsGrantedOnTheTargetChannel()
        {
            await new Spec("Channel change is granted on the target channel")
                .GivenAsync(AccountIsMovingToChannel2)
                .WhenAsync(RedeemingChannelChangeOnChannel2)
                .Then(EntryShouldBeGranted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeIsRefusedOnAnotherChannel()
        {
            await new Spec("Channel change is refused on another channel")
                .GivenAsync(AccountIsMovingToChannel2)
                .WhenAsync(RedeemingChannelChangeOnChannel3)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeIsGrantedOnlyOnce()
        {
            await new Spec("Channel change is granted only once")
                .GivenAsync(AccountIsMovingToChannel2)
                .AndAsync(RedeemingChannelChangeOnChannel2)
                .WhenAsync(RedeemingChannelChangeOnChannel2)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SessionIpIsKnownOnceTheWorldRegistersIt()
        {
            await new Spec("Session ip is known once the world registers it")
                .GivenAsync(TheWorldRegistersTheSessionIp)
                .WhenAsync(TheSessionIpIsAsked)
                .Then(TheSessionIpShouldBe, "10.0.0.7")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SessionIpIsForgottenOnceTheWorldUnregistersIt()
        {
            await new Spec("Session ip is forgotten once the world unregisters it")
                .GivenAsync(TheWorldRegistersTheSessionIp)
                .AndAsync(TheWorldUnregistersTheSessionIp)
                .WhenAsync(TheSessionIpIsAsked)
                .Then(NoSessionIpShouldBeKnown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALateReleaseOfTheOldChannelKeepsTheNextChannelsSessionIp()
        {
            await new Spec("A late release of the old channel keeps the next channel's session ip")
                .GivenAsync(TheWorldRegistersTheSessionIp)
                .AndAsync(TheWorldRegistersAnotherSessionIp)
                .AndAsync(TheWorldUnregistersTheSessionIp)
                .WhenAsync(TheSessionIpIsAsked)
                .Then(TheSessionIpShouldBe, "10.0.0.8")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAccountThatNeverEnteredHasNoSessionIp()
        {
            await new Spec("An account that never entered has no session ip")
                .WhenAsync(TheSessionIpIsAsked)
                .Then(NoSessionIpShouldBeKnown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALaterEntryReplacesTheSessionIp()
        {
            await new Spec("A later entry replaces the session ip")
                .GivenAsync(TheWorldRegistersTheSessionIp)
                .AndAsync(TheWorldRegistersAnotherSessionIp)
                .WhenAsync(TheSessionIpIsAsked)
                .Then(TheSessionIpShouldBe, "10.0.0.8")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AuthCodeIsRefusedOnceItHasExpired()
        {
            await new Spec("Auth code is refused once it has expired")
                .Given(AuthCodeIsStored)
                .And(TheAuthCodeLifetimePasses)
                .And(AnotherAuthCodeIsStored)
                .WhenAsync(GettingAwaitingConnectionWithValidAuthCode)
                .Then(ShouldReturnNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AuthCodeIsAcceptedJustBeforeItExpires()
        {
            await new Spec("Auth code is accepted just before it expires")
                .Given(AuthCodeIsStored)
                .And(AlmostTheAuthCodeLifetimePasses)
                .WhenAsync(GettingAwaitingConnectionWithValidAuthCode)
                .Then(ShouldReturnAccountName)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WorldEntryIsRefusedOnceTheLoginHasExpired()
        {
            await new Spec("World entry is refused once the login has expired")
                .Given(AuthCodeIsStored)
                .AndAsync(AuthCodeWasRedeemed)
                .And(TheReadyForAuthLifetimePasses)
                .WhenAsync(RedeemingWorldEntry)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeIsRefusedOnceItHasExpired()
        {
            await new Spec("Channel change is refused once it has expired")
                .GivenAsync(AccountIsMovingToChannel2)
                .And(TheChannelChangeLifetimePasses)
                .WhenAsync(RedeemingChannelChangeOnChannel2)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeIsRefusedOnAnUnknownChannel()
        {
            await new Spec("Channel change is refused on an unknown channel")
                .GivenAsync(AccountIsMovingToChannel2)
                .WhenAsync(RedeemingChannelChangeOnAnUnknownChannel)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeKeepsTheMfaState()
        {
            await new Spec("Channel change keeps the mfa state")
                .GivenAsync(AccountIsMovingToChannel2WithoutMfa)
                .WhenAsync(RedeemingChannelChangeOnChannel2)
                .Then(EntryShouldBeGrantedWithoutMfa)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMalformedAuthCodeIsRefused()
        {
            await new Spec("A malformed auth code is refused")
                .Given(AuthCodeIsStored)
                .WhenAsync(GettingAwaitingConnectionWithAMalformedAuthCode)
                .Then(ShouldReturnNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARawGuidAuthCodeIsAccepted()
        {
            await new Spec("A raw guid auth code is accepted")
                .Given(AuthCodeIsStored)
                .WhenAsync(GettingAwaitingConnectionWithTheRawAuthCode)
                .Then(ShouldReturnAccountName)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMasterCannotRedeemAChannelChangeForItself()
        {
            await new Spec("The master cannot redeem a channel change for itself")
                .WhenAsync(TheMasterRedeemsAChannelChangeWithoutAChannel)
                .Then(TheMasterShouldRefuseToActAsAChannel)
                .ExecuteAsync();
        }

        private Task TheWorldRegistersTheSessionIp() => Hub.RegisterSessionIpAsync(AccountName, FirstSession, "10.0.0.7");

        private Task TheWorldRegistersAnotherSessionIp() => Hub.RegisterSessionIpAsync(AccountName, NextSession, "10.0.0.8");

        private Task TheWorldUnregistersTheSessionIp() => Hub.UnregisterSessionIpAsync(AccountName, FirstSession);

        private async Task TheSessionIpIsAsked() => SessionIp = await Hub.GetSessionIpAsync(AccountName);

        private void TheSessionIpShouldBe(string ip) => Assert.AreEqual(ip, SessionIp);

        private void NoSessionIpShouldBeKnown() => Assert.IsNull(SessionIp);

        private void AnotherAuthCodeIsStored() => AuthCodeService.StoreAuthCode(Guid.NewGuid().ToString(), "Other");

        private void TheAuthCodeLifetimePasses() => Clock.Advance(NosCore.GameObject.Services.AuthService.AuthCodeService.AuthCodeLifetime);

        private void AlmostTheAuthCodeLifetimePasses() =>
            Clock.Advance(NosCore.GameObject.Services.AuthService.AuthCodeService.AuthCodeLifetime - Duration.FromSeconds(1));

        private void TheReadyForAuthLifetimePasses() => Clock.Advance(NosCore.GameObject.Services.AuthService.AuthCodeService.ReadyForAuthLifetime);

        private void TheChannelChangeLifetimePasses() => Clock.Advance(NosCore.GameObject.Services.AuthService.AuthCodeService.ChannelChangeLifetime);

        private Task AccountIsMovingToChannel2WithoutMfa() => Hub.SetAwaitingChannelChangeAsync(AccountName, 2, false);

        private async Task RedeemingChannelChangeOnAnUnknownChannel() =>
            Grant = await Hub.RedeemChannelChangeAsync("world-channel-9", AccountName);

        private void EntryShouldBeGrantedWithoutMfa() => Assert.AreEqual(new WorldEntryGrant(false), Grant);

        private async Task GettingAwaitingConnectionWithAMalformedAuthCode() =>
            Result = await Hub.GetAwaitingConnectionAsync(AccountName, "ABC", 1);

        private async Task GettingAwaitingConnectionWithTheRawAuthCode() =>
            Result = await Hub.GetAwaitingConnectionAsync(AccountName, TokenGuid, 1);

        private async Task TheMasterRedeemsAChannelChangeWithoutAChannel()
        {
            try
            {
                Grant = await Hub.RedeemChannelChangeAsync(AccountName);
            }
            catch (InvalidOperationException e)
            {
                Failure = e;
            }
        }

        private void TheMasterShouldRefuseToActAsAChannel() => Assert.IsInstanceOfType<InvalidOperationException>(Failure);

        private void AuthCodeIsStored()
        {
            AuthCodeService.StoreAuthCode(TokenGuid, AccountName);
        }

        private int Successes;

        private async Task<int> CountSuccessesAsync(Func<Task<bool>> redeem)
        {
            using var start = new ManualResetEventSlim(false);
            var requests = Enumerable.Range(0, 16)
                .Select(_ => Task.Run(() =>
                {
                    start.Wait();
                    return redeem();
                }))
                .ToArray();
            start.Set();
            return (await Task.WhenAll(requests)).Count(success => success);
        }

        private async Task SixteenRequestsRedeemTheAuthCodeAtOnce() =>
            Successes = await CountSuccessesAsync(async () =>
                await Hub.GetAwaitingConnectionAsync(AccountName, TokenGuid, 1) != null);

        private async Task SixteenRequestsRedeemTheWorldEntryAtOnce() =>
            Successes = await CountSuccessesAsync(async () => await Hub.RedeemWorldEntryAsync(AccountName, 1) != null);

        private async Task SixteenRequestsRedeemTheChannelChangeAtOnce() =>
            Successes = await CountSuccessesAsync(async () => await Hub.RedeemChannelChangeAsync(ChannelKey, AccountName) != null);

        private void ExactlyOneRequestShouldSucceed() => Assert.AreEqual(1, Successes);

        private async Task AuthCodeWasRedeemed()
        {
            await GettingAwaitingConnectionWithValidAuthCode();
        }

        private async Task WorldEntryWasRedeemed()
        {
            await RedeemingWorldEntry();
        }

        private async Task RedeemingWorldEntry()
        {
            Grant = await Hub.RedeemWorldEntryAsync(AccountName, 1);
        }

        private async Task RedeemingWorldEntryWithAnotherSession()
        {
            Grant = await Hub.RedeemWorldEntryAsync(AccountName, 3);
        }

        private Task AccountIsMovingToChannel2()
        {
            return Hub.SetAwaitingChannelChangeAsync(AccountName, 2, true);
        }

        private async Task RedeemingChannelChangeOnChannel2()
        {
            Grant = await Hub.RedeemChannelChangeAsync(ChannelKey, AccountName);
        }

        private async Task RedeemingChannelChangeOnChannel3()
        {
            Grant = await Hub.RedeemChannelChangeAsync(OtherChannelKey, AccountName);
        }

        private async Task GettingAwaitingConnectionWithNullToken()
        {
            Result = await Hub.GetAwaitingConnectionAsync(AccountName, null, 1);
        }

        private async Task GettingAwaitingConnectionWithInvalidAuthCode()
        {
            Result = await Hub.GetAwaitingConnectionAsync(AccountName, "A1A2A3", 1);
        }

        private async Task GettingAwaitingConnectionWithValidAuthCode()
        {
            Result = await Hub.GetAwaitingConnectionAsync(AccountName, string.Join("", TokenGuid.ToCharArray().Select(s => Convert.ToByte(s).ToString("x"))), 1);
        }

        private async Task GettingAwaitingConnectionWithNoneSessionTicket()
        {
            Result = await Hub.GetAwaitingConnectionAsync(AccountName, "NONE_SESSION_TICKET", 1);
        }

        private void ShouldReturnNull()
        {
            Assert.IsNull(Result);
        }

        private void ShouldReturnAccountName()
        {
            Assert.AreEqual(AccountName, Result);
        }

        private void EntryShouldBeGranted()
        {
            Assert.AreEqual(new WorldEntryGrant(true), Grant);
        }

        private void EntryShouldBeRefused()
        {
            Assert.IsNull(Grant);
        }
    }
}
