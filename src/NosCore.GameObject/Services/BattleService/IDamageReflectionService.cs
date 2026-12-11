//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

public interface IDamageReflectionService
{
    /// <summary>Turns a share of the damage the target just took back on the attacker (types 20 and 104).</summary>
    Task ReflectAsync(IAliveEntity target, IAliveEntity attacker, int damageTaken, bool critical = false);
}
