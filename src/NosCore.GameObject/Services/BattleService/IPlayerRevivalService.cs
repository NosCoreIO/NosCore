//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.GameObject.Services.BattleService;

public interface IPlayerRevivalService
{
    // Brings the player back where they fell with this share of their HP and MP.
    Task ReviveHereAsync(ClientSession session, int percent);

    Task ReviveAtSavePointAsync(ClientSession session);

    // A revive question left unanswered sends the fallen player to the save point once it times out.
    void ReviveAtSavePointUnlessAnswered(PlayerComponentBundle player);
}
