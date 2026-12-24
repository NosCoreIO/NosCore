//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Entities.Base;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    /// <summary>Fishing spots that share their fish.</summary>
    public class FishingGround : IStaticEntity
    {
        public FishingGround()
        {
            FishingSpots = new HashSet<FishingSpot>();
            FishingCatches = new HashSet<FishingCatch>();
        }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short FishingGroundId { get; set; }

        /// <summary>The Angler card level it takes to fish here.</summary>
        public byte LevelMinimum { get; set; }

        /// <summary>The Angler card level from which a catch gives no more experience.</summary>
        public byte LevelMaximum { get; set; }

        /// <summary>The title for having caught every fish of this ground.</summary>
        public short TitleVNum { get; set; }

        public virtual Item Title { get; set; }

        public virtual ICollection<FishingSpot> FishingSpots { get; set; }

        public virtual ICollection<FishingCatch> FishingCatches { get; set; }
    }
}
