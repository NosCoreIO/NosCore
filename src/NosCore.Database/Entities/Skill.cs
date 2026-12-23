//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Battle;
using NosCore.Database.Entities.Base;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    public class Skill : IStaticEntity
    {
        public Skill()
        {
            CharacterSkill = new HashSet<CharacterSkill>();
            Combo = new HashSet<Combo>();
            ShopSkill = new HashSet<ShopSkill>();
            NpcMonsterSkill = new HashSet<NpcMonsterSkill>();
            BCards = new HashSet<BCard>();
        }

        public short AttackAnimation { get; set; }

        public short CastAnimation { get; set; }

        public short CastEffect { get; set; }

        public short CastId { get; set; }

        public short CastTime { get; set; }

        public virtual ICollection<CharacterSkill> CharacterSkill { get; set; }

        public byte Class { get; set; }

        public virtual ICollection<Combo> Combo { get; set; }

        public short Cooldown { get; set; }

        /// <summary>Cells hit, "dx,dy,..." from the caster facing north. Null when there is none.</summary>
        [MaxLength(512)]
        public string? CellPattern { get; set; }

        /// <summary>The cells lie around the target, facing away from the caster, instead of around the caster.</summary>
        public bool CellsAroundTarget { get; set; }

        public byte CpCost { get; set; }

        public short Effect { get; set; }

        public byte Element { get; set; }

        public byte HitType { get; set; }

        public short ItemVNum { get; set; }

        public byte LevelMinimum { get; set; }

        public byte MinimumAdventurerLevel { get; set; }

        public byte MinimumArcherLevel { get; set; }

        public byte MinimumMagicianLevel { get; set; }

        public byte MinimumSwordmanLevel { get; set; }

        public bool MinimumLevelIsChampionLevel { get; set; }

        public bool UsesSecondaryWeapon { get; set; }

        public SkillKind Kind { get; set; }

        public SkillTrigger Trigger { get; set; }

        // The caster stays in the skill's attack animation instead of going back to standing.
        public bool HoldsPose { get; set; }

        // Skill.dat files the Adventurer's skills under class 0 together with emotes, courses and passives.
        public bool IsAdventurerSkill { get; set; }

        public short MpCost { get; set; }

        [Required]
        [MaxLength(255)]
        [I18NString(typeof(I18NSkill))]
        public required string Name { get; set; }

        public virtual ICollection<NpcMonsterSkill> NpcMonsterSkill { get; set; }

        public int Price { get; set; }

        public byte Range { get; set; }

        public virtual ICollection<ShopSkill> ShopSkill { get; set; }

        public byte SkillType { get; set; }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short SkillVNum { get; set; }

        public short TargetRange { get; set; }

        public byte TargetType { get; set; }

        public byte Type { get; set; }

        public short UpgradeSkill { get; set; }

        public short UpgradeType { get; set; }

        public virtual ICollection<BCard> BCards { get; set; }
    }
}
