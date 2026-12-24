//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Entities.Base;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    public class QuestQuestReward : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public Guid Id { get; set; }

        [Required]
        public short QuestRewardId { get; set; }

        [Required]
        public virtual QuestReward QuestReward { get; set; }

        [Required]
        public short QuestId { get; set; }

        [Required]
        public virtual Quest Quest { get; set; }

        // The prize's place on the quest's PRIZE line, which is its place in the reward window.
        public byte Position { get; set; }
    }
}
