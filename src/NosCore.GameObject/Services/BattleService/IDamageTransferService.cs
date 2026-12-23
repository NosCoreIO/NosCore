//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

public interface IDamageTransferService
{
    /// <summary>
    /// Lets whoever put a 67/11 card on the target take their share of the blow, and returns that share.
    /// </summary>
    Task<int> TransferAsync(IAliveEntity attacker, IAliveEntity target, int damage);
}
