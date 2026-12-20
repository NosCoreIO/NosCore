//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

[HandlesBCard(BCardEffect.MultDefenceDamageReducedPerDebuffStack, Reduces = true)]
[HandlesBCard(BCardEffect.MultDefenceDamageIncreasedPerDebuffStack)]
public sealed class DamageTakenPerDebuff : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.DamageTaken += context.Signed(Math.Min(context.Card.FirstData * context.BadBuffCount, context.Card.SecondData));
}
