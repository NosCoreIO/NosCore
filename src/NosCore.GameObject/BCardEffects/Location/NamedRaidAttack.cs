//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Location;

// 127/11: damage to monsters raised in the raid FirstData names.
[HandlesBCard(BCardEffect.NamedRaidAndHardcoreAttack)]
public sealed class NamedRaidAttack : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.MonsterDamage += context.Map?.RaidNumber == context.Card.FirstData ? context.Card.SecondData : 0;
}
