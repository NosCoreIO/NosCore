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

// Strips the timed cards of group FirstData up to SecondData's level.
[HandlesBCard(BCardEffect.BuffCancelGroupOfEffects)]
public sealed class CancelGroupOfEffects(IBuffService buffService) : IBCardLandingEffect
{
    public Task Handle(BCardLandedEvent evt) =>
        buffService.RemoveWhereAsync(evt.Target, (buff, card) =>
            !buff.Static && card.GroupId == evt.BCard.FirstData && card.Level <= evt.BCard.SecondData);
}
