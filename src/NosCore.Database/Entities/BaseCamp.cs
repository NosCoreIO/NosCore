//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NodaTime;
using NosCore.Database.Entities.Base;
using NosCore.Packets.Enumerations;

namespace NosCore.Database.Entities
{
    // The base camp a side has standing in Glacernon.
    [Index(nameof(ServerId), nameof(Faction), IsUnique = true)]
    public class BaseCamp : SynchronizableBaseEntity
    {
        public byte ServerId { get; set; }

        public FactionType Faction { get; set; }

        public short MonsterVNum { get; set; }

        public short MapId { get; set; }

        public short MapX { get; set; }

        public short MapY { get; set; }

        public Instant BuiltAt { get; set; }
    }
}
