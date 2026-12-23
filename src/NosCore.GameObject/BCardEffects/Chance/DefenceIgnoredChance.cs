//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.BCardEffects.Chance;

[HandlesBCard(BCardEffect.StealBuffIgnoreDefenceChance)]
public sealed class DefenceIgnoredChance : IBCardOwnHitEffect
{
    public static void Apply(in BCardStatContext context) =>
        (context.Totals.DefenceIgnoredChance ??= []).Add(new ChanceDamage(context.Card.FirstData, context.Card.SecondData));
}
