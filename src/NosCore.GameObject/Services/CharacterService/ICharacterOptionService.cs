//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public interface ICharacterOptionService
    {
        // isActive is the state of the option window's box, as the client sends it.
        Task SetAsync(ClientSession session, GopPacketType option, bool isActive);

        Task RejectFriendRequestsAsync(ClientSession session, bool rejects);
    }
}
