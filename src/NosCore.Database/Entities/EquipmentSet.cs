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
    /// <summary>Pieces whose BCards count while one of them is worn in each slot the set covers.</summary>
    public class EquipmentSet : IStaticEntity
    {
        public EquipmentSet()
        {
            BCards = new HashSet<BCard>();
            Pieces = new HashSet<EquipmentSetPiece>();
        }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short EquipmentSetId { get; set; }

        /// <summary>Percent chance, on a hit worth RecoveryMinDamagePercent of the maximum HP, to get RecoveryPercent of it back.</summary>
        public byte RecoveryChance { get; set; }

        public byte RecoveryPercent { get; set; }

        public byte RecoveryMinDamagePercent { get; set; }

        /// <summary>Percent chance, on a landed hit, to put SplashCardId on the target and spread SplashPercent of the damage within SplashRadius.</summary>
        public byte SplashChance { get; set; }

        public short? SplashCardId { get; set; }

        public byte SplashPercent { get; set; }

        public byte SplashRadius { get; set; }

        public virtual ICollection<BCard> BCards { get; set; }

        public virtual ICollection<EquipmentSetPiece> Pieces { get; set; }
    }
}
