//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.Packets.ClientPackets.Exchanges;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Exchange
{
    public class ExchangeRequestPackettHandler(ITradeService tradeService, ILogger<ExchangeRequestPackettHandler> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, ISessionRegistry sessionRegistry)
        : PacketHandler<ExchangeRequestPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(ExchangeRequestPacket packet, ClientSession clientSession)
        {
            if ((packet.RequestType is RequestExchangeType.Confirmed or RequestExchangeType.Cancelled)
                && sessionRegistry.TryGetCharacter(s => (s.VisualId == packet.VisualId)
                    && (s.MapInstanceId == clientSession.Character.MapInstanceId), out _))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.CANT_FIND_CHARACTER]);
                return Task.CompletedTask;
            }

            return packet.RequestType switch
            {
                RequestExchangeType.Requested => tradeService.RequestAsync(clientSession, packet.VisualId),
                RequestExchangeType.List => tradeService.AcceptAsync(clientSession, packet.VisualId),
                RequestExchangeType.Declined => tradeService.DeclineAsync(clientSession, packet.VisualId),
                RequestExchangeType.Confirmed => tradeService.ConfirmAsync(clientSession),
                RequestExchangeType.Cancelled => tradeService.CancelAsync(clientSession),
                _ => throw new ArgumentOutOfRangeException(nameof(packet))
            };
        }
    }
}
