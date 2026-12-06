//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Entities.Base;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Database.Entities
{
    public class NpcMonsterSkill : IStaticEntity
    {
        public virtual NpcMonster NpcMonster { get; set; }

        [Key]
        public long NpcMonsterSkillId { get; set; }

        public short NpcMonsterVNum { get; set; }

        public short Rate { get; set; }

        public virtual Skill Skill { get; set; }

        public short SkillVNum { get; set; }

        public byte Force { get; set; }

        // The skill the monster attacks with in place of a plain blow; it is never rolled for.
        public bool IsBasicAttack { get; set; }
    }
}
