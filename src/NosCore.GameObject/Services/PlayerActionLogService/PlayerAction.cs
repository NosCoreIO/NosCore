//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using System;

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

        public static PlayerAction OfItem(PlayerActionType type, IItemInstance item, short amount) => new(type)
        {
            ItemVNum = item.ItemVNum,
            ItemInstanceId = item.Id,
            Amount = amount
        };
    }
}
