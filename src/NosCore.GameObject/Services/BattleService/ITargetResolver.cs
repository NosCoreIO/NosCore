//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Services.BattleService;

// Who a skill or an effect reaches, for harm and for help.
public interface ITargetResolver
{
    // The primary target first, then whoever else an area skill strikes.
    IReadOnlyList<IAliveEntity> Resolve(IAliveEntity attacker, IAliveEntity primaryTarget, SkillInfo skill);

    // Everyone the attacker may hit within the skill's target range of a map cell.
    IReadOnlyList<IAliveEntity> ResolveArea(IAliveEntity attacker, MapInstance mapInstance, short x, short y,
        SkillInfo skill);

    // Everyone on the other side from the holder within range cells of where it stands.
    IReadOnlyList<IAliveEntity> ResolveAround(IAliveEntity holder, MapInstance mapInstance, int range);

    // The same whatever state the holder is in, even fallen.
    IReadOnlyList<IAliveEntity> ResolveAroundBody(IAliveEntity holder, MapInstance mapInstance, int range);

    // The holder's friends among the players and monsters within range, which is who a card's effect reaches.
    IReadOnlyList<IAliveEntity> ResolveAlliesAround(IAliveEntity holder, MapInstance mapInstance, int range);

    // Everyone a support skill lands on: its recipient alone, or its caster followed by the friends it reaches.
    IReadOnlyList<IAliveEntity> ResolveSupported(IAliveEntity caster, IAliveEntity recipient, MapInstance mapInstance,
        SkillInfo skill);

    bool CanSupport(IAliveEntity caster, IAliveEntity recipient);
}
