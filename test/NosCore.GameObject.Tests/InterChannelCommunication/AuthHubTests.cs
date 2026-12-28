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
using NosCore.Data.WebApi;
using SpecLight;
using System;
using System.Collections.Concurrent;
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
        private const int Limit = 3;
        private readonly Guid MoveId = Guid.NewGuid();
        private MasterClientList Clients;
        private bool Reserved;

        [TestInitialize]
        public void Setup()
        {
            Clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            AuthCodeService = new AuthCodeService(Clock);
            Clients = new MasterClientList();
            Clients.Channels[ChannelKey] = new ChannelInfo { Host = "127.0.0.1", Id = 2, ConnectedAccountLimit = Limit };
            Clients.Channels[OtherChannelKey] = new ChannelInfo { Host = "127.0.0.1", Id = 3, ConnectedAccountLimit = Limit };
            Clients.ConnectedAccounts[ChannelKey] = new ConcurrentDictionary<long, Subscriber>();
            Hub = new AuthHub(AuthCodeService, Clients, Clock);
        }

        [TestMethod]
        public async Task OnlyOneOfSeveralMovesTakesTheLastPlace()
        {
            await new Spec("Only one of several moves racing for a channel's last place takes it")
                .Given(_PlayersAreConnectedToChannel2, Limit - 1)
                .WhenAsync(SixteenAccountsReserveChannel2AtOnce)
                .Then(ExactlyOneRequestShouldSucceed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterWhoseMoveIsReservedIsExpectedOnTheOtherSide()
        {
            var character = new Character { Id = 5, Name = "Alice" };
            Clients.ConnectedAccounts[OtherChannelKey] = new ConcurrentDictionary<long, Subscriber>
            {
                [1] = new Subscriber { Id = 1, Name = AccountName, ChannelId = 3, ConnectedCharacter = character }
            };

            await AccountReservesChannel2();

            Assert.AreEqual(new ExpectedCharacter(character,
                    Clock.GetCurrentInstant() + GameObject.Services.AuthService.AuthCodeService.ChannelChangeLifetime, 2),
                Clients.Expected[character.Id]);
        }

        [TestMethod]
        public async Task AMoveToAFullChannelIsRefused()
        {
            await new Spec("A move to a channel holding its limit is refused")
                .Given(_PlayersAreConnectedToChannel2, Limit)
                .WhenAsync(AccountReservesChannel2)
                .Then(TheReservationShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(false, 3L)]
        [DataRow(true, 2L)]
        public async Task SomeoneBackFromGlacernonReturnsToTheChannelTheyCameFromWhileItHasRoom(bool isFull, long returnedTo)
        {
            const long act4 = 51;
            Clients.Channels["act4"] = new ChannelInfo { Host = "127.0.0.1", Id = act4, ConnectedAccountLimit = Limit, IsAct4 = true };
            var player = new Subscriber { Id = 1, Name = AccountName, ChannelId = 3 };
            Clients.ConnectedAccounts[OtherChannelKey] = new ConcurrentDictionary<long, Subscriber> { [1] = player };

            Assert.AreEqual(act4, await Hub.ReserveChannelChangeAsync(AccountName, [act4], 1, true, false, Guid.NewGuid()));
            player.ChannelId = act4;
            if (isFull)
            {
                Clients.Channels[OtherChannelKey].ConnectedAccountLimit = 0;
            }

            Assert.AreEqual(returnedTo, await Hub.ReserveChannelChangeAsync(AccountName, [2, 3], 1, true, false, Guid.NewGuid()));
        }

        [TestMethod]
        public async Task AMoveIgnoringTheLimitEntersAFullChannel()
        {
            await new Spec("A move ignoring the limit enters a channel holding it")
                .Given(_PlayersAreConnectedToChannel2, Limit)
                .WhenAsync(AccountReservesChannel2IgnoringTheLimit)
                .Then(TheReservationShouldBeTaken)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReservedPlacesCountTowardsTheLimit()
        {
            await new Spec("Places reserved by moves on the way count towards the limit")
                .Given(_PlayersAreConnectedToChannel2, Limit - 2)
                .AndAsync(_OtherAccountsReserveChannel2, 2)
                .WhenAsync(AccountReservesChannel2)
                .Then(TheReservationShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARedeemedPlaceIsHeldUntilThePlayerIsConnected()
        {
            await new Spec("A redeemed place is held until the player is connected, and not counted twice once they are")
                .Given(_PlayersAreConnectedToChannel2, Limit - 2)
                .AndAsync(_OtherAccountsReserveChannel2, 1)
                .AndAsync(TheOtherAccountArrivesOnChannel2)
                .AndAsync(_OtherAccountsReserveChannel2, 1)
                .WhenAsync(AccountReservesChannel2)
                .Then(TheReservationShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AConnectedPlayerWithAReservationIsCountedOnce()
        {
            await new Spec("A player connected while their reservation lasts is counted once")
                .Given(_PlayersAreConnectedToChannel2, Limit - 2)
                .AndAsync(_OtherAccountsReserveChannel2, 1)
                .AndAsync(TheOtherAccountArrivesOnChannel2)
                .And(TheOtherAccountIsConnectedToChannel2)
                .WhenAsync(AccountReservesChannel2)
                .Then(TheReservationShouldBeTaken)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACancelledReservationFreesThePlace()
        {
            await new Spec("A cancelled reservation frees the place")
                .Given(_PlayersAreConnectedToChannel2, Limit - 1)
                .AndAsync(AccountIsMovingToChannel2)
                .AndAsync(TheMoveIsCancelled)
                .WhenAsync(_OtherAccountsReserveChannel2, 1)
                .Then(TheReservationShouldBeTaken)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACancelledMoveCannotBeRedeemed()
        {
            await new Spec("A cancelled move cannot be redeemed")
                .GivenAsync(AccountIsMovingToChannel2)
                .AndAsync(TheMoveIsCancelled)
                .WhenAsync(RedeemingChannelChangeOnChannel2)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMoveWithoutAReservationIdCannotDisplaceOneWithAnId()
        {
            await AccountIsMovingToChannel2();
            Assert.IsNull(await Hub.ReserveChannelChangeAsync(AccountName, [3], 1, true, false, Guid.Empty));
            await Hub.CancelChannelChangeAsync(AccountName, Guid.Empty);

            Assert.IsNotNull(await Hub.RedeemChannelChangeAsync(ChannelKey, AccountName, 1));
        }

        [TestMethod]
        public async Task ACancellationForAnEarlierMoveLeavesTheRetryAlone()
        {
            await AccountIsMovingToChannel2();
            Assert.AreEqual(3L, await Hub.ReserveChannelChangeAsync(AccountName, [3], 1, true, false, Guid.NewGuid()));

            await TheMoveIsCancelled();

            Assert.IsNotNull(await Hub.RedeemChannelChangeAsync(OtherChannelKey, AccountName, 1));
        }

        [TestMethod]
        public async Task ALateCancellationCannotFreeAPlaceAfterRedemption()
        {
            _PlayersAreConnectedToChannel2(Limit - 1);
            await AccountIsMovingToChannel2();
            Assert.IsNotNull(await Hub.RedeemChannelChangeAsync(ChannelKey, AccountName, 1));

            await TheMoveIsCancelled();

            await _OtherAccountsReserveChannel2(1);
            Assert.IsFalse(Reserved);
        }

        [TestMethod]
        public async Task AnExpiredReservationFreesThePlace()
        {
            await new Spec("A reservation for a move that never arrives frees the place once it expires")
                .Given(_PlayersAreConnectedToChannel2, Limit - 1)
                .AndAsync(_OtherAccountsReserveChannel2, 1)
                .And(TheChannelChangeLifetimePasses)
                .WhenAsync(AccountReservesChannel2)
                .Then(TheReservationShouldBeTaken)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReservingAgainDoesNotCountTheAccountTwice()
        {
            await new Spec("An account reserving again does not count its own earlier reservation")
                .Given(_PlayersAreConnectedToChannel2, Limit - 1)
                .AndAsync(AccountReservesChannel2)
                .WhenAsync(AccountReservesChannel2)
                .Then(TheReservationShouldBeTaken)
                .ExecuteAsync();
        }

        private int Subscribers;

        private void _PlayersAreConnectedToChannel2(int count)
        {
            for (var i = 0; i < count; i++)
            {
                Connect($"Connected{Subscribers}");
            }
        }

        private void Connect(string name)
        {
            Subscribers++;
            Clients.ConnectedAccounts[ChannelKey][Subscribers] = new Subscriber { Id = Subscribers, Name = name, ChannelId = 2 };
        }

        private int OtherAccounts;

        private async Task _OtherAccountsReserveChannel2(int count)
        {
            for (var i = 0; i < count; i++)
            {
                OtherAccounts++;
                Reserved = await Hub.ReserveChannelChangeAsync($"Other{OtherAccounts}", [2], 1, true, false, Guid.NewGuid()) == 2;
            }
        }

        private async Task TheOtherAccountArrivesOnChannel2() =>
            Assert.IsNotNull(await Hub.RedeemChannelChangeAsync(ChannelKey, $"Other{OtherAccounts}", 1));

        private void TheOtherAccountIsConnectedToChannel2() => Connect($"Other{OtherAccounts}");

        private async Task AccountReservesChannel2() => Reserved = await Hub.ReserveChannelChangeAsync(AccountName, [2], 1, true, false, Guid.NewGuid()) == 2;

        private async Task AccountReservesChannel2IgnoringTheLimit() =>
            Reserved = await Hub.ReserveChannelChangeAsync(AccountName, [2], 1, true, true, Guid.NewGuid()) == 2;

        private Task TheMoveIsCancelled() => Hub.CancelChannelChangeAsync(AccountName, MoveId);

        private async Task SixteenAccountsReserveChannel2AtOnce()
        {
            var next = 0;
            Successes = await CountSuccessesAsync(async () =>
                await Hub.ReserveChannelChangeAsync($"Racer{Interlocked.Increment(ref next)}", [2], 1, true, false, Guid.NewGuid()) != null);
        }

        private void TheReservationShouldBeRefused() => Assert.IsFalse(Reserved);

        private void TheReservationShouldBeTaken() => Assert.IsTrue(Reserved);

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
        public async Task ChannelChangeIsRefusedToAnotherSession()
        {
            await new Spec("Channel change is refused to another session")
                .GivenAsync(AccountIsMovingToChannel2)
                .WhenAsync(AnotherSessionRedeemsTheChannelChange)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeIsStillGrantedAfterAnotherSessionTried()
        {
            await new Spec("Channel change is still granted after another session tried")
                .GivenAsync(AccountIsMovingToChannel2)
                .AndAsync(AnotherSessionRedeemsTheChannelChange)
                .WhenAsync(RedeemingChannelChangeOnChannel2)
                .Then(EntryShouldBeGranted)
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

        [TestMethod]
        public async Task AnOldAddressUpdateCannotReplaceTheNextSessionsAddress()
        {
            await TheWorldRegistersTheSessionIp();
            await TheWorldRegistersAnotherSessionIp();

            await Hub.RegisterSessionIpAsync(AccountName, FirstSession, "10.0.0.7");
            await TheWorldUnregistersTheSessionIp();

            Assert.AreEqual("10.0.0.8", await Hub.GetSessionIpAsync(AccountName));
        }

        [TestMethod]
        public async Task AnAddressThatArrivesAfterReleaseIsIgnored()
        {
            await TheWorldRegistersTheSessionIp();
            Clients.AccountClaims.TryRemove(AccountName, out _);
            await Hub.RegisterSessionIpAsync(AccountName, FirstSession, "10.0.0.7");

            Assert.IsNull(await Hub.GetSessionIpAsync(AccountName));
        }

        private Task TheWorldRegistersTheSessionIp()
        {
            Clients.AccountClaims[AccountName] = new AccountClaim(ChannelKey, 1, FirstSession);
            return Hub.RegisterSessionIpAsync(AccountName, FirstSession, "10.0.0.7");
        }

        private Task TheWorldRegistersAnotherSessionIp()
        {
            Clients.AccountClaims[AccountName] = new AccountClaim(ChannelKey, 1, NextSession);
            return Hub.RegisterSessionIpAsync(AccountName, NextSession, "10.0.0.8");
        }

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

        private Task AccountIsMovingToChannel2WithoutMfa() => Hub.ReserveChannelChangeAsync(AccountName, [2], 1, false, false, Guid.NewGuid());

        private async Task RedeemingChannelChangeOnAnUnknownChannel() =>
            Grant = await Hub.RedeemChannelChangeAsync("world-channel-9", AccountName, 1);

        private void EntryShouldBeGrantedWithoutMfa() => Assert.AreEqual(new WorldEntryGrant(false), Grant);

        private async Task GettingAwaitingConnectionWithAMalformedAuthCode() =>
            Result = await Hub.GetAwaitingConnectionAsync(AccountName, "ABC", 1);

        private async Task GettingAwaitingConnectionWithTheRawAuthCode() =>
            Result = await Hub.GetAwaitingConnectionAsync(AccountName, TokenGuid, 1);

        private async Task TheMasterRedeemsAChannelChangeWithoutAChannel()
        {
            try
            {
                Grant = await Hub.RedeemChannelChangeAsync(AccountName, 1);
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
            Successes = await CountSuccessesAsync(async () => await Hub.RedeemChannelChangeAsync(ChannelKey, AccountName, 1) != null);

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
            return Hub.ReserveChannelChangeAsync(AccountName, [2], 1, true, false, MoveId);
        }

        private async Task RedeemingChannelChangeOnChannel2()
        {
            Grant = await Hub.RedeemChannelChangeAsync(ChannelKey, AccountName, 1);
        }

        private async Task AnotherSessionRedeemsTheChannelChange()
        {
            Grant = await Hub.RedeemChannelChangeAsync(ChannelKey, AccountName, 3);
        }

        private async Task RedeemingChannelChangeOnChannel3()
        {
            Grant = await Hub.RedeemChannelChangeAsync(OtherChannelKey, AccountName, 1);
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
