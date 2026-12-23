//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.SpecialistGaugeService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    [UsedImplicitly]
    public sealed class SpecialistGaugeHandler(ISpecialistGaugeService specialistGaugeService)
    {
        [UsedImplicitly]
        public Task Handle(SpecialistGaugeFilledEvent evt) => specialistGaugeService.FillAsync(evt.Character, evt.Points, evt.SecondPoints);

        [UsedImplicitly]
        public Task Handle(BuffExpiredEvent evt) => specialistGaugeService.EndTierAsync(evt.Character, evt.CardId);
    }
}
