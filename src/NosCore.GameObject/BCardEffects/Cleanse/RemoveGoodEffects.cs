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

// Strips the good cards up to FirstData's level; a static good card stays.
[HandlesBCard(BCardEffect.LightAndShadowRemoveGoodEffects)]
public sealed class RemoveGoodEffects(IBuffService buffService) : IBCardLandingEffect
{
    public Task Handle(BCardLandedEvent evt) =>
        buffService.RemoveUpToLevelAsync(evt.Target, BuffType.Good, evt.BCard.FirstData);
}
