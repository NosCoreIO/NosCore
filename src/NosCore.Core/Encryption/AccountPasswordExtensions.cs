//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.Shared.Authentication;
using System;

namespace NosCore.Core.Encryption
{
    public static class AccountPasswordExtensions
    {
        public static bool MatchesPassword(this AccountDto account, IHasher hasher, string password) =>
            account.MatchesPasswordHash(hasher.Hash(password))
            || (account.NewAuthPassword != null
                && string.Equals(account.NewAuthPassword, hasher.Hash(password, account.NewAuthSalt), StringComparison.OrdinalIgnoreCase));

        // The login client sends the hash itself, upper-cased.
        public static bool MatchesPasswordHash(this AccountDto account, string passwordHash) =>
            account.Password != null && string.Equals(account.Password, passwordHash, StringComparison.OrdinalIgnoreCase);
    }
}
