//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Core.Encryption;
using NosCore.Data.Dto;
using NosCore.Shared.Authentication;

namespace NosCore.GameObject.Services.AuthService;

public static class AccountPasswordExtensions
{
    private static readonly Sha512Hasher ClientHasher = new();

    // Password always holds the SHA-512 the client itself sends at login; only the salted
    // NewAuthPassword follows the configured hasher.
    public static bool MatchesPassword(this AccountDto account, IHasher hasher, string password) =>
        account.MatchesPasswordHash(ClientHasher.Hash(password))
        || (account.NewAuthPassword is { } salted
            && string.Equals(salted, hasher.Hash(password, account.NewAuthSalt), StringComparison.OrdinalIgnoreCase));

    public static bool MatchesPasswordHash(this AccountDto account, string passwordHash) =>
        string.Equals(account.Password, passwordHash, StringComparison.OrdinalIgnoreCase);
}
