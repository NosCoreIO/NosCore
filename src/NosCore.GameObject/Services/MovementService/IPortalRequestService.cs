//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MovementService
{
    public interface IPortalRequestService
    {
        // Confirmed once the player has agreed to what the way through costs.
        Task UseAsync(ClientSession session, bool confirmed = false);
    }
}
