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
    // Locks the option picked in the list a Fairy Effect Lock opened.
    public sealed class PrfixPacketHandler(IInventoryService inventoryService, IShellOptionService shellOptionService)
        : PacketHandler<PrfixPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(PrfixPacket packet, ClientSession session)
        {
            var character = session.Character;
            var inventory = character.Inventory;
            if (inventory.LoadBySlotAndType(packet.Slot, NoscorePocketType.Equipment)?.ItemInstance is not WearableInstance fairy
                || !fairy.IsFairy() || fairy.IsBoundToAnother(character.CharacterId)
                || fairy.OptionsNewestFirst() is not { } options || options.Any(o => o.IsLocked)
                || options.ElementAtOrDefault(packet.OptionIndex) is not { } picked
                || inventory.Values.FirstOrDefault(i => i.ItemInstance.Item.Effect == ItemEffectType.FairyEffectLock) is not { } effectLock)
            {
                return;
            }

            var kept = options.Select(o => o.CopyFor(fairy.Id)).ToList();
            kept[packet.OptionIndex].IsLocked = true;
            await character.UseUpOneAsync(inventoryService, effectLock);
            await shellOptionService.ReplaceAsync(fairy, kept);
            fairy.RolledOptions = null;
            await session.SendPacketAsync(new PaCompl2Packet
            {
                OptionLevel = picked.Level,
                OptionType = picked.Type,
                OptionValue = picked.Value,
                Message = Game18NConstString.TheFollowingEffectHasBeenLocked
            });
        }
    }
}
