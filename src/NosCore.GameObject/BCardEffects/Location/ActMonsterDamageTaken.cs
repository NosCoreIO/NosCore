//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Location;

// Damage taken from monsters reduced on the maps of Acts 8, 9 and 10.
[HandlesBCard(BCardEffect.DodgeAndDefencePercentAct8MonsterDamageTakenReduced)]
[HandlesBCard(BCardEffect.Act9MonsterDamageTakenReduced)]
[HandlesBCard(BCardEffect.Act10MonsterDamageTakenReduced)]
public sealed class ActMonsterDamageTaken : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.MonsterDamageTakenReduced += context.InAct(ActOf(context.Card.Effect())) ? context.Value : 0;

    private static byte ActOf(BCardEffect effect) => effect switch
    {
        BCardEffect.DodgeAndDefencePercentAct8MonsterDamageTakenReduced => 8,
        BCardEffect.Act9MonsterDamageTakenReduced => 9,
        _ => 10,
    };
}
