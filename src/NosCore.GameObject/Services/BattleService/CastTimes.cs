//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

public static class CastTimes
{
    // A cast time counts tenths of a second. A monster's counts fifths, as its cooldowns do, and its blow lands
    // one of them early: packet traces put a monster's cast time of 10 at 1.8 s, 15 at 2.8 s and 30 at 5.8 s.
    public static Duration Of(IAliveEntity caster, int castTime) => Duration.FromMilliseconds(Milliseconds(caster, castTime));

    public static int Milliseconds(IAliveEntity caster, int castTime) => castTime <= 0 ? 0
        : caster is MonsterComponentBundle ? (castTime - 1) * 200
        : castTime * 100;
}
