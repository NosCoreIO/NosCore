//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ImprovementRules;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Data.Enumerations;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    public static class TargetedItemExtensions
    {
        public static InventoryItemInstance? FindTarget(this ItemUsedEvent evt) =>
            evt.Packet.TargetType is { } type && evt.Packet.TargetSlot is { } slot
                ? evt.ClientSession.Character.Inventory.LoadBySlotAndType(slot, type.ToNoscorePocketType())
                : null;

        // The same use again, as the yes of a question sends it.
        public static UseItemPacket ConfirmedUse(this ItemUsedEvent evt) =>
            evt.ClientSession.Character.GenerateUseItem(evt.Packet.Type, evt.Packet.Slot, 1, 0, evt.Packet.TargetType, evt.Packet.TargetSlot);

        public static Task SendMessageAsync(this ItemUsedEvent evt, Game18NConstString message) =>
            evt.ClientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));

        // True, and the player told why, when the piece is in a condition that rules the improvement out.
        public static async Task<bool> RefusesAsync(this ItemUsedEvent evt, Improvement improvement, IItemInstance piece)
        {
            if (improvement.RefusalFor(piece, evt.ClientSession.Character.CharacterId) is not { } refusal)
            {
                return false;
            }

            if (refusal.Line is { } line)
            {
                await evt.SendMessageAsync(line);
            }

            return true;
        }

        public static async Task RefreshGearAsync(this ItemUsedEvent evt, InventoryItemInstance gear, IBattleStatsProvider battleStatsProvider)
        {
            var character = evt.ClientSession.Character;
            if (gear.Type != NoscorePocketType.Wear)
            {
                await evt.ClientSession.SendPacketAsync(gear.GeneratePocketChange(gear.Type.ToPocketType(), gear.Slot));
                return;
            }

            await evt.ClientSession.SendPacketAsync(character.GenerateEquipment());
            if (character.HatInvisible)
            {
                await evt.ClientSession.SendPacketAsync(character.GenerateEq());
            }

            await evt.ClientSession.SendPacketAsync(character.GenerateSc(battleStatsProvider));
        }
    }
}
