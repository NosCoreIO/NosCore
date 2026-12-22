//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using OtpNet;

namespace NosCore.GameObject.Services.AuthService
{
    public static class MfaCode
    {
        // Accepts the previous and next 30-second code as well, for clock drift between the phone and the server.
        private static readonly VerificationWindow Drift = new(previous: 1, future: 1);

        // The time slice a code belongs to, or null when it is not a current code of the secret.
        public static long? SliceOf(string secret, string? code, Instant now) =>
            code != null && new Totp(Base32Encoding.ToBytes(secret)).VerifyTotp(now.ToDateTimeUtc(), code, out var slice, Drift) ? slice : null;
    }
}
