//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Location;

// 127/21: damage to monsters raised in hardcore raids.
[HandlesBCard(BCardEffect.AllHardcoreRaidsAttack)]
public sealed class HardcoreRaidAttack : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.MonsterDamage += context.InHardcoreRaid ? context.Card.FirstData : 0;
}
