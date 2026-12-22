//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.EquipmentService;

public interface IWornCardService
{
    // Keeps on the character every card a worn piece grants its wearer, and takes off the ones
    // whose piece is no longer worn.
    Task RefreshAsync(PlayerComponentBundle character);
}
