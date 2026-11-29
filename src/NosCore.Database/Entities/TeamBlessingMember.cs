//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using NosCore.Database.Entities.Base;

namespace NosCore.Database.Entities
{
    // One NosMate a team blessing asks for.
    public class TeamBlessingMember : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int TeamBlessingMemberId { get; set; }

        public short TeamBlessingId { get; set; }

        public virtual TeamBlessing TeamBlessing { get; set; }

        public short NpcMonsterVNum { get; set; }

        public virtual NpcMonster NpcMonster { get; set; }
    }
}
