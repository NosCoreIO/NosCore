//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Battle;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// What the cards a caster holds make of a skill's price, pace and reach, the same for a player, a NosMate and a monster.
public interface ICastTermsService
{
    int MpCost(IAliveEntity caster, int cost);

    // A skill can refuse to have its cooldown shortened; it can still be lengthened.
    int CooldownMs(IAliveEntity caster, short skillVNum, int milliseconds, AttackKind kind);

    int CastTimeMs(IAliveEntity caster, int castTime, AttackKind kind);

    // Cells added to or taken from the range of the caster's attacks.
    int RangeBonus(IAliveEntity caster);

    short Area(IAliveEntity caster, SkillKind kind, short targetRange);
}
