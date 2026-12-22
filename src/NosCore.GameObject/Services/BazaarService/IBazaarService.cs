//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BazaarService
{
    public interface IBazaarService
    {
        List<BazaarLink> GetBazaar(long id, byte? index, byte? pageSize, BazaarListType? typeFilter,
            byte? subTypeFilter, byte? levelFilter, byte? rareFilter, byte? upgradeFilter, long? sellerFilter);

        Task<LanguageKey> AddBazaarAsync(Guid operationId, Guid itemInstanceId, long characterId, string? characterName,
            bool hasMedal, long price, bool isPackage, short duration, short amount);

        List<BazaarLink> SearchBazaar(BazaarSearch search);

        Task<bool> BuyBazaarAsync(Guid operationId, long id, short count, long price, long buyerId);

        Task<BazaarLink?> ModifyBazaarAsync(Guid operationId, long id, long sellerId, long price);

        Task<BazaarClaim?> ClaimBazaarAsync(Guid operationId, long id, long sellerId);

        Task<bool> SettleBazaarAsync(Guid operationId);

        Task<bool> CompensateBazaarAsync(Guid operationId);

        Task<int> ResolveAbandonedAsync(IReadOnlySet<long> onlineCharacterIds);

        Task<int> DeleteUncollectedAsync();
    }
}
