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
    // One monster a skill calls up; each one it calls is drawn from its rows by weight.
    public class SkillSummon : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int SkillSummonId { get; set; }

        public short SkillVNum { get; set; }

        public virtual Skill Skill { get; set; }

        public short NpcMonsterVNum { get; set; }

        public virtual NpcMonster NpcMonster { get; set; }

        public byte Weight { get; set; }
    }
}
