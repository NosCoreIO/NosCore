//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MinilandService;

public interface IMinilandVisitService
{
    Task InviteAsync(ClientSession owner, string characterName);

    // Answers an invitation, or visits a friend's miniland when there is none.
    Task JoinAsync(ClientSession visitor, VisualType answer, long ownerId);
}
