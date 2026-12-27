//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Globalization;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NodaTime;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    // The window that asks how many boxes to open sends the box's slot, vnum and that count; the yes to the server's
    // own question sends no count. The bag sends guri 300, the raid inventory window guri 301 with a slot of its own pocket
    // and opens its stack one box at a time, with a short bar before each further one.
    [UsedImplicitly]
    [OnGuri(GuriPacketType.UseBoxItem)]
    [OnGuri(GuriPacketType.UseBoxItemStack)]
    public sealed class BoxStackOpenHandler(IGameEventDispatcher gameEvents, IBuffService buffService, IClock clock)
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
            if (packet.Type == GuriPacketType.UseBoxItem)
            {
                while (count > 0 && await OpenAsync(session, slot, NoscorePocketType.Main, vnum))
                {
                    count--;
                }

                return;
            }

            var now = clock.GetCurrentInstant();
            var character = session.Character;
            if (character.PendingDelayType == DelayPacketType.OpenChest && !character.TryCompleteDelay(DelayPacketType.OpenChest, slot, now))
            {
                return;
            }

            if (!await OpenAsync(session, slot, NoscorePocketType.Raid, vnum) || count == 1
                || character.Inventory.LoadBySlotAndType(slot, NoscorePocketType.Raid) == null)
            {
                return;
            }

            await character.StartDelayAsync(new DelayPacket
            {
                Delay = 300,
                Type = DelayPacketType.OpenChest,
                Packet = new ClientGuriPacket
                {
                    Type = packet.Type,
                    Argument = packet.Argument,
                    VisualId = packet.VisualId,
                    Data = vnum,
                    Value = (count - 1).ToString(CultureInfo.InvariantCulture),
                }
            }, slot, now);
        }

        private async Task<bool> OpenAsync(ClientSession session, short slot, NoscorePocketType pocket, long vnum)
        {
            var inventory = session.Character.Inventory;
            var box = inventory.LoadBySlotAndType(slot, pocket);
            if (box?.ItemInstance.Item is not { Effect: ItemEffectType.BoxEffect or ItemEffectType.SimpleRaidBox } || box.ItemInstance.ItemVNum != vnum)
            {
                return false;
            }

            var amountBefore = box.ItemInstance.Amount;
            await gameEvents.RaiseAsync(new ItemUsedEvent(session, box,
                session.Character.GenerateUseItem(pocket.ToPocketType(), slot, 1, null)));
            return inventory.LoadBySlotAndType(slot, pocket)?.ItemInstanceId != box.ItemInstanceId
                || box.ItemInstance.Amount != amountBefore;
        }
    }
}
