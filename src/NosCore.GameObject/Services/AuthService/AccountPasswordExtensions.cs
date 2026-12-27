//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Security.Cryptography;
using System.Text;
using NosCore.Core.Encryption;
using NosCore.Data.Dto;
using NosCore.Shared.Authentication;

namespace NosCore.GameObject.Services.AuthService;

public static class AccountPasswordExtensions
{
    private static readonly Sha512Hasher ClientHasher = new();

    // Password follows the SHA-512 the client itself sends at login; only the salted
    // NewAuthPassword follows the configured hasher.
    public static bool MatchesPassword(this AccountDto account, IHasher hasher, string password) =>
        account.MatchesPasswordHash(ClientHasher.Hash(password))
        || (account.NewAuthPassword is { } salted
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(salted.ToUpperInvariant()),
                Encoding.UTF8.GetBytes(hasher.Hash(password, account.NewAuthSalt).ToUpperInvariant())));

    public static bool MatchesPasswordHash(this AccountDto account, string passwordHash) =>
        StoredPassword.Matches(account.Password, passwordHash);

    public static bool HasMfa(this AccountDto account) => !string.IsNullOrEmpty(account.MfaSecret);
}
