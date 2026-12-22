//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Pulse;

[HandlesBCard(BCardEffect.RecoveryAndDamagePercentHpPerDebuffStackIncreased)]
public sealed class HpPerDebuff : IBCardPulseEffect
{
    public static void Apply(in BCardPulseContext context)
        => context.Totals.HpGainPercent += context.Times * Math.Min((long)context.Card.FirstData * context.Totals.Debuffs, context.Card.SecondData);
}
