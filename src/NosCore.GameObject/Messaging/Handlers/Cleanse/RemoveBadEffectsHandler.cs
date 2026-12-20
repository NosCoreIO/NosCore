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
    // Strips the bad cards up to FirstData's level.
    [UsedImplicitly]
    [OnBCardEffect(BCardEffect.LightAndShadowRemoveBadEffects)]
    public sealed class RemoveBadEffectsHandler(IBuffService buffService)
    {
        [UsedImplicitly]
        public Task Handle(BCardLandedEvent evt) =>
            buffService.RemoveUpToLevelAsync(evt.Target, BuffType.Bad, evt.BCard.FirstData);
    }
}
