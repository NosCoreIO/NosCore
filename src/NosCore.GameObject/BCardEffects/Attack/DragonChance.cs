//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Attack;

[HandlesBCard(BCardEffect.LordCalvinasSummonDragonChance)]
[HandlesBCard(BCardEffect.LordCalvinasSummonFireDragonChance)]
[HandlesBCard(BCardEffect.LordCalvinasSummonIceDragonChance)]
[HandlesBCard(BCardEffect.LordCalvinasSummonMoonlightDragonChance)]
[HandlesBCard(BCardEffect.SeSpecialistSummonLightDragonChance)]
public sealed class DragonChance : IBCardStatEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.SummonedStrikes ??= []).Add(new SummonedStrike(context.First, context.Second));
}
