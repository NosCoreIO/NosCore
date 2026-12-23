//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.Pulse;

[HandlesBCard(BCardEffect.DrainTransferEnemyHp)]
public sealed class DrainTransferHp : IBCardPulseEffect
{
    public static void Apply(in BCardPulseContext context)
        => context.Totals.DrainedHp += context.Times
            * BattleStatsProvider.ScaleByLevel(context.Card, context.Buff.CasterLevel ?? context.Totals.Bearer.Level);
}
