//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.ExchangeService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    [UsedImplicitly]
    public sealed class BlowEndsOccupationHandler(IExchangeService exchangeService)
    {
        [UsedImplicitly]
        public Task Handle(EntityDamagedEvent evt)
        {
            if (evt.Damage <= 0 || evt.Target is not PlayerComponentBundle target)
            {
                return Task.CompletedTask;
            }

            return target switch
            {
                { InShop: true } => target.CloseShopAsync(),
                { InExchange: true } => exchangeService.BreakOffExchangeAsync(target),
                _ => Task.CompletedTask,
            };
        }
    }
}
