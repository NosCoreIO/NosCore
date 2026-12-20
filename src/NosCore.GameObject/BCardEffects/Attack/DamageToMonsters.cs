//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.TargetDamageToMonstersIncreased)]
[HandlesBCard(BCardEffect.IncreaseDamageToMonsters)]
[HandlesBCard(BCardEffect.DecreaseDamageToMonsters, Reduces = true)]
public sealed class DamageToMonsters : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.MonsterDamage += context.Value;
}
