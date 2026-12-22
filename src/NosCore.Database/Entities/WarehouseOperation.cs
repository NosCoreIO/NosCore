//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Database.Entities.Base;
using System;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Database.Entities
{
    // What a deposit onto a warehouse stack added, written with the stack, so a channel that lost the
    // answer asks for this deposit's own outcome rather than reading back a stack others also change.
    public class WarehouseOperation : IEntity
    {
        [Key]
        public Guid WarehouseOperationId { get; set; }

        public short Amount { get; set; }

        public Instant CreatedAt { get; set; }
    }
}
