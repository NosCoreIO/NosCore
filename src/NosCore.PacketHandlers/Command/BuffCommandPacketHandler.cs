//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class BuffCommandPacketHandler(ICardCatalog cardCatalog, IBuffService buffService)
        : PacketHandler<BuffCommandPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(BuffCommandPacket packet, ClientSession session)
        {
            var card = cardCatalog.GetCard(packet.CardId);
            return card == null
                ? session.CannotFindAsync(packet.CardId)
                : buffService.ApplyAsync(session.Character, card, cardCatalog.GetCardBCards(card.CardId), session.Character);
        }
    }
}
