//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.GameObject.Services.FactionWarService;

// Players who earn no contribution points for an hour lose their place in Glacernon.
public interface IGlacernonIdleService
{
    Task CheckAsync(ClientSession session);
}
