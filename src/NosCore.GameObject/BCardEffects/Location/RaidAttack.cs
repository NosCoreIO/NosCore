//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.BCardEffects.Location;

// 131/11: damage to monsters raised in raids.
[HandlesBCard(BCardEffect.RaidAttackIncreased)]
public sealed class RaidAttack : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.MonsterDamage += context.Map?.MapInstanceType is MapInstanceType.RaidInstance
            or MapInstanceType.FamilyRaidInstance ? context.Card.FirstData : 0;
}
