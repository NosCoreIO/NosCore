//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Pvp;

[HandlesBCard(BCardEffect.LeonaPassiveSkillDefenceIncreasedInPvp)]
[HandlesBCard(BCardEffect.LeonaPassiveSkillDefenceDecreasedInPvp, Reduces = true)]
public sealed class PvpDefence : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.PvpDefence += context.Value;
}
