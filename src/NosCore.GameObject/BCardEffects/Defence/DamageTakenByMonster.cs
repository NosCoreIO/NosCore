//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.BearSpiritDamageAgainstMonsters)]
public sealed class DamageTakenByMonster : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.DamageTaken += context.Holder is MonsterComponentBundle ? context.First : 0;
}
