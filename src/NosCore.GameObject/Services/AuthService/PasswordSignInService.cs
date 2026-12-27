//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Core.Encryption;
using NosCore.Core.Hosting;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AuthService
{
    public class PasswordSignInService(IDao<AccountDto, long> accountDao, IDaoTransactionScope transactionScope, IAuthHub authHub,
            ILogger<PasswordSignInService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : IPasswordSignInService
    {
        // The longest name an account can have.
        private const int LongestName = 255;

        private static readonly Lazy<TimeSpan> CheckDuration = new(() =>
        {
            var started = Stopwatch.GetTimestamp();
            StoredPassword.Protect(string.Empty);
            return Stopwatch.GetElapsedTime(started);
        });

        public async Task<AccountDto?> SignInAsync(string? accountName, string? address, Func<AccountDto, bool> matches)
        {
            if (string.IsNullOrEmpty(accountName) || accountName.Length > LongestName)
            {
                return null;
            }

            // Counted before the check, which is slow on purpose: a guess too many costs nothing.
            var guesser = ClientAddress.Group(address);
            if (!await authHub.TryPasswordGuessAsync(accountName, guesser))
            {
                return null;
            }

            var account = await accountDao.FirstOrDefaultAsync(a => a.Name == accountName);
            if (account == null)
            {
                // Answered as late as a wrong password, so the wait does not tell which accounts exist.
                await Task.Delay(CheckDuration.Value);
                return null;
            }

            if (!matches(account))
            {
                return null;
            }

            if (account.Authority > AuthorityType.User && !ClientAddress.IsLocal(address)
                && account.MatchesPasswordHash(StarterAccounts.ClientHash))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.STARTER_PASSWORD_REFUSED], account.Name, guesser);
                return null;
            }

            await authHub.ClearPasswordGuessesAsync(accountName, guesser);
            await ProtectAsync(account);
            return account;
        }

        // Read and written in one transaction: a session on its way out may be saving its bank to the same row.
        private async Task ProtectAsync(AccountDto account)
        {
            if (account.Password is not { Length: > 0 } clientHash || StoredPassword.IsProtected(clientHash))
            {
                return;
            }

            var hashed = StoredPassword.Protect(clientHash);
            await using var transaction = transactionScope.Begin();
            var stored = await accountDao.FirstOrDefaultAsync(a => a.AccountId == account.AccountId);
            if (stored?.Password != clientHash)
            {
                return;
            }

            stored.Password = hashed;
            if (await accountDao.TryInsertOrUpdateAsync(stored) != null)
            {
                await transaction.CommitAsync();
            }
        }
    }
}
