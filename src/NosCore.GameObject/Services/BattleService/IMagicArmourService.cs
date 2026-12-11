//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

public interface IMagicArmourService
{
    /// <summary>Lets the target's magic armour take the blow and returns what gets through.</summary>
    Task<int> AbsorbAsync(IAliveEntity target, int damage);
}
