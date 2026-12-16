//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Database.Entities.Base;

namespace NosCore.Database.Entities
{
    // How many times a character cleared a raid on the day it last cleared it, for the raids limited per day.
    public class RaidEntry : SynchronizableBaseEntity
    {
        public virtual Character Character { get; set; }

        public long CharacterId { get; set; }

        public short RaidId { get; set; }

        public byte Used { get; set; }

        public Instant UsedAt { get; set; }
    }
}
