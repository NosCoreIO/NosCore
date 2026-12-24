//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.MapEntryService;

// Whether a player may go to a map of the open world. Every way there asks: portals, people, ships, wings, amulets.
public interface IMapEntryService
{
    // The line telling the player why they may not go there, or null when they may.
    IPacket? RefusalFor(PlayerComponentBundle character, short mapId);

    // Tells the player why they may not go there, if they may not.
    Task<bool> CanEnterAsync(ClientSession session, short mapId);
}
