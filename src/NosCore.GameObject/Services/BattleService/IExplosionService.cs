//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// Type 29 subtype 21: an explosion takes its damage straight off the HP of every enemy within its radius. The
// clients see the HP go down and a flash on each victim, never a blow. Subtype 11 has a chance instead of a
// radius, so it catches the target alone.
public interface IExplosionService
{
    // The explosion the attacker or its skill sets off once the blow lands, with those standing in its radius now.
    Explosion? Prepare(IAliveEntity attacker, IAliveEntity target, SkillInfo skill);

    Task ExplodeAsync(Explosion explosion);

    // The body of a fallen monster blows up a moment after its death, on whoever stands near it then.
    Task ExplodeAfterDeathAsync(MonsterComponentBundle fallen, int radius, int damage);
}

public sealed record Explosion(IReadOnlyList<IAliveEntity> Victims, int Damage);
