//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.Database.Entities.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    // The card a specialist receives once its bar holds that many points.
    public class SpecialistGaugeTier : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int SpecialistGaugeTierId { get; set; }

        public short ItemVNum { get; set; }

        public virtual SpecialistGauge SpecialistGauge { get; set; }

        public SpecialistGaugeSide Side { get; set; }

        public short Points { get; set; }

        public short CardId { get; set; }

        public virtual Card Card { get; set; }
    }
}
