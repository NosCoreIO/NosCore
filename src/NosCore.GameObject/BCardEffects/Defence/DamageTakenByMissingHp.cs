//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.MultAttackDamageTakenReducedByMissingHp, Reduces = true)]
public sealed class DamageTakenByMissingHp : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.DamageTaken += context.Signed(context.Card.FirstData > 0 ? context.MissingHpPercent / context.Card.FirstData : 0);
}
