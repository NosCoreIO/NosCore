//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Encryption;
using NosCore.Dao;
using NosCore.Data.Dto;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Services.AuthService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.AuthService
{
    [TestClass]
    public class PasswordSignInServiceTests
    {
        private const string Internet = "203.0.113.7";
        private const string Password = "secret";

        private TestWorld World;
        private PasswordSignInService Service;
        private string AccountName;
        private int Checks;
        private AccountDto? SignedIn;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            AccountName = (await World.CreateSessionAsync()).Account.Name;
            World.Inject<IAuthHub>(new AuthHub(new AuthCodeService(World.Clock), new MasterClientList(), World.Clock));
            Service = World.Create<PasswordSignInService>();
        }

        [TestMethod]
        public async Task ARowHoldingTheClientsHashIsProtectedAtTheNextSignIn()
        {
            await new Spec("A row holding the client's own hash is protected at the next sign-in and still signs in")
                .GivenAsync(TheAccountIs_WithPassword_, AuthorityType.User, Password)
                .WhenAsync(SigningInWith_From_, Password, Internet)
                .ThenAsync(TheStoredPasswordShouldBeProtected)
                .AndAsync(SigningInWith_From_, Password, Internet)
                .And(TheAccountShouldBeSignedIn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWrongPasswordChangesNothing()
        {
            await new Spec("A wrong password changes nothing")
                .GivenAsync(TheAccountIs_WithPassword_, AuthorityType.User, Password)
                .WhenAsync(SigningInWith_From_, "guess", Internet)
                .Then(TheAccountShouldBeRefused)
                .AndAsync(TheStoredPasswordShouldBeTheClientsHash)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGuessTooManyIsNotEvenChecked()
        {
            await new Spec("A guess too many is not even checked")
                .GivenAsync(TheAccountIs_WithPassword_, AuthorityType.User, Password)
                .AndAsync(TheGuessesFrom_AreSpent, Internet)
                .WhenAsync(SigningInWith_From_, Password, Internet)
                .Then(TheAccountShouldBeRefused)
                .And(_PasswordsShouldHaveBeenChecked, GuessLimit.WrongAnswersPerWindow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewAddressOfTheSameIpv6CustomerGetsNoNewGuesses()
        {
            await new Spec("A new address of the same IPv6 customer gets no new guesses")
                .GivenAsync(TheAccountIs_WithPassword_, AuthorityType.User, Password)
                .AndAsync(TheGuessesFrom_AreSpent, "2001:db8:1:2::1")
                .WhenAsync(SigningInWith_From_, Password, "2001:db8:1:2:ffff::9")
                .Then(TheAccountShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(AuthorityType.GameMaster, StarterAccounts.Password, Internet, false)]
        [DataRow(AuthorityType.GameMaster, StarterAccounts.Password, "127.0.0.1", true)]
        [DataRow(AuthorityType.GameMaster, StarterAccounts.Password, "192.168.1.20", true)]
        [DataRow(AuthorityType.GameMaster, Password, Internet, true)]
        [DataRow(AuthorityType.User, StarterAccounts.Password, Internet, true)]
        public async Task AGameMasterStillOnTheParsersPasswordOnlySignsInLocally(AuthorityType authority, string password, string address, bool accepted)
        {
            await TheAccountIs_WithPassword_(authority, password);

            await SigningInWith_From_(password, address);

            Assert.AreEqual(accepted, SignedIn != null);
        }

        private async Task TheAccountIs_WithPassword_(AuthorityType authority, string password)
        {
            var stored = await StoredAsync();
            stored.Authority = authority;
            stored.Password = new Sha512Hasher().Hash(password);
            await World.AccountDao.TryInsertOrUpdateAsync(stored).OrThrowAsync();
        }

        private async Task TheGuessesFrom_AreSpent(string address)
        {
            for (var i = 0; i < GuessLimit.WrongAnswersPerWindow; i++)
            {
                await SigningInWith_From_("guess", address);
            }
        }

        private async Task SigningInWith_From_(string password, string address) =>
            SignedIn = await Service.SignInAsync(AccountName, address, account =>
            {
                Checks++;
                return account.MatchesPasswordHash(new Sha512Hasher().Hash(password));
            });

        private async Task<AccountDto> StoredAsync() =>
            (await World.AccountDao.FirstOrDefaultAsync(a => a.Name == AccountName)).NotNull();

        private async Task TheStoredPasswordShouldBeProtected() =>
            Assert.IsTrue(StoredPassword.IsProtected((await StoredAsync()).Password.NotNull()));

        private async Task TheStoredPasswordShouldBeTheClientsHash() =>
            Assert.AreEqual(new Sha512Hasher().Hash(Password), (await StoredAsync()).Password);

        private void _PasswordsShouldHaveBeenChecked(int checks) => Assert.AreEqual(checks, Checks);

        private void TheAccountShouldBeSignedIn() => Assert.IsNotNull(SignedIn);

        private void TheAccountShouldBeRefused() => Assert.IsNull(SignedIn);
    }
}
