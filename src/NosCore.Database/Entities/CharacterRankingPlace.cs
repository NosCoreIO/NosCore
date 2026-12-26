//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.Database.Entities.Base;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Database.Entities
{
    // The character as it was when the ranking was built.
    public class CharacterRankingPlace : IEntity
    {
        [Key]
        public long CharacterRankingPlaceId { get; set; }

        public virtual CharacterRanking CharacterRanking { get; set; }

        public long CharacterRankingId { get; set; }

        public byte ServerId { get; set; }

        public CharacterRankingType RankingType { get; set; }

        public short Place { get; set; }

        public long CharacterId { get; set; }

        [MaxLength(255)]
        required public string Name { get; set; }

        public byte Level { get; set; }

        public byte HeroLevel { get; set; }

        public long Score { get; set; }
    }
}
