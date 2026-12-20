//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Location;

// 10/51, 123/51 and 128/31: damage to monsters raised on the maps of Acts 8, 9 and 10.
[HandlesBCard(BCardEffect.DodgeAndDefencePercentAct8MonsterDamageIncreased)]
[HandlesBCard(BCardEffect.Act9MonsterDamageIncreased)]
[HandlesBCard(BCardEffect.Act10MonsterDamageIncreased)]
public sealed class ActMonsterDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.MonsterDamage += context.InAct(ActOf(context.Card.Effect())) ? context.Value : 0;

    private static byte ActOf(BCardEffect effect) => effect switch
    {
        BCardEffect.DodgeAndDefencePercentAct8MonsterDamageIncreased => 8,
        BCardEffect.Act9MonsterDamageIncreased => 9,
        _ => 10,
    };
}
