//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Shops
{
    public class PdtsePacketHandler(IProductionService productionService) : PacketHandler<PdtsePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(PdtsePacket packet, ClientSession session)
        {
            return packet.Type switch
            {
                PdtsePacketType.Produce when packet.StartsCooking => productionService.CookAsync(session, packet.VNum, null),
                PdtsePacketType.Produce when session.Character.NpcDialog?.Window == NpcDialogWindow.Cooking =>
                    packet.CookingStationId is { } id ? productionService.CookAsync(session, packet.VNum, id) : Task.CompletedTask,
                // A station ID is valid on the wire. In an equipment window only a button or the absent value fits.
                PdtsePacketType.Produce when packet.OptionOrStationId == -1 || packet.OptionOrStationId == (long)packet.Option =>
                    productionService.ProduceAsync(session, packet.VNum, packet.EquipmentSlot, packet.UseLimitedMaterials, packet.Option),
                PdtsePacketType.ShowRecipe => productionService.ShowRecipeAsync(session, packet.VNum),
                PdtsePacketType.ShowExchange => productionService.ShowExchangeAsync(session, packet.VNum),
                _ => Task.CompletedTask
            };
        }
    }
}
