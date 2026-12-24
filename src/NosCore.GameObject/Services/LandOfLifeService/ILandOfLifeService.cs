//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.LandOfLifeService;

public interface ILandOfLifeService
{
    bool IsLandOfLife(short mapId);

    // Why the player cannot go in, whatever their level, or null when they can.
    Game18NConstString? RefusalFor(PlayerComponentBundle character);

    Task ShowTimeLeftAsync(ClientSession session);

    void RefreshExperienceRate();

    // Takes a minute off the day's time of a player inside, and sends them out once none is left.
    Task SpendMinuteAsync(ClientSession session);
}
