//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

public static class CastTimes
{
    // A player's cast time counts tenths of a second, that of a monster, an NPC or a NosMate fifths, and the blow
    // always lands one of them early: in the packet traces a player's cast time of 10 takes 0.9 s and a monster's 1.8 s.
    private static int Milliseconds(IAliveEntity caster, int castTime) =>
        Math.Max(0, castTime - 1) * (caster is PlayerComponentBundle ? 100 : 200);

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
