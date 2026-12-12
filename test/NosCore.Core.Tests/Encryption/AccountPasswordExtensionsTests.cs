//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Encryption;
using NosCore.Data.Dto;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.Core.Tests.Encryption
{
    [TestClass]
    public class AccountPasswordExtensionsTests
    {
        private readonly Sha512Hasher Hasher = new();
        private readonly AccountDto Account = new() { Name = "account" };
        private bool Matches;

        [TestMethod]
        public async Task ThePasswordMatchesItsStoredHash()
        {
            await new Spec("The password matches its stored hash")
                .Given(TheAccountPasswordIs_, "secret")
                .When(Checking_, "secret")
                .Then(ItShouldMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherPasswordDoesNotMatch()
        {
            await new Spec("Another password does not match")
                .Given(TheAccountPasswordIs_, "secret")
                .When(Checking_, "other")
                .Then(ItShouldNotMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUpperCaseStoredHashStillMatches()
        {
            await new Spec("An upper case stored hash still matches")
                .Given(TheAccountPasswordIsStoredUpperCase_, "secret")
                .When(Checking_, "secret")
                .Then(ItShouldMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSaltedPasswordMatches()
        {
            await new Spec("The salted password matches")
                .Given(TheAccountSaltedPasswordIs_, "secret")
                .When(Checking_, "secret")
                .Then(ItShouldMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheClientTokenMatchesWhateverItsCase()
        {
            await new Spec("The client token matches whatever its case")
                .Given(TheAccountPasswordIs_, "secret")
                .When(CheckingTheClientTokenFor_, "secret")
                .Then(ItShouldMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAccountWithoutPasswordNeverMatches()
        {
            await new Spec("An account without password never matches")
                .When(CheckingTheClientTokenFor_, "secret")
                .Then(ItShouldNotMatch)
                .ExecuteAsync();
        }

        private void TheAccountPasswordIs_(string password) => Account.Password = Hasher.Hash(password);

        private void TheAccountPasswordIsStoredUpperCase_(string password) =>
            Account.Password = Hasher.Hash(password).ToUpperInvariant();

        private void TheAccountSaltedPasswordIs_(string password)
        {
            Account.NewAuthSalt = "pepper";
            Account.NewAuthPassword = Hasher.Hash(password, Account.NewAuthSalt);
        }

        private void Checking_(string password) => Matches = Account.MatchesPassword(Hasher, password);

        private void CheckingTheClientTokenFor_(string password) =>
            Matches = Account.MatchesPasswordHash(Hasher.Hash(password).ToUpperInvariant());

        private void ItShouldMatch() => Assert.IsTrue(Matches);

        private void ItShouldNotMatch() => Assert.IsFalse(Matches);
    }
}
