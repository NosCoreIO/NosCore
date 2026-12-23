//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.HitRecovery;

[HandlesBCard(BCardEffect.LordHatusRestoreHpFromDamageTaken)]
public sealed class HpFromDamageTaken : IBCardDamageTakenEffect
{
    public static void Apply(in BCardLineContext<HitRecoveryTotals> context)
        => context.Totals.Hp += context.Totals.CappedShare(context.Card);
}
