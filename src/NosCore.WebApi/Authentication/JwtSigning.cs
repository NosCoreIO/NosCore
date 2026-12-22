//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace NosCore.WebApi.Authentication
{
    // A token only ever comes back to the process that issued it, minutes later, so the key is
    // drawn at start-up: nothing in a configuration file can be used to sign one.
    public sealed class JwtSigning
    {
        public const string Issuer = "Issuer";

        public const string Audience = "Audience";

        public SymmetricSecurityKey Key { get; } = new(RandomNumberGenerator.GetBytes(32));
    }
}
