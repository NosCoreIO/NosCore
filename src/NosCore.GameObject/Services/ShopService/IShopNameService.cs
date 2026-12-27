//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ShopService;

public interface IShopNameService
{
    // The name over the shop of each of these NPCs that has one, by the NPC's id.
    Task<IReadOnlyDictionary<int, I18NString>> LoadAsync(IReadOnlyCollection<MapNpcDto> npcs);
}
