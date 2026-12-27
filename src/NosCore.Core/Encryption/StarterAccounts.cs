//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Core.Encryption
{
    // The accounts the parser creates in a fresh database. Everybody can read their password here.
    public static class StarterAccounts
    {
        public const string Password = "test";

        public static readonly string ClientHash = new Sha512Hasher().Hash(Password);
    }
}
