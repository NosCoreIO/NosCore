//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BankService;
using NosCore.Packets.ClientPackets.Bank;

namespace NosCore.PacketHandlers.Bank
{
    public class GboxPacketHandler(IBankGoldService bankGoldService) : PacketHandler<GboxPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(GboxPacket packet, ClientSession clientSession) =>
            bankGoldService.MoveGoldAsync(clientSession, packet.Type, packet.Amount, packet.Mode);
    }
}
