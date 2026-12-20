//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Defence;

// Damage taken falls by SecondData percent while the holder's HP is below FirstData percent.
[HandlesBCard(BCardEffect.TeamArenaBuffLowHpDamageReduction)]
public sealed class LowHpDamageTaken : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (context.IsBelowHpPercent(context.Card.FirstData))
        {
            context.Totals.DamageTaken -= context.Card.SecondData;
        }
    }
}
