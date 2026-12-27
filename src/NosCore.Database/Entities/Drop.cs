//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;
using NosCore.Database.Entities.Base;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Database.Entities
{
    public class Drop : IStaticEntity
    {
        public int Amount { get; set; }

        public int DropChance { get; set; }

        [Key]
        public short DropId { get; set; }

        public virtual Item Item { get; set; }

        public short VNum { get; set; }

        // The one map every monster drops it on, for loot narrower than a map type.
        public short? MapId { get; set; }

        public virtual Map? Map { get; set; }

        public virtual MapType? MapType { get; set; }

        public MapTypeType? MapTypeId { get; set; }

        public short? MonsterVNum { get; set; }

        public virtual NpcMonster? NpcMonster { get; set; }
    }
}
