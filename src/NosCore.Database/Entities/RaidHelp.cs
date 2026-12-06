//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Database.Entities.Base;

namespace NosCore.Database.Entities
{
    // When a character last won a raid above its recommended level, which counts once a day per raid.
    public class RaidHelp : SynchronizableBaseEntity
    {
        public virtual Character Character { get; set; }

        public long CharacterId { get; set; }

        public short RaidId { get; set; }

        public Instant HelpedAt { get; set; }
    }
}
