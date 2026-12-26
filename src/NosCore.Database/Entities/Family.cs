//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Database.Entities.Base;
using NosCore.Packets.Enumerations;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NosCore.Database.Entities
{
    public class Family : IEntity
    {
        public Family()
        {
            FamilyCharacters = new HashSet<FamilyCharacter>();
            FamilyLogs = new HashSet<FamilyLog>();
            FamilyQuestProgresses = new HashSet<FamilyQuestProgress>();
            FamilyQuestContributions = new HashSet<FamilyQuestContribution>();
            Warehouses = new HashSet<Warehouse>();
        }

        public virtual ICollection<FamilyCharacter> FamilyCharacters { get; set; }

        public int FamilyExperience { get; set; }

        public GenderType FamilyHeadGender { get; set; }

        [Key]
        public long FamilyId { get; set; }

        public byte FamilyLevel { get; set; }

        public int MonthlyExperience { get; set; }

        public int MonthlyPvpPoints { get; set; }

        public int LastMonthExperience { get; set; }

        public int LastMonthPvpPoints { get; set; }

        public Instant RankingMonthAt { get; set; }

        /// <summary>When the month's winners were last named.</summary>
        public Instant RankingClosedAt { get; set; }

        /// <summary>Months in a row the family has come first for experience.</summary>
        public int ExperienceLeadMonths { get; set; }

        /// <summary>Months in a row the family has come first for PvP points on its side.</summary>
        public int PvpLeadMonths { get; set; }

        public FactionType FamilyFaction { get; set; }

        public virtual ICollection<FamilyLog> FamilyLogs { get; set; }

        public virtual ICollection<FamilyQuestProgress> FamilyQuestProgresses { get; set; }

        public virtual ICollection<FamilyQuestContribution> FamilyQuestContributions { get; set; }

        [MaxLength(255)]
        public string? FamilyMessage { get; set; }

        public FamilyAuthorityType ManagerAuthorityType { get; set; }

        public bool ManagerCanGetHistory { get; set; }

        public bool ManagerCanInvite { get; set; }

        public bool ManagerCanNotice { get; set; }

        public bool ManagerCanShout { get; set; }

        public byte MaxSize { get; set; }

        public FamilyAuthorityType MemberAuthorityType { get; set; }

        public bool MemberCanGetHistory { get; set; }

        [Required]
        [MaxLength(255)]
        public required string Name { get; set; }

        public byte WarehouseSize { get; set; }

        /// <summary>How many levels of the attack and defence power boost the family bought.</summary>
        public byte AttackAndDefenceBoost { get; set; }

        /// <summary>How many levels of the reduced teleportation and ship costs the family bought.</summary>
        public byte TeleportCostReduction { get; set; }

        /// <summary>How many levels of the improved food and snacks the family bought.</summary>
        public byte ImprovedFood { get; set; }

        /// <summary>How many levels of the improved potions the family bought.</summary>
        public byte ImprovedPotions { get; set; }

        public virtual ICollection<Warehouse> Warehouses { get; set; }
    }
}
