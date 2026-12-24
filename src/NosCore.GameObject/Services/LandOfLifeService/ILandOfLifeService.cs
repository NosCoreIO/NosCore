//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.GameObject.Services.LandOfLifeService;

public interface ILandOfLifeService
{
    bool IsLandOfLife(short mapId);

    // Tells the player why they cannot go in, if they cannot.
    Task<bool> CanEnterAsync(ClientSession session);

    Task ShowTimeLeftAsync(ClientSession session);

    void RefreshExperienceRate();

    // Takes a minute off the day's time of a player inside, and sends them out once none is left.
    Task SpendMinuteAsync(ClientSession session);
}
