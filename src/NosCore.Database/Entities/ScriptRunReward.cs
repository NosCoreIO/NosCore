//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Entities.Base;
using NosCore.Packets.Enumerations;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    // What a tutorial run step hands over when the client plays it, in Order.
    public class ScriptRunReward : IStaticEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public Guid Id { get; set; }

        [Required]
        public Guid ScriptId { get; set; }

        [Required]
        public virtual Script Script { get; set; }

        public byte Order { get; set; }

        public short? SkillVNum { get; set; }

        public virtual Skill? Skill { get; set; }

        public short? ItemVNum { get; set; }

        public virtual Item? Item { get; set; }

        public short Amount { get; set; }

        public sbyte Rare { get; set; }

        public byte Upgrade { get; set; }

        // The levels the player is raised to; higher ones are kept.
        public byte? Level { get; set; }

        public byte? JobLevel { get; set; }

        // Said to the player as the reward is given.
        public Game18NConstString? Line { get; set; }

        // Shown in the middle of the screen after the line.
        public Game18NConstString? Notice { get; set; }
    }
}
