//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.Database.Entities.Base;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    // The bar a specialist card fills as its skills are cast.
    public class SpecialistGauge : IStaticEntity
    {
        public SpecialistGauge()
        {
            Tiers = new HashSet<SpecialistGaugeTier>();
        }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short ItemVNum { get; set; }

        public virtual Item Item { get; set; }

        public SpecialistGaugeType Type { get; set; }

        public short Maximum { get; set; }

        public virtual ICollection<SpecialistGaugeTier> Tiers { get; set; }
    }
}
