//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AuthService
{
    public static class AccountLanguageExtensions
    {
        // Read and written in one transaction, which stores the language alone: a session still leaving saves
        // its bank to the same row, and a copy read earlier in the sign-in would undo that.
        public static async Task<bool> TrySaveLanguageAsync(this IDao<AccountDto, long> accountDao, IDaoTransactionScope transactionScope,
            long accountId, RegionType language)
        {
            await using var transaction = transactionScope.Begin();
            var account = await accountDao.FirstOrDefaultAsync(a => a.AccountId == accountId);
            if (account == null)
            {
                return false;
            }

            account.Language = language;
            if (await accountDao.TryInsertOrUpdateAsync(account) == null)
            {
                return false;
            }

            await transaction.CommitAsync();
            return true;
        }
    }
}
