//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.MateService
{
    public interface ITeamBlessingService
    {
        // Grants the card of every team blessing whose NosMates the character all owns and that
        // works on the map it stands on, and takes away the ones that no longer apply.
        Task RefreshAsync(PlayerComponentBundle character);
    }
}
