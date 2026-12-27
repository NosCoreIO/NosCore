//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AuthService
{
    public interface IWorldEntryService
    {
        Task EnterAsync(ClientSession session, string accountName);

        // The player gave the right second-factor code.
        Task EnterWithCodeAsync(ClientSession session);

        Task ChangeChannelAsync(ClientSession session, string accountName, byte slot);
    }
}
