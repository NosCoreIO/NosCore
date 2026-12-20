//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.DamageIncreasedOnLowHpTarget)]
public sealed class DamageToLowHpTarget : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.LowHpTargetDamage ??= []).Add(new LowHpTargetDamage(context.Card.FirstData, context.Card.SecondData));
}
