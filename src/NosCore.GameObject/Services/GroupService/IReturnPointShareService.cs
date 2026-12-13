//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.GroupService;

public interface IReturnPointShareService
{
    // Offers the sharer's point of return to every other member online.
    Task ShareAsync(PlayerComponentBundle sharer);

    // Copies the sharer's point of return onto a member who was offered it.
    Task AcceptAsync(PlayerComponentBundle member, PlayerComponentBundle sharer);

    Task DeclineAsync(PlayerComponentBundle member, PlayerComponentBundle sharer);
}
