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
public sealed class DamageWithHealthySunWolf : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.Holder is PlayerComponentBundle player && player.LivingSunWolf() is { } wolf
            && (long)wolf.Hp * 100 > (long)wolf.MaxHp * context.Card.FirstData)
        {
            context.Totals.DamageAll += context.Card.SecondData;
        }
    }
}
