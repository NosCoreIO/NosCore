//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using NosCore.Shared.Authentication;
using NosCore.Shared.Configuration;

namespace NosCore.WebApi.Authentication
{
    // The web API signs its tokens and checks them with the same key and names.
    public static class JwtSigning
    {
        public const string Issuer = "Issuer";

        public const string Audience = "Audience";

        public static SymmetricSecurityKey Key(IHasher hasher, WebApiConfiguration configuration) =>
            new(Encoding.Default.GetBytes(hasher.Hash(
                configuration.Password ?? throw new InvalidOperationException("The web API password is not configured."),
                configuration.Salt)));
    }
}
