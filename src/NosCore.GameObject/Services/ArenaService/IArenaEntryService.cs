//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.GameObject.Services.ArenaService
{
    public interface IArenaEntryService
    {
        // Asks for the fee; the question's yes answer comes back as an arena packet.
        Task AskAsync(ClientSession session, NpcComponentBundle npc, short type);

        Task EnterAsync(ClientSession session, short type);
    }
}
