//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    // Opening a stack of raid boxes asks how many to open, then sends the box's effect, slot, vnum
    // and that count, or no count for the last box, which the server asked about; each one opens as if it had been used on its own. The bag sends guri 300, the raid
    // inventory window guri 301 with a slot of its own pocket.
    [UsedImplicitly]
    [OnGuri(GuriPacketType.UseBoxItem)]
    [OnGuri(GuriPacketType.UseBoxItemStack)]
    public sealed class BoxStackOpenHandler(IGameEventDispatcher gameEvents, IBuffService buffService)
    {
        [UsedImplicitly]
        public async Task Handle(GuriPacketReceivedEvent evt)
        {
            var packet = evt.Packet;
            if (packet.VisualId is not (>= 0 and <= short.MaxValue) || packet.Data is not { } vnum
                || !int.TryParse(packet.Value ?? "1", out var count) || count <= 0)
            {
                return;
            }

            var session = evt.ClientSession;
            if (buffService.HasEffect(session.Character, BCardEffect.TimeCircleSkillsItemCannotBeUsed))
            {
                return;
            }

            var slot = (short)packet.VisualId.Value;
            var pocket = packet.Type == GuriPacketType.UseBoxItemStack ? NoscorePocketType.Raid : NoscorePocketType.Main;
            var inventory = session.Character.Inventory;
            for (var opened = 0; opened < count; opened++)
            {
                var box = inventory.LoadBySlotAndType(slot, pocket);
                if (box?.ItemInstance.Item is not { Effect: ItemEffectType.BoxEffect } || box.ItemInstance.ItemVNum != vnum)
                {
                    return;
                }

                var amountBefore = box.ItemInstance.Amount;
                await gameEvents.RaiseAsync(new ItemUsedEvent(session, box,
                    session.Character.GenerateUseItem(pocket.ToPocketType(), slot, 1, null)));
                if (inventory.LoadBySlotAndType(slot, pocket)?.ItemInstanceId == box.ItemInstanceId
                    && box.ItemInstance.Amount == amountBefore)
                {
                    return;
                }
            }
        }
    }
}
