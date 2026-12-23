//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

public static class CastTimes
{
    // A cast time counts tenths of a second. A monster's counts fifths, as its cooldowns do, and its blow lands
    // one of them early: packet traces put a monster's cast time of 10 at 1.8 s, 15 at 2.8 s and 30 at 5.8 s.
    private static int Milliseconds(IAliveEntity caster, int castTime) => castTime <= 0 ? 0
        : caster is MonsterComponentBundle ? (castTime - 1) * 200
        : castTime * 100;

    private const int HundredthMilliseconds = 10;

    // Cards on the caster change the wind-up of a skill that has one: by hundredths of a second for its kind of
    // attack (type 75) and by a percentage for all of them (type 18 subtype 1).
    public static int Milliseconds(IAliveEntity caster, int castTime, AttackKind kind, IBuffService buffs)
    {
        var milliseconds = Milliseconds(caster, castTime);
        if (milliseconds == 0)
        {
            return 0;
        }

        int hundredths = 0, percent = 100;
        foreach (var bCard in buffs.GetActiveBuffs(caster).SelectMany(buff => buff.BCards))
        {
            switch (bCard.Effect())
            {
                case BCardEffect.CastingEffectDurationIncreased: percent += bCard.FirstData; break;
                case BCardEffect.JumpBackPushMeleeDurationIncreased when kind == AttackKind.Melee:
                case BCardEffect.JumpBackPushRangedDurationIncreased when kind == AttackKind.Ranged:
                case BCardEffect.JumpBackPushMagicalDurationIncreased when kind == AttackKind.Magical:
                    hundredths += bCard.FirstData;
                    break;
            }
        }

        return milliseconds * percent / 100 + hundredths * HundredthMilliseconds;
    }
}
