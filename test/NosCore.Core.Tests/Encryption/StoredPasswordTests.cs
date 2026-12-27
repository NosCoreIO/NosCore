//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Encryption;

namespace NosCore.Core.Tests.Encryption
{
    [TestClass]
    public class StoredPasswordTests
    {
        private static readonly string ClientHash = new Sha512Hasher().Hash("secret");
        private static readonly string OtherHash = new Sha512Hasher().Hash("guess");

        [TestMethod]
        public void AProtectedPasswordMatchesInEitherCase()
        {
            var stored = StoredPassword.Protect(ClientHash);

            Assert.IsTrue(StoredPassword.Matches(stored, ClientHash));
            Assert.IsTrue(StoredPassword.Matches(stored, ClientHash.ToUpperInvariant()));
            Assert.IsFalse(StoredPassword.Matches(stored, OtherHash));
        }

        [TestMethod]
        public void WhatIsStoredDoesNotSignInByItself()
        {
            var stored = StoredPassword.Protect(ClientHash);

            Assert.IsFalse(StoredPassword.Matches(stored, stored));
        }

        [TestMethod]
        public void TheSamePasswordIsStoredDifferentlyEachTime() =>
            Assert.AreNotEqual(StoredPassword.Protect(ClientHash), StoredPassword.Protect(ClientHash));

        [TestMethod]
        public void AProtectedPasswordFitsItsColumn() =>
            Assert.IsLessThanOrEqualTo(255, StoredPassword.Protect(ClientHash).Length);

        [TestMethod]
        public void ARowThatStillHoldsTheClientsHashMatches()
        {
            Assert.IsTrue(StoredPassword.Matches(ClientHash, ClientHash.ToUpperInvariant()));
            Assert.IsFalse(StoredPassword.Matches(ClientHash, OtherHash));
            Assert.IsFalse(StoredPassword.Matches(null, ClientHash));
        }
    }
}
