//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.DataAttributes;
using NosCore.Data.Enumerations.I18N;
using NosCore.Database.Entities.Base;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    [StaticMetaData(LoadedMessage = LogLanguageKey.REPUTATIONLEVELS_LOADED, EmptyMessage = LogLanguageKey.NO_REPUTATIONLEVEL)]
    public class ReputationLevel : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public byte ReputationLevelId { get; set; }

        public long MinReputation { get; set; }

        public long? MaxReputation { get; set; }

        // The bands past the highest amount are places in the reputation ranking instead.
        public short? FirstPlace { get; set; }

        public short? LastPlace { get; set; }
    }
}
