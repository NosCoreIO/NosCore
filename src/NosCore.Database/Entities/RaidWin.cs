//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Database.Entities.Base;

namespace NosCore.Database.Entities
{
    // The wins a character has counted towards a raid's daily limit on the day of its last win.
    public class RaidWin : SynchronizableBaseEntity
    {
        public virtual Character Character { get; set; }

        public long CharacterId { get; set; }

        public short RaidId { get; set; }

        public Instant LastWonAt { get; set; }

        public byte Wins { get; set; }
    }
}
