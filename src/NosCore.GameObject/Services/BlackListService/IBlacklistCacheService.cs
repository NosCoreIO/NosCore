//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BlackListService;

public interface IBlacklistCacheService
{
    Task<IReadOnlyList<CharacterRelationStatus>> GetBlacklistedAsync(long characterId);

    // Reads the character's blacklist from the master and keeps it on the character for as long as
    // it is online here, so the checks made for every line said near it stay on this server.
    Task<IReadOnlyList<CharacterRelationStatus>> RefreshAsync(PlayerComponentBundle character);
}
