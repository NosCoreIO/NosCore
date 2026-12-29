//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CatchUpService;

public interface ICatchUpService
{
    // Reads again what the players here hold that others change from elsewhere, and shows it to them.
    Task CatchUpAsync(bool friendsOnly = false);
}
