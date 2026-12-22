//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using TwoFactorAuthNet;

namespace NosCore.GameObject.Services.AuthService
{
    public static class MfaCode
    {
        // The time slice a code belongs to, or null when it is not a current code of the secret.
        public static long? SliceOf(string secret, string? code) =>
            code != null && new TwoFactorAuth().VerifyCode(secret, code, out long slice) ? slice : null;
    }
}
