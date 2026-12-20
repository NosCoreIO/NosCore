//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.BCardEffects.Location;

[HandlesBCard(BCardEffect.IncreaseDamageToLODMonster)]
[HandlesBCard(BCardEffect.DecreaseDamageToLODMonster, Reduces = true)]
public sealed class LandOfDeathMonsterDamage : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.MonsterDamage += context.Map?.MapInstanceType == MapInstanceType.LodInstance ? context.First : 0;
}
