//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.ExchangeService;

namespace NosCore.GameObject.Messaging.Handlers.Map
{
    // A trade only settles between two players on the same map, so one left open across a map change
    // would hold both of them in it until they cancel.
    [UsedImplicitly]
    public sealed class TradeMapExitHandler(IExchangeService exchangeService)
    {
        [UsedImplicitly]
        public Task Handle(MapInstanceEnteredEvent evt) =>
            evt.ClientSession.HasPlayerEntity && evt.ClientSession.Character.InExchange
                ? exchangeService.CancelExchangeAsync(evt.ClientSession)
                : Task.CompletedTask;
    }
}
