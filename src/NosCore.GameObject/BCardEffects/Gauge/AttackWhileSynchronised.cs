//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.Gauge;

[HandlesBCard(BCardEffect.HeroSummonAndSyncAttackWithDimensionalSynchronisation)]
public sealed class AttackWhileSynchronised : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        context.Totals.DamageAll += context.First * SynchronisationLevel.Of(context.Holder, context.Buffs);
}
