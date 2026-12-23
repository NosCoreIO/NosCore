//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Services.AuthService;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.AuthService
{
    [TestClass]
    public class MfaCodeTests
    {
        // The RFC 6238 SHA-1 test secret, base32 encoded like the secrets already enrolled.
        private const string Secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

        private long? Slice;

        [TestMethod]
        public async Task TheStandardTestCodesAreAccepted()
        {
            await new Spec("The published test codes for the standard secret are accepted in their time slice")
                .When(Checking_At_, "287082", 59L)
                .Then(ItBelongsToSlice_, 1L)
                .When(Checking_At_, "005924", 1234567890L)
                .Then(ItBelongsToSlice_, 41152263L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNextSliceStillAcceptsTheCode()
        {
            await new Spec("A code typed just as it rolls over is still accepted, in its own slice")
                .When(Checking_At_, "005924", 1234567920L)
                .Then(ItBelongsToSlice_, 41152263L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOldCodeIsRefused()
        {
            await new Spec("A code from a minute and a half earlier is refused")
                .When(Checking_At_, "005924", 1234567980L)
                .Then(ItIsRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoCodeIsRefused()
        {
            await new Spec("A missing code is refused")
                .When(Checking_At_, (string?)null, 59L)
                .Then(ItIsRefused)
                .ExecuteAsync();
        }

        private void Checking_At_(string? code, long unixSeconds) =>
            Slice = MfaCode.SliceOf(Secret, code, Instant.FromUnixTimeSeconds(unixSeconds));

        private void ItBelongsToSlice_(long slice) => Assert.AreEqual(slice, Slice);

        private void ItIsRefused() => Assert.IsNull(Slice);
    }
}
