//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Entities.Base;

namespace NosCore.Database.Entities
{
    /// <summary>How often a character caught a fish, and the biggest one.</summary>
    public class CharacterFish : SynchronizableBaseEntity
    {
        public long CharacterId { get; set; }

        public virtual Character Character { get; set; }

        public short FishItemVNum { get; set; }

        public virtual Fish Fish { get; set; }

        public int Amount { get; set; }

        /// <summary>In cm.</summary>
        public short BiggestSize { get; set; }
    }
}
