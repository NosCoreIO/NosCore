//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarService
    {
        Task<LanguageKey> AddBazaarAsync(Guid operationId, Guid itemInstanceId, long characterId, string? characterName,
            bool hasMedal, long price, bool isPackage, short duration, short amount);

        Task<bool> BuyBazaarAsync(Guid operationId, long id, short count, long price, long buyerId);

        Task<BazaarLink?> ModifyBazaarAsync(Guid operationId, long id, long sellerId, long price);

        Task<BazaarClaim?> ClaimBazaarAsync(Guid operationId, long id, long sellerId);
    }
}
