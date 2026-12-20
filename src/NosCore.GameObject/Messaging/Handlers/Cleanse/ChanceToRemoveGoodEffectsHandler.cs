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
    // FirstData percent of the time, strips the good cards below SecondData's level.
    [UsedImplicitly]
    [OnBCardEffect(BCardEffect.SpecialisationBuffResistanceRemoveBuffBelowLevel)]
    public sealed class ChanceToRemoveGoodEffectsHandler(IBuffService buffService, IRandomProvider randomProvider)
    {
        [UsedImplicitly]
        public Task Handle(BCardLandedEvent evt) =>
            randomProvider.RollsPercent(evt.BCard.FirstData)
                ? buffService.RemoveUpToLevelAsync(evt.Target, BuffType.Good, evt.BCard.SecondData - 1)
                : Task.CompletedTask;
    }
}
