//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FairyOptionService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;

namespace NosCore.PacketHandlers.Upgrades
{
    // Which of the two sets an enchantment showed the fairy keeps.
    public sealed class PrgbPacketHandler(IShellOptionService shellOptionService) : PacketHandler<PrgbPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(PrgbPacket packet, ClientSession session)
        {
            if (packet.Pocket != PocketType.Equipment
                || session.Character.Inventory.LoadBySlotAndType(packet.Slot, NoscorePocketType.Equipment)?.ItemInstance
                    is not WearableInstance { RolledOptions: { } rolled } fairy)
            {
                return;
            }

            fairy.RolledOptions = null;
            if (packet.Choice != EnchantmentChoice.After)
            {
                return;
            }

            await shellOptionService.ReplaceAsync(fairy, rolled);
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ChangedFairyOptionEffects));
            await session.SendPacketAsync(fairy.GeneratePaSuc());
        }
    }
}
