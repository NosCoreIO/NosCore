//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ClientPackets.Inventory;

namespace NosCore.GameObject.Messaging.Events
{
    // Invoked inline by UseItemPacketHandler, so every handler runs under the session's packet lock.
    // Routed by the item's effect and type (OnItemEffect, OnItemType).
    public sealed record ItemUsedEvent(ClientSession ClientSession, InventoryItemInstance InventoryItem, UseItemPacket Packet) : IKeyedGameEvent, IPlayerRequestEvent
    {
        public IAliveEntity? Subject => ClientSession.HasPlayerEntity ? ClientSession.Character : null;

        public bool PlayerHasLeft => !ClientSession.HasPlayerEntity;

        public IEnumerable<GameEventKey> RouteKeys =>
        [
            new(typeof(OnItemEffectAttribute), (long)InventoryItem.ItemInstance.Item.Effect),
            new(typeof(OnItemTypeAttribute), (long)InventoryItem.ItemInstance.Item.ItemType),
        ];
    }
}
