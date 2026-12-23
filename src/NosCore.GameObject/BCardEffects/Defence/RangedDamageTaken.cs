//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.DamageRangedIncreased)]
[HandlesBCard(BCardEffect.DamageRangedDecreased, Reduces = true)]
public sealed class RangedDamageTaken : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.ChanceDamageTaken ??= []).Add(new ChanceDamageTaken(100, context.Value, AttackKind.Ranged));
}
