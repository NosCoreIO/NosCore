//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Pulse;

[HandlesBCard(BCardEffect.FocusEnemyAttentionSkillFocusEnemyAttention)]
public sealed class DrawAttention : IBCardPulseEffect
{
    public static void Apply(in BCardPulseContext context) => context.Totals.DrawsAttention = true;
}
