//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace NosCore.Core.Encryption
{
    // The client signs in with the SHA-512 of the password, so that hash on its own opens the account. What is
    // stored is a salted, slow hash of it; a row that still holds the client's own hash keeps working and is
    // replaced at the next sign-in.
    public static class StoredPassword
    {
        private const string Scheme = "pbkdf2-sha512";
        private const int Iterations = 210_000;
        private const int SaltSize = 16;
        private const int HashSize = 64;

        public static string Protect(string clientHash)
        {
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            return string.Join('$', Scheme, Iterations.ToString(CultureInfo.InvariantCulture),
                Convert.ToBase64String(salt), Convert.ToBase64String(Derive(clientHash, salt, Iterations)));
        }

        public static bool IsProtected(string stored) => stored.StartsWith(Scheme + "$", StringComparison.Ordinal);

        public static bool Matches(string? stored, string clientHash)
        {
            if (string.IsNullOrEmpty(stored))
            {
                return false;
            }

            if (!IsProtected(stored))
            {
                return CryptographicOperations.FixedTimeEquals(Bytes(stored), Bytes(clientHash));
            }

            return stored.Split('$') is [_, var iterations, var salt, var hash]
                && int.TryParse(iterations, NumberStyles.None, CultureInfo.InvariantCulture, out var count)
                && CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(hash),
                    Derive(clientHash, Convert.FromBase64String(salt), count));
        }

        private static byte[] Derive(string clientHash, byte[] salt, int iterations) =>
            Rfc2898DeriveBytes.Pbkdf2(Bytes(clientHash), salt, iterations, HashAlgorithmName.SHA512, HashSize);

        private static byte[] Bytes(string hash) => Encoding.UTF8.GetBytes(hash.ToUpperInvariant());
    }
}
