//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.BossMonstersSkillSunchaserAttackWhenSunWolfHealthy)]
public sealed class AttackBesideCompanion : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.Holder is PlayerComponentBundle holder && holder.Companion() is { } companion
            && (long)companion.Hp * 100 > (long)companion.MaxHp * context.Card.FirstData)
        {
            context.Totals.FactorAttackAll += context.Card.SecondData;
        }
    }
}
