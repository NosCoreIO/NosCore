//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.IncreaseDamageToLowLevelPlant)]
[HandlesBCard(BCardEffect.DecreaseDamageToLowLevelPlant)]
[HandlesBCard(BCardEffect.IncreaseDamageToLowLevelAnimal)]
[HandlesBCard(BCardEffect.DecreaseDamageToLowLevelAnimal)]
[HandlesBCard(BCardEffect.IncreaseDamageToLowLevelMonster)]
[HandlesBCard(BCardEffect.DecreaseDamageToLowLevelMonster)]
[HandlesBCard(BCardEffect.IncreaseDamageToKovolt)]
[HandlesBCard(BCardEffect.DecreaseDamageToKovolt)]
[HandlesBCard(BCardEffect.IncreaseDamageToCatsie)]
[HandlesBCard(BCardEffect.DecreaseDamageToCatsie)]
[HandlesBCard(BCardEffect.IncreaseDamageToLowLevelSpirit)]
[HandlesBCard(BCardEffect.DecreaseDamageToLowLevelSpirit)]
[HandlesBCard(BCardEffect.IncreaseDamageToAngel)]
[HandlesBCard(BCardEffect.DecreaseDamageToAngel)]
[HandlesBCard(BCardEffect.IncreaseDamageToDemon)]
[HandlesBCard(BCardEffect.DecreaseDamageToDemon)]
[HandlesBCard(BCardEffect.IncreaseDamageToLowLevelUndead)]
[HandlesBCard(BCardEffect.DecreaseDamageToLowLevelUndead)]
[HandlesBCard(BCardEffect.LeonaPassiveSkillIncreaseDamageAgainst)]
[HandlesBCard(BCardEffect.HugeSnowmanHighLevelDragonDamageIncreased)]
public sealed class DamageToRace : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context)
    {
        if (RaceDamage.FromBCard(context.Card) is { } raceDamage)
        {
            (context.Totals.RaceDamage ??= []).Add(raceDamage);
        }
    }
}
