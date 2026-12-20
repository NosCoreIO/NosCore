//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.Cleanse;

// Strips the toxic debuffs up to SecondData's level. Every skill carrying it has 3 as its first
// value, which nothing explains yet.
[HandlesBCard(BCardEffect.BuffCounteractPoison)]
public sealed class CounteractPoison(IBuffService buffService) : IBCardLandingEffect
{
    public Task Handle(BCardLandedEvent evt) =>
        buffService.RemoveWhereAsync(evt.Target, (buff, card) =>
            buff.BuffType == BuffType.Bad && card.Kind == CardKind.Toxic && card.Level <= evt.BCard.SecondData);
}
