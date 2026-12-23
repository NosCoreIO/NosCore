//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using OtpNet;

namespace NosCore.Tests.Shared
{
    public static class TestMfa
    {
        public static string CreateSecret() => Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(10));

        public static string CodeAt(string secret, Instant at) =>
            new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp(at.ToDateTimeUtc());
    }
}
