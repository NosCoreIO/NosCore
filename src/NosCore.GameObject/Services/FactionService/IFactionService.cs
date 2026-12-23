//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FactionService;

public interface IFactionService
{
    Task ChangeAsync(PlayerComponentBundle character, FactionType faction);

    Task FollowFamilyAsync(PlayerComponentBundle character, bool joined);
}
