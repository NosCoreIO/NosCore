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

// FirstData percent of the time, strips the bad cards up to SecondData's level.
[HandlesBCard(BCardEffect.SpecialisationBuffResistanceRemoveBadEffects)]
public sealed class ChanceToRemoveBadEffects(IBuffService buffService, IRandomProvider randomProvider) : IBCardLandingEffect
{
    public Task Handle(BCardLandedEvent evt) =>
        randomProvider.RollsPercent(evt.BCard.FirstData)
            ? buffService.RemoveUpToLevelAsync(evt.Target, BuffType.Bad, evt.BCard.SecondData)
            : Task.CompletedTask;
}
