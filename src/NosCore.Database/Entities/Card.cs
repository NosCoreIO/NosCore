//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Entities.Base;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Shared.Enumerations;

namespace NosCore.Database.Entities
{
    public class Card : IStaticEntity
    {
        public Card()
        {
            BCards = new HashSet<BCard>();
            StaticBuff = new HashSet<StaticBuff>();
            QuestCardReward = new HashSet<QuestCardReward>();
        }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short CardId { get; set; }

        public int Duration { get; set; }

        public int EffectId { get; set; }

        public bool HasLastingEffect { get; set; }

        public byte Level { get; set; }

        [Required]
        [MaxLength(255)]
        [I18NString(typeof(I18NBCard))]
        public required string Name { get; set; }

        public int Delay { get; set; }

        public short TimeoutBuff { get; set; }

        public byte TimeoutBuffChance { get; set; }

        public BuffType BuffType { get; set; }

        public CardKind Kind { get; set; }

        public short GroupId { get; set; }

        public DebuffFamily DebuffFamily { get; set; }

        // The weapon shell option that has a chance of putting this card on what the weapon hits.
        public WeaponShellOptionType? WeaponShellOption { get; set; }

        public CardTrigger Trigger { get; set; }

        // The last champion level a card with a champion level trigger is given at.
        public byte? LastChampionLevel { get; set; }

        // The monster a card that summons a hero calls up.
        public short? SummonedHeroVNum { get; set; }

        // The rune power this card is the effect of, and the level of the rune.
        public RuneType? RunePower { get; set; }

        public byte? RunePowerLevel { get; set; }

        public short MateExperienceBonus { get; set; }

        public short SpecialistExperienceBonus { get; set; }

        public virtual ICollection<BCard> BCards { get; set; }

        public virtual ICollection<StaticBuff> StaticBuff { get; set; }

        public virtual ICollection<QuestCardReward> QuestCardReward { get; set; }
    }
}
