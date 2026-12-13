//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.GameObject.Services.WorldEntryService;

// One part of what a character is sent on game start. Steps run by ascending Order: those below
// zero before the character is placed on its map, the others after.
public interface IWorldEntryStep
{
    int Order { get; }

    Task SendAsync(ClientSession session);
}
