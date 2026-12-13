//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ClientPackets.Shops;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Shops
{
    public class SellPacketHandler(INpcSellService npcSellService) : PacketHandler<SellPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SellPacket sellPacket, ClientSession clientSession) =>
            sellPacket is { Slot: { } slot, Amount: { } amount }
                ? npcSellService.SellAsync(clientSession, (NoscorePocketType)sellPacket.Data, slot, amount)
                : Task.CompletedTask;
    }
}
