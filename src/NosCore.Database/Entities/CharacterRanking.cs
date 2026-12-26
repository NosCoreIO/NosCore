//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Database.Entities.Base;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Database.Entities
{
    // One day's Messenger rankings, written by the master and read by every channel.
    public class CharacterRanking : IEntity
    {
        public CharacterRanking()
        {
            Places = new HashSet<CharacterRankingPlace>();
        }

        [Key]
        public long CharacterRankingId { get; set; }

        public Instant BuiltAt { get; set; }

        public virtual ICollection<CharacterRankingPlace> Places { get; set; }
    }
}
