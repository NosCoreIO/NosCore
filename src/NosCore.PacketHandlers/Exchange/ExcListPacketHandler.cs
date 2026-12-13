//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.Packets.ClientPackets.Exchanges;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Exchange
{
    public class ExcListPacketHandler(ITradeService tradeService) : PacketHandler<ExcListPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(ExcListPacket packet, ClientSession clientSession) =>
            tradeService.OfferAsync(clientSession, packet.Gold, packet.BankGold, packet.SubPackets);
    }
}
