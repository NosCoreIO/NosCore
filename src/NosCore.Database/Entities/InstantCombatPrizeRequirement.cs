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
    public class InstantCombatPrizeRequirement : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short InstantCombatPrizeRequirementId { get; set; }

        /// <summary>The lowest level of the bracket this requirement is for.</summary>
        public byte LevelMinimum { get; set; }

        /// <summary>The wave whose prize it gates.</summary>
        public byte Wave { get; set; }

        /// <summary>The damage a player must deal to the room's monsters during the wave to receive its prize.</summary>
        public int RequiredDamage { get; set; }

        /// <summary>The gold the prize pays.</summary>
        public long Gold { get; set; }
    }
}
