//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Event;

namespace NosCore.GameObject.Services.HiddenTimeSpaceService;

public interface IHiddenTimeSpaceService
{
    // Whether the map its user stands on hides something this rod can look for: a time-space or a quest's place.
    bool CanSearch(PlayerComponentBundle searcher, ItemDto rod);

    // One completed search: the rod is used up and its user learns how far off the energy field is.
    Task SearchAsync(ClientSession session);

    // Whether the stone can rise where its user stands, on an energy field the user found.
    bool CanRaise(PlayerComponentBundle owner, ItemDto stone);

    // Takes the materials and raises the stone on the energy field.
    Task RaiseAsync(ClientSession session, ItemDto stone, IEnumerable<RecipeItemDto> materials);

    // False when no hidden stone stands where the request points.
    Task<bool> TryRequestAsync(ClientSession session, TreqPacket packet);
}
