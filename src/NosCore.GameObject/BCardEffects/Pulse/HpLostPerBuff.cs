//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Pulse;

[HandlesBCard(BCardEffect.HideBarrelSkillHpPerBuffStackReduced)]
public sealed class HpLostPerBuff : IBCardPulseEffect
{
    public static void Apply(in BCardPulseContext context)
        => context.Totals.HpLossFixed += context.Times * Math.Min((long)context.Card.FirstData * context.Totals.GoodBuffs, context.Card.SecondData);
}
