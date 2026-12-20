//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.Cleanse
{
    // Strips the timed cards of group FirstData up to SecondData's level.
    [UsedImplicitly]
    [OnBCardEffect(BCardEffect.BuffCancelGroupOfEffects)]
    public sealed class CancelGroupOfEffectsHandler(IBuffService buffService)
    {
        [UsedImplicitly]
        public Task Handle(BCardLandedEvent evt) =>
            buffService.RemoveWhereAsync(evt.Target, (buff, card) =>
                !buff.Static && card.GroupId == evt.BCard.FirstData && card.Level <= evt.BCard.SecondData);
    }
}
