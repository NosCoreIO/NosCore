//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ExchangeService;

namespace NosCore.GameObject.Messaging.Handlers.Map
{
    // A trade only settles between two players on the same map, so one left open across a map change
    // would hold both of them in it until they cancel.
    [UsedImplicitly]
    public sealed class TradeMapExitHandler(IExchangeService exchangeService, ISessionRegistry sessionRegistry)
    {
        [UsedImplicitly]
        public async Task Handle(MapInstanceEnteredEvent evt)
        {
            if (!evt.ClientSession.HasPlayerEntity || evt.ClientSession.Character.Exchange is not { } exchange)
            {
                return;
            }

            var close = exchangeService.CancelExchange(evt.ClientSession.Character);
            if (close == null)
            {
                return;
            }

            await evt.ClientSession.SendPacketAsync(close);
            if (sessionRegistry.TryGetCharacter(c => c.VisualId == exchange.PartnerId, out var partner))
            {
                await partner.SendPacketAsync(close);
            }
        }
    }
}
