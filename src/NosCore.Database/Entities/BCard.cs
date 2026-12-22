//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Database.Entities.Base;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Database.Entities
{
    public class BCard : IStaticEntity
    {
        [Key]
        public int BCardId { get; set; }

        public byte SubType { get; set; }

        public BCardType.CardType Type { get; set; }

        public int FirstData { get; set; }

        public int SecondData { get; set; }

        public virtual Card? Card { get; set; }

        public virtual Item? Item { get; set; }

        public virtual Skill? Skill { get; set; }

        public virtual NpcMonster? NpcMonster { get; set; }

        public short? CardId { get; set; }

        public short? ItemVNum { get; set; }

        public short? SkillVNum { get; set; }

        public short? NpcMonsterVNum { get; set; }

        public virtual EquipmentSet? EquipmentSet { get; set; }

        public short? EquipmentSetId { get; set; }

        public byte CastType { get; set; }

        public int ThirdData { get; set; }

        public bool IsLevelScaled { get; set; }

        public bool IsLevelDivided { get; set; }

        public bool IsSecondLevelScaled { get; set; }

        public bool AppliesToCaster { get; set; }

        // Percent chance that this BCard takes effect when its card is applied; 0 means always.
        public byte Chance { get; set; }

        // A card's 2ST effects, which only start once the card's Delay has passed.
        public bool IsSideEffect { get; set; }

        public byte Slot { get; set; }

        public BCardRecipient Recipient { get; set; }
    }
}
