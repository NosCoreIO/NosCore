//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Exchanges;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ExchangeService
{
    // The player-facing trade flow: the request and its answer, the offer, and the confirmation that settles it.
    public interface ITradeService
    {
        // A request or answer may name no player; it is then refused like one naming someone absent.
        Task RequestAsync(ClientSession session, long? targetId);

        Task AcceptAsync(ClientSession session, long? requesterId);

        Task DeclineAsync(ClientSession session, long? requesterId);

        // Must run under the session's packet lock, as a packet handler does: settling takes the partner's lock too.
        Task ConfirmAsync(ClientSession session);

        Task CancelAsync(ClientSession session);

        Task OfferAsync(ClientSession session, long gold, long bankGold, IReadOnlyList<ExcListSubPacket?>? items);
    }
}
