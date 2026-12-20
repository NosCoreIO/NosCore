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

// Type 131 subtype 5: up to FirstData debuffs at or below SecondData's level, picked at random.
[HandlesBCard(BCardEffect.RemoveDebuffsUpToLevel)]
public sealed class RemoveDebuffsUpToLevel(IBuffService buffService) : IBCardLandingEffect
{
    public Task Handle(BCardLandedEvent evt) =>
        buffService.RemoveSomeBadAsync(evt.Target, evt.BCard.FirstData, evt.BCard.SecondData);
}
