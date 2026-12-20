//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Special;

[HandlesBCard(BCardEffect.AttackAndDefencePerDebuff)]
public sealed class AttackAndDefencePerDebuff : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        var share = context.Card.FirstData * context.BadBuffCount;
        context.Totals.DamageAll += share;
        context.Totals.DefencePercent += share;
    }
}
