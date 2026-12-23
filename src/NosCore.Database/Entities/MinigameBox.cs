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
    public class MinigameBox : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short MinigameBoxId { get; set; }

        public short MinigameVNum { get; set; }

        public virtual Item Minigame { get; set; }

        /// <summary>The reward box, 0 for the lowest score band.</summary>
        public byte Level { get; set; }

        /// <summary>The durability the minigame loses when a player takes this box.</summary>
        public short DurabilityCost { get; set; }
    }
}
