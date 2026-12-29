//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapEntryService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    // The Wing of Return asks whether to save where it was used, then sends the character to its place
    // of revival either way; the Amulet of Return marks the saved point and brings it back there.
    // Where the place of revival is the desert's only the desert wing works, elsewhere only the ordinary one.
    // The bugle works in both and is never used up.
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.Teleport)]
    public sealed class ReturnItemHandler(IInventoryService inventoryService, IRespawnService respawnService, IMapChangeService mapChangeService, IClock clock,
        IMapEntryService mapEntryService, IMapSpotCatalog mapSpots, IMapInstanceRegistry maps, IItemDeliveryService itemDelivery)
    {
        private const byte SaveAnswered = 1;
        private const byte DontSaveAnswered = 2;
        private const byte SaveAndLeave = 3;
        private const byte LeaveWithoutSaving = 4;
        private const byte AmuletConfirmed = 1;
        private const byte AmuletLeave = 2;
        private const byte SunsetLeave = 1;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var effect = (TeleportEffectValue)item.EffectValue;
            if (effect is not (TeleportEffectValue.WingOfReturn or TeleportEffectValue.DesertWingOfReturn
                or TeleportEffectValue.BugleOfReturn or TeleportEffectValue.AmuletOfReturn or TeleportEffectValue.SunsetTeleport))
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            if (!character.MapInstance.Kind.IsOpenWorld)
            {
                await SayAsync(session, Game18NConstString.CanNotBeUsedHere);
                return;
            }

            if (effect == TeleportEffectValue.SunsetTeleport)
            {
                await UseSunsetTeleportAsync(evt);
                return;
            }

            var inDesert = respawnService.ResolveRespawnMapTypeId(character.MapInstance.Map.MapId) == RespawnType.DefaultAct5;
            if (effect == (inDesert ? TeleportEffectValue.WingOfReturn : TeleportEffectValue.DesertWingOfReturn))
            {
                await SayAsync(session, Game18NConstString.CanNotBeUsedHere);
                return;
            }

            if (effect != TeleportEffectValue.AmuletOfReturn)
            {
                await UseWingAsync(evt, consumed: effect != TeleportEffectValue.BugleOfReturn);
                return;
            }

            await UseAmuletAsync(evt);
        }

        private async Task UseSunsetTeleportAsync(ItemUsedEvent evt)
        {
            if (evt.Packet.Mode != 0 && (evt.Packet.Mode != SunsetLeave || !CompleteDelay(evt)))
            {
                return;
            }

            var session = evt.ClientSession;
            if (mapSpots.Find(MapSpotType.SunsetCliff) is not { } spot || maps.GetBaseMapById(spot.MapId) == null)
            {
                await SayAsync(session, Game18NConstString.CanNotBeUsedHere);
                return;
            }

            if (!await mapEntryService.CanEnterAsync(session, spot.MapId))
            {
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await SendDelayAsync(evt, SunsetLeave, parameter: null);
                return;
            }

            var item = evt.InventoryItem;
            var (pocket, slot) = (item.Type, item.Slot);
            if (!session.Character.Inventory.TryPay(item, 1, out var payment))
            {
                return;
            }

            var moved = false;
            try
            {
                moved = await mapChangeService.TryChangeMapAsync(session, spot.MapId, spot.MapX, spot.MapY);
            }
            finally
            {
                if (!moved && !session.IsHandedOver)
                {
                    await itemDelivery.ReturnConsumedAsync(session.Character, item, 1, payment);
                }
            }

            if (moved && !session.IsClosing)
            {
                await session.SendPacketAsync(session.Character.Inventory.LoadBySlotAndType(slot, pocket)
                    .GeneratePocketChange(pocket.ToPocketType(), slot));
            }
        }

        private async Task UseWingAsync(ItemUsedEvent evt, bool consumed)
        {
            var session = evt.ClientSession;
            var character = session.Character;
            var itemInstance = evt.InventoryItem;
            var pocket = itemInstance.Type.ToPocketType();
            var mapId = character.MapInstance.Map.MapId;

            switch (evt.Packet.Mode)
            {
                case 0:
                    await session.SendPacketAsync(new DlgiPacket
                    {
                        YesPacket = character.GenerateUseItem(pocket, itemInstance.Slot, SaveAnswered, 0),
                        NoPacket = character.GenerateUseItem(pocket, itemInstance.Slot, DontSaveAnswered, 0),
                        Question = respawnService.ResolveRespawnMapTypeId(mapId) == RespawnType.DefaultAct5
                            ? Game18NConstString.AmuletMessageToSavePositionAndReturnToDesertVillage
                            : Game18NConstString.AmuletMessageToSavePositionAndReturnToVillage,
                    });
                    return;
                case SaveAnswered:
                case DontSaveAnswered:
                    await SendDelayAsync(evt, evt.Packet.Mode == SaveAnswered ? SaveAndLeave : LeaveWithoutSaving);
                    return;
                case SaveAndLeave:
                case LeaveWithoutSaving:
                    if (!CompleteDelay(evt))
                    {
                        return;
                    }

                    if (consumed)
                    {
                        await evt.ClientSession.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
                    }

                    if (evt.Packet.Mode == SaveAndLeave)
                    {
                        respawnService.SetReturnPoint(character, mapId, character.PositionX, character.PositionY);
                    }

                    var (respawnMapId, x, y) = respawnService.GetRespawnLocation(character, respawnService.ResolveRespawnMapTypeId(mapId));
                    await mapChangeService.ChangeMapAsync(session, respawnMapId, x, y);
                    return;
            }
        }

        private async Task UseAmuletAsync(ItemUsedEvent evt)
        {
            var session = evt.ClientSession;
            var returnPoint = respawnService.GetReturnPoint(session.Character, session.Character.MapInstance.Map.MapId);
            if (returnPoint == null)
            {
                // A point held in another group cannot be reached from here.
                await SayAsync(session, respawnService.HasReturnPoint(session.Character)
                    ? Game18NConstString.CanNotBeUsedHere
                    : Game18NConstString.NoReturnPoint);
                return;
            }

            var (mapId, x, y) = returnPoint.Value;
            if (mapEntryService.RefusalFor(session.Character, mapId) != null)
            {
                await SayAsync(session, Game18NConstString.CantBack);
                return;
            }

            switch (evt.Packet.Mode)
            {
                case 0:
                    var itemInstance = evt.InventoryItem;
                    await session.SendPacketAsync(new RpPacket
                    {
                        MapId = mapId,
                        X = x,
                        Y = y,
                        Packet = session.Character.GenerateUseItem(itemInstance.Type.ToPocketType(), itemInstance.Slot, AmuletConfirmed, 0),
                    });
                    return;
                case AmuletConfirmed:
                    await SendDelayAsync(evt, AmuletLeave);
                    return;
                case AmuletLeave:
                    if (!CompleteDelay(evt))
                    {
                        return;
                    }

                    await evt.ClientSession.Character.UseUpOneAsync(inventoryService, evt.InventoryItem);
                    await mapChangeService.ChangeMapAsync(session, mapId, x, y);
                    return;
            }
        }

        private Task SendDelayAsync(ItemUsedEvent evt, byte nextMode, short? parameter = 0)
        {
            var itemInstance = evt.InventoryItem;
            var character = evt.ClientSession.Character;
            return character.StartDelayAsync(new DelayPacket
            {
                Delay = 5000,
                Type = DelayPacketType.ItemInUse,
                Packet = character.GenerateUseItem(itemInstance.Type.ToPocketType(), itemInstance.Slot, nextMode, parameter)
            }, (itemInstance.ItemInstanceId, nextMode), clock.GetCurrentInstant());
        }

        private bool CompleteDelay(ItemUsedEvent evt)
        {
            return evt.ClientSession.Character.TryCompleteDelay(DelayPacketType.ItemInUse,
                (evt.InventoryItem.ItemInstanceId, (byte)evt.Packet.Mode), clock.GetCurrentInstant());
        }

        private static Task SayAsync(ClientSession session, Game18NConstString message)
        {
            return session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, message));
        }
    }
}
