//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Audit;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Packets.Enumerations;
using System;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Database.Entities
{
    // No foreign key to the character: a row has to outlive the character it is about.
    public class PlayerActionLog
    {
        [Key]
        public long PlayerActionLogId { get; set; }

        public long CharacterId { get; set; }

        public PlayerActionType PlayerActionType { get; set; }

        public Instant Time { get; set; }

        public short MapId { get; set; }

        public long? OtherCharacterId { get; set; }

        public short? ItemVNum { get; set; }

        public Guid? ItemInstanceId { get; set; }

        public short? Amount { get; set; }

        public long? Gold { get; set; }

        [MaxLength(255)]
        public string? Command { get; set; }

        public UpgradePacketType? UpgradeKind { get; set; }

        public WarehouseType? Warehouse { get; set; }
    }
}
