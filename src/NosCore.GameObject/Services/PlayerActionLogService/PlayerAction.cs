//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Audit;
using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.PlayerActionLogService
{
    public sealed record PlayerAction(PlayerActionType Type)
    {
        public long? OtherCharacterId { get; init; }

        public short? ItemVNum { get; init; }

        public Guid? ItemInstanceId { get; init; }

        public short? Amount { get; init; }

        public long? Gold { get; init; }

        public string? Command { get; init; }

        public UpgradePacketType? UpgradeKind { get; init; }

        public WarehouseType? Warehouse { get; init; }

        public static PlayerAction OfItem(PlayerActionType type, IItemInstance item, short amount) => new(type)
        {
            ItemVNum = item.ItemVNum,
            ItemInstanceId = item.Id,
            Amount = amount
        };

        // One row per stack the items went into; the gold is one payment, so it goes on the first row only.
        public static IEnumerable<PlayerAction> OfPlaced(PlayerActionType type, IEnumerable<PlacedStack> placed,
            long? otherCharacterId = null, long? gold = null) =>
            placed.Select((stack, i) => OfItem(type, stack.Stack.ItemInstance, stack.Added) with
            {
                OtherCharacterId = otherCharacterId,
                Gold = i == 0 ? gold : null
            });
    }
}
