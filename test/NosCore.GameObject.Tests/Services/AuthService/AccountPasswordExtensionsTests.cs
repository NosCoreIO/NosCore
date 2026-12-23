//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Encryption;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.AuthService;
using NosCore.Shared.Authentication;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.AuthService
{
    [TestClass]
    public class AccountPasswordExtensionsTests
    {
        private AccountDto Account = new() { Name = "account" };
        private IHasher Hasher = new Sha512Hasher();
        private bool Matched;

        [TestMethod]
        public async Task TheClientHashMatchesWhateverHasherIsConfigured()
        {
            await new Spec("The client hash matches whatever hasher is configured")
                .Given(TheAccountPasswordIsTheClientHashOf_, "secret")
                .And(TheConfiguredHasherIsBcrypt)
                .When(Checking_, "secret")
                .Then(ItShouldMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheClientHashMatchesInEitherCase()
        {
            await new Spec("The client hash matches in either case")
                .Given(TheAccountPasswordIsTheUpperCaseClientHashOf_, "secret")
                .When(Checking_, "secret")
                .Then(ItShouldMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSaltedPasswordMatchesThroughTheConfiguredHasher()
        {
            await new Spec("The salted password matches through the configured hasher")
                .Given(TheSaltedPasswordIs_WithSalt_, "secret", "pepper")
                .When(Checking_, "secret")
                .Then(ItShouldMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStoredBcryptHashStillMatches()
        {
            await new Spec("A password hashed with bcrypt before the library changed still matches")
                .Given(TheConfiguredHasherIsBcrypt)
                .And(TheStoredBcryptHashIs_WithSalt_, "$2a$05$CCCCCCCCCCCCCCCCCCCCC.E5YPO9kmyuRGyh0XouQYb4YMJKvyOeW", "$2a$05$CCCCCCCCCCCCCCCCCCCCC.")
                .When(Checking_, "U*U")
                .Then(ItShouldMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWrongPasswordDoesNotMatch()
        {
            await new Spec("A wrong password does not match")
                .Given(TheAccountPasswordIsTheClientHashOf_, "secret")
                .And(TheSaltedPasswordIs_WithSalt_, "secret", "pepper")
                .When(Checking_, "guess")
                .Then(ItShouldNotMatch)
                .ExecuteAsync();
        }

        private void TheAccountPasswordIsTheClientHashOf_(string password) =>
            Account.Password = new Sha512Hasher().Hash(password);

        private void TheAccountPasswordIsTheUpperCaseClientHashOf_(string password) =>
            Account.Password = new Sha512Hasher().Hash(password).ToUpperInvariant();

        private void TheConfiguredHasherIsBcrypt() => Hasher = new BcryptHasher();

        private void TheSaltedPasswordIs_WithSalt_(string password, string salt)
        {
            Account.NewAuthSalt = salt;
            Account.NewAuthPassword = Hasher.Hash(password, salt);
        }

        private void TheStoredBcryptHashIs_WithSalt_(string hash, string salt)
        {
            Account.NewAuthSalt = salt;
            Account.NewAuthPassword = hash;
        }

        private void Checking_(string password) => Matched = Account.MatchesPassword(Hasher, password);

        private void ItShouldMatch() => Assert.IsTrue(Matched);

        private void ItShouldNotMatch() => Assert.IsFalse(Matched);
    }
}
