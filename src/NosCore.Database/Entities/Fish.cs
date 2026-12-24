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
    /// <summary>A fish of the fish log.</summary>
    public class Fish : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short ItemVNum { get; set; }

        public virtual Item Item { get; set; }

        /// <summary>Its row in the client's fish log.</summary>
        public byte LogIndex { get; set; }

        /// <summary>Whether it bends the rod hard when it bites.</summary>
        public bool IsLegendary { get; set; }

        /// <summary>The smallest size it is caught at, in cm.</summary>
        public short MinimumSize { get; set; }

        /// <summary>The size it stays just below without a bonus, in cm.</summary>
        public short MaximumSize { get; set; }

        /// <summary>What catching it gives the Angler card.</summary>
        public int JobExperience { get; set; }
    }
}
