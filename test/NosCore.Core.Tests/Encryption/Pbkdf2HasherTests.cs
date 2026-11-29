//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Encryption;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.Core.Tests.Encryption
{
    [TestClass]
    public class Pbkdf2HasherTests
    {
        private readonly Pbkdf2Hasher Hasher = new();
        private string First = string.Empty;
        private string Second = string.Empty;

        [TestMethod]
        public async Task TheSameInputGivesTheSameHash()
        {
            await new Spec("The same input gives the same hash")
                .When(Hashing_With_And_With_, "secret", "pepper", "secret", "pepper")
                .Then(TheHashesShouldBeEqual_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHashDependsOnTheSalt()
        {
            await new Spec("The hash depends on the salt")
                .When(Hashing_With_And_With_, "secret", "pepper", "secret", "paprika")
                .Then(TheHashesShouldBeEqual_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHashDependsOnThePassword()
        {
            await new Spec("The hash depends on the password")
                .When(Hashing_With_And_With_, "secret", "pepper", "other", "pepper")
                .Then(TheHashesShouldBeEqual_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHashIsSixtyFourBytesOfLowercaseHex()
        {
            await new Spec("The hash is sixty four bytes of lowercase hex")
                .When(Hashing_With_And_With_, "secret", (string?)null, "secret", (string?)null)
                .Then(TheHashShouldBeLowercaseHexOfLength_, 128)
                .ExecuteAsync();
        }

        private void Hashing_With_And_With_(string password, string? salt, string otherPassword, string? otherSalt)
        {
            First = Hasher.Hash(password, salt);
            Second = Hasher.Hash(otherPassword, otherSalt);
        }

        private void TheHashesShouldBeEqual_(bool equal) => Assert.AreEqual(equal, First == Second);

        private void TheHashShouldBeLowercaseHexOfLength_(int length)
        {
            Assert.AreEqual(length, First.Length);
            StringAssert.Matches(First, new System.Text.RegularExpressions.Regex("^[0-9a-f]+$"));
        }
    }
}
