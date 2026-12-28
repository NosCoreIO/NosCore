//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NodaTime.Testing;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.Services.AuthService;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.AuthService
{
    [TestClass]
    public class AuthCodeServiceTests
    {
        private const string TestAuthCode = "test-auth-code";
        private const string TestAccountName = "TestAccount";
        private const long TestSessionId = 12345;
        private const long TestChannelId = 2;

        private FakeClock Clock;
        private IAuthCodeService Service;
        private string? ConsumedAccountName;
        private WorldEntryGrant? Grant;
        private bool Redeemed;

        [TestInitialize]
        public void Setup()
        {
            Clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            Service = new AuthCodeService(Clock);
            ConsumedAccountName = null;
            Grant = null;
        }

        [TestMethod]
        public async Task TheRightPasswordIsRefusedOnceAnAddressSpentItsGuesses()
        {
            await new Spec("The right password is refused once an address spent its guesses")
                .Given(WrongPasswordsAreTriedFrom_, "10.0.0.1")
                .When(TheRightPasswordIsTriedFrom_, "10.0.0.1")
                .Then(ItShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GuessesFromOneAddressDoNotLockAnother()
        {
            await new Spec("Guesses from one address do not lock another")
                .Given(WrongPasswordsAreTriedFrom_, "10.0.0.1")
                .When(TheRightPasswordIsTriedFrom_, "10.0.0.2")
                .Then(ItShouldBeAccepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PasswordGuessesComeBackAfterTheWindow()
        {
            await new Spec("Password guesses come back after the window")
                .Given(WrongPasswordsAreTriedFrom_, "10.0.0.1")
                .And(TheGuessWindowPasses)
                .When(TheRightPasswordIsTriedFrom_, "10.0.0.1")
                .Then(ItShouldBeAccepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRightPasswordClearsTheWrongOnes()
        {
            await new Spec("The right password clears the wrong ones")
                .Given(AllButOneWrongPasswordAreTriedFrom_, "10.0.0.1")
                .And(TheRightPasswordIsTriedFrom_, "10.0.0.1")
                .And(AllButOneWrongPasswordAreTriedFrom_, "10.0.0.1")
                .When(TheRightPasswordIsTriedFrom_, "10.0.0.1")
                .Then(ItShouldBeAccepted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnMfaCodeOfAnEarlierSliceIsRefused()
        {
            await new Spec("An MFA code of an earlier slice is refused")
                .Given(TheMfaCodeOfSlice_IsUsed, 100L)
                .When(TheMfaCodeOfSlice_IsTried, 99L)
                .Then(ItShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnMfaCodeOfALaterSliceIsAccepted()
        {
            await new Spec("An MFA code of a later slice is accepted")
                .Given(TheMfaCodeOfSlice_IsUsed, 100L)
                .When(TheMfaCodeOfSlice_IsTried, 101L)
                .Then(ItShouldBeAccepted)
                .ExecuteAsync();
        }

        private void WrongPasswordsAreTriedFrom_(string address)
        {
            for (var i = 0; i < GuessLimit.WrongAnswersPerWindow; i++)
            {
                Service.TryPasswordGuess(TestAccountName, address);
            }
        }

        private void AllButOneWrongPasswordAreTriedFrom_(string address)
        {
            for (var i = 1; i < GuessLimit.WrongAnswersPerWindow; i++)
            {
                Service.TryPasswordGuess(TestAccountName, address);
            }
        }

        private void TheRightPasswordIsTriedFrom_(string address)
        {
            Redeemed = Service.TryPasswordGuess(TestAccountName, address);
            if (Redeemed)
            {
                Service.ClearPasswordGuesses(TestAccountName, address);
            }
        }

        private void TheGuessWindowPasses() => Clock.Advance(GuessLimit.Window);

        private void TheMfaCodeOfSlice_IsUsed(long slice) => Service.RedeemMfaCode(TestAccountName, slice);

        private void TheMfaCodeOfSlice_IsTried(long slice) => Redeemed = Service.RedeemMfaCode(TestAccountName, slice);

        private void ItShouldBeRefused() => Assert.IsFalse(Redeemed);

        private void ItShouldBeAccepted() => Assert.IsTrue(Redeemed);

        [TestMethod]
        public async Task StoredAuthCodeCanBeConsumed()
        {
            await new Spec("Stored auth code can be consumed")
                .Given(AuthCodeIsStored)
                .When(ConsumingAuthCode)
                .Then(ConsumedAccountShouldBeTheStoredOne)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AuthCodeCanOnlyBeConsumedOnce()
        {
            await new Spec("Auth code can only be consumed once")
                .Given(AuthCodeIsStored)
                .And(AuthCodeWasConsumed)
                .When(ConsumingAuthCode)
                .Then(NoAccountShouldBeReturned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ExpiredAuthCodeIsRefused()
        {
            await new Spec("Expired auth code is refused")
                .Given(AuthCodeIsStored)
                .And(AuthCodeLifetimeElapses)
                .When(ConsumingAuthCode)
                .Then(NoAccountShouldBeReturned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnknownAuthCodeIsRefused()
        {
            await new Spec("Unknown auth code is refused")
                .When(ConsumingAuthCode)
                .Then(NoAccountShouldBeReturned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReadyForAuthGrantsEntryWithMfaValidated()
        {
            await new Spec("Ready for auth grants entry with MFA validated")
                .Given(AccountIsMarkedReady)
                .When(ConsumingReadyForAuth)
                .Then(EntryShouldBeGrantedWithMfa)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReadyForAuthIsRefusedForAnotherSession()
        {
            await new Spec("Ready for auth is refused for another session")
                .Given(AccountIsMarkedReady)
                .When(ConsumingReadyForAuthWithAnotherSession)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReadyForAuthCanOnlyBeConsumedOnce()
        {
            await new Spec("Ready for auth can only be consumed once")
                .Given(AccountIsMarkedReady)
                .And(ReadyForAuthWasConsumed)
                .When(ConsumingReadyForAuth)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReadyForAuthStaysAvailableAfterAWrongSession()
        {
            await new Spec("Ready for auth stays available after a wrong session")
                .Given(AccountIsMarkedReady)
                .And(ReadyForAuthWasTriedWithAnotherSession)
                .When(ConsumingReadyForAuth)
                .Then(EntryShouldBeGrantedWithMfa)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReadyForAuthOutlastsAPlayerLingeringOnTheChannelList()
        {
            await new Spec("Ready for auth outlasts a player lingering on the channel list")
                .Given(AccountIsMarkedReady)
                .And(ThePlayerLingersOnTheChannelList)
                .When(ConsumingReadyForAuth)
                .Then(EntryShouldBeGrantedWithMfa)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ExpiredReadyForAuthIsRefused()
        {
            await new Spec("Expired ready for auth is refused")
                .Given(AccountIsMarkedReady)
                .And(ReadyForAuthLifetimeElapses)
                .When(ConsumingReadyForAuth)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeGrantsEntryOnTheTargetChannel()
        {
            await new Spec("Channel change grants entry on the target channel")
                .Given(AccountIsChangingChannelWithoutMfa)
                .WhenAsync(ConsumingChannelChangeOnTarget)
                .Then(EntryShouldBeGrantedWithoutMfa)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeIsRefusedFromAnotherSession()
        {
            await new Spec("Channel change is refused from another session")
                .Given(AccountIsChangingChannelWithoutMfa)
                .WhenAsync(ConsumingChannelChangeFromAnotherSession)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeIsRefusedOnAnotherChannel()
        {
            await new Spec("Channel change is refused on another channel")
                .Given(AccountIsChangingChannelWithoutMfa)
                .WhenAsync(ConsumingChannelChangeOnAnotherChannel)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeCanOnlyBeConsumedOnce()
        {
            await new Spec("Channel change can only be consumed once")
                .Given(AccountIsChangingChannelWithoutMfa)
                .AndAsync(ChannelChangeWasConsumed)
                .WhenAsync(ConsumingChannelChangeOnTarget)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ExpiredChannelChangeIsRefused()
        {
            await new Spec("Expired channel change is refused")
                .Given(AccountIsChangingChannelWithoutMfa)
                .And(ChannelChangeLifetimeElapses)
                .WhenAsync(ConsumingChannelChangeOnTarget)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelChangeDoesNotGrantALoginEntry()
        {
            await new Spec("Channel change does not grant a login entry")
                .Given(AccountIsChangingChannelWithoutMfa)
                .When(ConsumingReadyForAuthWithChannelIdAsSession)
                .Then(EntryShouldBeRefused)
                .ExecuteAsync();
        }

        private void AuthCodeIsStored() => Service.StoreAuthCode(TestAuthCode, TestAccountName);

        private void AuthCodeWasConsumed() => Service.ConsumeAuthCode(TestAuthCode);

        private void AuthCodeLifetimeElapses() => Clock.Advance(AuthCodeService.AuthCodeLifetime);

        private void ConsumingAuthCode() => ConsumedAccountName = Service.ConsumeAuthCode(TestAuthCode);

        private void AccountIsMarkedReady() => Service.MarkReadyForAuth(TestAccountName, TestSessionId, true);

        private void ReadyForAuthWasConsumed() => Service.ConsumeReadyForAuth(TestAccountName, TestSessionId);

        private void ReadyForAuthWasTriedWithAnotherSession() => Service.ConsumeReadyForAuth(TestAccountName, TestSessionId + 2);

        private void ThePlayerLingersOnTheChannelList() => Clock.Advance(Duration.FromMinutes(5));

        private void ReadyForAuthLifetimeElapses() => Clock.Advance(AuthCodeService.ReadyForAuthLifetime);

        private void ConsumingReadyForAuth() => Grant = Service.ConsumeReadyForAuth(TestAccountName, TestSessionId);

        private void ConsumingReadyForAuthWithAnotherSession() =>
            Grant = Service.ConsumeReadyForAuth(TestAccountName, TestSessionId + 2);

        private void ConsumingReadyForAuthWithChannelIdAsSession() =>
            Grant = Service.ConsumeReadyForAuth(TestAccountName, TestChannelId);

        private void AccountIsChangingChannelWithoutMfa()
        {
            var source = new AccountClaim("world-1", TestSessionId);
            Assert.IsTrue(Service.TryReserveChannelChange(TestAccountName, TestChannelId, source, false, [], 1));
            Assert.IsTrue(Service.ConfirmChannelChange(TestAccountName, TestChannelId, source));
            Assert.IsTrue(Service.ReleaseChannelChange(TestAccountName, source, handOver: true));
        }

        private Task ChannelChangeWasConsumed() => Service.ConsumeChannelChangeAsync(TestAccountName, TestChannelId, (int)TestSessionId);

        private void ChannelChangeLifetimeElapses() => Clock.Advance(AuthCodeService.ChannelChangeLifetime);

        private async Task ConsumingChannelChangeOnTarget() => Grant = await Service.ConsumeChannelChangeAsync(TestAccountName, TestChannelId, (int)TestSessionId);

        private async Task ConsumingChannelChangeFromAnotherSession() =>
            Grant = await Service.ConsumeChannelChangeAsync(TestAccountName, TestChannelId, (int)TestSessionId + 2);

        private async Task ConsumingChannelChangeOnAnotherChannel() =>
            Grant = await Service.ConsumeChannelChangeAsync(TestAccountName, TestChannelId + 1, (int)TestSessionId);

        private void ConsumedAccountShouldBeTheStoredOne() => Assert.AreEqual(TestAccountName, ConsumedAccountName);

        private void NoAccountShouldBeReturned() => Assert.IsNull(ConsumedAccountName);

        private void EntryShouldBeGrantedWithMfa() => Assert.AreEqual(new WorldEntryGrant(true), Grant);

        private void EntryShouldBeGrantedWithoutMfa() => Assert.AreEqual(new WorldEntryGrant(false), Grant);

        private void EntryShouldBeRefused() => Assert.IsNull(Grant);
    }
}
