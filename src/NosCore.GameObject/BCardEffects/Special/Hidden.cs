//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Special;

[HandlesBCard(BCardEffect.SpecialActionsHide)]
[HandlesBCard(BCardEffect.FalconSkillHide)]
[HandlesBCard(BCardEffect.FourthGlacernonFamilyRaidInvisibleEvenWhenAttacked)]
public sealed class Hidden : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.Hidden = true;
}
