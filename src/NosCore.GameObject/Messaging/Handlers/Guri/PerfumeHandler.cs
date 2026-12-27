//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.FairyUpgradeService;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.ShellService;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    // The item put in the perfume window becomes the player's own, for the perfume and gold the window showed.
    [UsedImplicitly]
    [OnGuri(GuriPacketType.Perfume)]
    public sealed class PerfumeHandler(IInventoryService inventoryService, IShellService shellService, IItemCatalog itemCatalog,
        IFairyUpgradeService fairyUpgradeService)
    {
        [UsedImplicitly]
        public async Task Handle(GuriPacketReceivedEvent evt)
        {
            var packet = evt.Packet;
            if (packet.Argument is not { } pocket
                || packet.VisualId is not { } slot || slot is < short.MinValue or > short.MaxValue
                || itemCatalog.GetItemWithEffect(ItemEffectType.Perfume) is not { } perfume)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            var inventory = character.Inventory;
            if (inventory.LoadBySlotAndType((short)slot, ((PocketType)pocket).ToNoscorePocketType()) is not
                    { ItemInstance: WearableInstance equipment } perfumed
                || equipment.BoundCharacterId is not { } owner || owner == character.CharacterId)
            {
                return;
            }

            var item = equipment.Item;
            var isFairy = equipment.IsFairy();
            var cost = isFairy
                ? fairyUpgradeService.GetPerfumeCost(equipment.Upgrade)
                : shellService.GetPerfumeCost(item.LevelMinimum, unchecked((byte)equipment.Rare), item.IsHeroic);
            var gold = isFairy ? fairyUpgradeService.PerfumeGoldCost : shellService.GetPerfumeGoldCost(item.LevelMinimum, item.IsHeroic);
            if (inventory.CountItem(perfume.VNum) < cost)
            {
                await SendAsync(evt, Game18NConstString.NotEnoughPerfume);
                return;
            }

            if (!await character.CanPayAsync(gold, I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughGold)))
            {
                return;
            }

            var packets = inventoryService.RemoveItemAmountByVNum(character, perfume.VNum, cost);
            var goldLeft = character.TakeGold(gold);
            equipment.BoundCharacterId = character.CharacterId;
            await session.SendPacketsAsync(packets);
            await session.SendPacketAsync(goldLeft);
            await session.SendPacketAsync(perfumed.GeneratePocketChange(perfumed.Type.ToPocketType(), perfumed.Slot));
            await SendAsync(evt, Game18NConstString.EquipmentPerfumed);
        }

        private static Task SendAsync(GuriPacketReceivedEvent evt, Game18NConstString message) =>
            evt.ClientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));
    }
}
