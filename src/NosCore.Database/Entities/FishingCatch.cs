//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Entities.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    /// <summary>Something a fishing ground gives.</summary>
    public class FishingCatch : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short FishingCatchId { get; set; }

        public short FishingGroundId { get; set; }

        public virtual FishingGround FishingGround { get; set; }

        public short ItemVNum { get; set; }

        public virtual Item Item { get; set; }

        /// <summary>Out of 100 000.</summary>
        public int Chance { get; set; }

        /// <summary>Comes on top of the fish, on a roll of its own.</summary>
        public bool IsExtra { get; set; }
    }
}
