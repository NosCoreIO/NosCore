//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.QuestService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Messaging.Handlers.MapItem
{
    [UsedImplicitly]
    public sealed class DropHandler(IInventoryService inventoryService, IGameEventDispatcher gameEvents, IQuestService questService,
        IPlayerActionLogService playerActionLog)
    {
        [UsedImplicitly]
        public async Task Handle(MapItemPickedUpEvent evt)
        {
            var item = evt.ItemInstance;
            if (item == null || (item.Item.ItemType == ItemType.Map
                && (!evt.ForQuest || item.Item.Effect == ItemEffectType.RaidCollectQuestItem)))
            {
                return;
            }

            var session = evt.ClientSession;
            var visualId = evt.VisualId;
            var amount = evt.Amount;
            var mapInstance = session.Character.MapInstance;
            if (evt.ForQuest || item.Item.ItemType is ItemType.Quest1 or ItemType.Quest2
                && questService.TakesQuestItem(session.Character, evt.VNum, QuestItemSource.Pickup))
            {
                // A collect quest's drop never reaches the bag, not even one more than the quest asks for.
                if (mapInstance.TryRemoveMapItem(visualId))
                {
                    await session.Character.PartyOn(mapInstance.EcsWorld).ForEachPlayerAsync(member =>
                        questService.CountQuestItemAsync(member, evt.VNum, amount, QuestItemSource.Pickup));

                    await mapInstance.SendPacketAsync(evt.GenerateGet());
                }

                return;
            }

            if (!inventoryService.HasRoomFor(session.Character, item))
            {
                await RefuseAsync(evt);
                return;
            }

            if (!mapInstance.TryRemoveMapItem(visualId))
            {
                return;
            }

            var pickedUp = (IItemInstance)item.Clone();
            pickedUp.Id = Guid.NewGuid();
            var itemInstance = InventoryItemInstance.Create(pickedUp, session.Character.CharacterId);
            var placed = inventoryService.PlaceItem(session.Character, itemInstance) ?? [];
            var added = placed.Select(p => p.Stack).ToList();
            var pocketChange = added.GeneratePocketChange();

            if (pocketChange != null)
            {
                var inv = added[0];
                foreach (var action in PlayerAction.OfPlaced(PlayerActionType.ItemPickedUp, placed))
                {
                    playerActionLog.Record(session.Character, action);
                }

                await session.SendPacketAsync(pocketChange);
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Green, Game18NConstString.ReceivedThisItem,
                    2, inv.ItemInstance.ItemVNum.ToString(), amount));
                await session.SendPacketAsync(session.Character.GenerateIcon(1, inv.ItemInstance.ItemVNum));
                await mapInstance.SendPacketAsync(evt.GenerateGet());

                if (mapInstance.Kind.AnnouncesPickups)
                {
                    await mapInstance.SendPacketAsync(session.Character.GenerateSayi2(SayColorType.Yellow, Game18NConstString.CharacterHasReceivedItem, 13,
                        $"{session.Character.Name} {inv.ItemInstance.Item.VNum}"));
                }

                await gameEvents.RaiseAsync(new ItemsReceivedEvent(session.Character, inv.ItemInstance.ItemVNum, amount));
            }
            else
            {
                await RefuseAsync(evt);
            }
        }

        private static async Task RefuseAsync(MapItemPickedUpEvent evt)
        {
            if (evt.Packet.PickerType != VisualType.Npc)
            {
                await evt.ClientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSpace));
                return;
            }

            await evt.ClientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FullInventory));
            await evt.ClientSession.SendPacketAsync(new GuriPacket
            {
                Type = GuriPacketType.MatePickUpRefused,
                Argument = (uint)VisualType.Npc,
                EntityId = evt.Packet.PickerId
            });
        }
    }
}
