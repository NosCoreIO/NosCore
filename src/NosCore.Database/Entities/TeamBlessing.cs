//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using NosCore.Data.Enumerations.Character;
using NosCore.Database.Entities.Base;

namespace NosCore.Database.Entities
{
    // A card granted to a player who owns every NosMate of the team.
    public class TeamBlessing : IStaticEntity
    {
        public TeamBlessing()
        {
            TeamBlessingMember = new HashSet<TeamBlessingMember>();
        }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short TeamBlessingId { get; set; }

        public short CardId { get; set; }

        public virtual Card Card { get; set; }

        public TeamBlessingScope Scope { get; set; }

        public TeamBlessingTarget Target { get; set; }

        public virtual ICollection<TeamBlessingMember> TeamBlessingMember { get; set; }
    }
}
