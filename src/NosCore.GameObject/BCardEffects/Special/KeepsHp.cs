//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Special;

[HandlesBCard(BCardEffect.HideBarrelSkillNoHpConsumption)]
[HandlesBCard(BCardEffect.SummonedMonsterAttackNoHpMpConsumption)]
public sealed class KeepsHp : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) => context.Totals.KeepsHp = true;
}
