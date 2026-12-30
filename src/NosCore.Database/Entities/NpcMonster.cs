//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Battle;
using NosCore.Data.DataAttributes;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Database.Entities.Base;
using System.Collections.Generic;
using NosCore.Packets.Enumerations;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    [StaticMetaData(LoadedMessage = LogLanguageKey.NPCMONSTERS_LOADED)]
    public class NpcMonster : IStaticEntity
    {
        public NpcMonster()
        {
            Drop = new HashSet<Drop>();
            MapMonster = new HashSet<MapMonster>();
            MapNpc = new HashSet<MapNpc>();
            NpcMonsterSkill = new HashSet<NpcMonsterSkill>();
            Mate = new HashSet<Mate>();
            BCards = new HashSet<BCard>();
            MonsterType = MonsterType.Unknown;
        }

        public byte AmountRequired { get; set; }

        public byte AttackClass { get; set; }

        public bool CanWalk { get; set; }

        public bool CanCollect { get; set; }

        public bool CantDebuff { get; set; }

        public bool CanCatch { get; set; }

        public bool DisappearAfterSeconds { get; set; }

        public bool DisappearAfterHitting { get; set; }

        public bool HasMode { get; set; }

        public bool DisappearAfterSecondsMana { get; set; }

        public bool OnDefenseOnlyOnce { get; set; }

        public bool HasDash { get; set; }

        public bool RegenerateHpOverTime { get; set; }

        public bool CantBeMoved { get; set; }

        public bool LosesHpOverTime { get; set; }

        public bool CantTargetInfo { get; set; }

        public bool AlwaysActive { get; set; }

        public byte Limiter { get; set; }

        public short HpThreshold { get; set; }

        public short RangeThreshold { get; set; }

        public short CModeVNum { get; set; }

        public short CellMinRange { get; set; }

        // How many landed hits kill the monster, whatever they are worth; 0 when it takes the damage dealt.
        public int HitsToKill { get; set; }

        // The card a pet grants its owner while it is in the team, 0 for none.
        public short OwnerBlessingCardId { get; set; }

        public MonsterRole Role { get; set; }

        // The Act 4 side a monster fights for; it leaves that side's players alone. Neutral for almost all.
        public FactionType Faction { get; set; }

        public byte AttackUpgrade { get; set; }

        public byte BasicArea { get; set; }

        public short BasicCooldown { get; set; }

        public byte BasicRange { get; set; }

        // The effect a basic hit plays, not a skill vnum.
        public short BasicSkill { get; set; }

        public short CloseDefence { get; set; }

        public short Concentrate { get; set; }

        public short? CookingDialog { get; set; }

        public byte CriticalChance { get; set; }

        public short CriticalRate { get; set; }

        public short DamageMaximum { get; set; }

        public short DamageMinimum { get; set; }

        public short DarkResistance { get; set; }

        public short DefenceDodge { get; set; }

        public byte DefenceUpgrade { get; set; }

        public short DistanceDefence { get; set; }

        public short DistanceDefenceDodge { get; set; }

        public virtual ICollection<Drop> Drop { get; set; }

        public byte Element { get; set; }

        public short ElementRate { get; set; }

        public short FireResistance { get; set; }

        public byte HeroLevel { get; set; }

        public int HeroXp { get; set; }

        public bool IsHostile { get; set; }

        public int JobXp { get; set; }

        public byte Level { get; set; }

        public short LightResistance { get; set; }

        public short MagicDefence { get; set; }

        public virtual ICollection<MapMonster> MapMonster { get; set; }

        public virtual ICollection<MapNpc> MapNpc { get; set; }

        public virtual ICollection<Mate> Mate { get; set; }

        public int MaxHp { get; set; }

        public int MaxMp { get; set; }

        public int HpBonus { get; set; }

        public int MpBonus { get; set; }

        public short CloseDefenceBonus { get; set; }

        public short DistanceDefenceBonus { get; set; }

        public short MagicDefenceBonus { get; set; }

        public short DodgeBonus { get; set; }

        public short DamageMinimumBonus { get; set; }

        public short DamageMaximumBonus { get; set; }

        public short ConcentrateBonus { get; set; }

        public MonsterType MonsterType { get; set; }

        [Required]
        [MaxLength(255)]
        [I18NKey(typeof(I18NNpcMonster))]
        public required string Name { get; set; }

        public bool NoAggresiveIcon { get; set; }

        public short NoticeRange { get; set; }

        public virtual ICollection<NpcMonsterSkill> NpcMonsterSkill { get; set; }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short NpcMonsterVNum { get; set; }

        public byte Race { get; set; }

        public byte RaceType { get; set; }

        public int RespawnTime { get; set; }

        public byte Speed { get; set; }

        public short VNumRequired { get; set; }

        public short WaterResistance { get; set; }

        public int Xp { get; set; }

        public bool IsPercent { get; set; }

        public int TakeDamages { get; set; }

        public int GiveDamagePercentage { get; set; }

        public bool IsPercentileDmg { get; set; }

        public bool CanOnlyBeDmgedByJajamaruLastSkill { get; set; }

        public bool VisibleOnMinimapAsGreenDot { get; set; }

        public bool IsValhallaPartner { get; set; }

        /// <summary>Monsters sharing a non-zero group shout the same lines when they notice an enemy.</summary>
        public byte ChatterGroup { get; set; }

        public short EffectIdConstantly { get; set; }

        public short EffectIdOnDeath { get; set; }

        public int PetInfoVal1 { get; set; }

        public int PetInfoVal2 { get; set; }

        public int PetInfoVal3 { get; set; }

        public int PetInfoVal4 { get; set; }

        /// <summary>The star rating a pet of this kind starts with; 0 for one without a rating.</summary>
        public byte BaseStarRating { get; set; }

        public short IconId { get; set; }

        public int SpawnMobOrColor { get; set; }

        /// <summary>The quest whose holder, standing next to this monster, makes it call up waves of SpawnMobOrColor; null for any other monster.</summary>
        public short? SummonsForQuestId { get; set; }

        /// <summary>How many monsters each of those waves holds.</summary>
        public byte QuestWaveSize { get; set; }

        public short SpriteSize { get; set; }

        public byte CellSize { get; set; }

        public byte GroupAttack { get; set; }

        public byte BasicHitChance { get; set; }

        public byte DashSpeed { get; set; }

        public virtual ICollection<BCard> BCards { get; set; }
    }
}
