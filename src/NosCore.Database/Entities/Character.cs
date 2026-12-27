//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Character;
using NosCore.Database.Entities.Base;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using FactionType = NosCore.Packets.Enumerations.FactionType;

namespace NosCore.Database.Entities
{
    public class Character : IEntity
    {
        public Character()
        {
            CharacterSkill = new HashSet<CharacterSkill>();
            CharacterRelation1 = new HashSet<CharacterRelation>();
            CharacterRelation2 = new HashSet<CharacterRelation>();
            StaticBonus = new HashSet<StaticBonus>();
            Title = new HashSet<Title>();
            CompletedTimeSpace = new HashSet<CompletedTimeSpace>();
            CharacterFish = new HashSet<CharacterFish>();
            MallDelivery = new HashSet<MallDelivery>();
            TimeSpaceRecord = new HashSet<TimeSpaceRecord>();
            RaidHelp = new HashSet<RaidHelp>();
            RaidWin = new HashSet<RaidWin>();
            StaticBuff = new HashSet<StaticBuff>();
            BazaarItem = new HashSet<BazaarItem>();
            Inventory = new HashSet<InventoryItemInstance>();
            CharacterActParts = new HashSet<CharacterActPart>();
            QuicklistEntry = new HashSet<QuicklistEntry>();
            Respawn = new HashSet<Respawn>();
            Mail = new HashSet<Mail>();
            Mail1 = new HashSet<Mail>();
            Mate = new HashSet<Mate>();
            CharacterQuest = new HashSet<CharacterQuest>();
            Miniland = new HashSet<Miniland>();
            Warehouses = new HashSet<Warehouse>();
            FamilyCharacter = new HashSet<FamilyCharacter>();
        }

        public virtual Account Account { get; set; }

        public byte ServerId { get; set; }

        public long AccountId { get; set; }

        public int Act4Dead { get; set; }

        public int Act4Kill { get; set; }

        public int Act4Points { get; set; }

        // What was earned this month, whatever was spent or lost since: the contribution ranking counts it.
        public int MonthlyAct4Points { get; set; }

        public int LastMonthAct4Points { get; set; }

        public int ArenaWinner { get; set; }

        public Guid? CurrentScriptId { get; set; }
        public virtual Script? Script { get; set; }

        public Guid? RewardedScriptRunId { get; set; }

        public virtual ICollection<BazaarItem> BazaarItem { get; set; }

        public virtual ICollection<Miniland> Miniland { get; set; }

        public virtual ICollection<CharacterActPart> CharacterActParts { get; set; }

        [MaxLength(255)]
        public string? Biography { get; set; }

        public bool BuffBlocked { get; set; }

        [Key]
        public long CharacterId { get; set; }

        public virtual ICollection<CharacterRelation> CharacterRelation1 { get; set; }

        public virtual ICollection<CharacterRelation> CharacterRelation2 { get; set; }

        public virtual ICollection<CharacterSkill> CharacterSkill { get; set; }

        public CharacterClassType Class { get; set; }

        public short Compliment { get; set; }

        public short Dignity { get; set; }

        public int Elo { get; set; }

        public bool EmoticonsBlocked { get; set; }

        public bool ExchangeBlocked { get; set; }

        public bool ShouldRename { get; set; }

        public FactionType Faction { get; set; }

        public virtual ICollection<FamilyCharacter> FamilyCharacter { get; set; }

        public bool FamilyRequestBlocked { get; set; }

        public bool FriendRequestBlocked { get; set; }

        public GenderType Gender { get; set; }

        public long Gold { get; set; }

        public bool GroupRequestBlocked { get; set; }

        public HairColorType HairColor { get; set; }

        public HairStyleType HairStyle { get; set; }

        public bool HeroChatBlocked { get; set; }

        public byte HeroLevel { get; set; }

        public long HeroXp { get; set; }

        public int Hp { get; set; }

        public bool HpBlocked { get; set; }

        public virtual ICollection<InventoryItemInstance> Inventory { get; set; }

        public byte JobLevel { get; set; }

        public long JobLevelXp { get; set; }

        public byte Level { get; set; }

        public long LevelXp { get; set; }

        public virtual ICollection<Mail> Mail { get; set; }

        public virtual ICollection<Mail> Mail1 { get; set; }

        public virtual Map Map { get; set; }

        public short MapId { get; set; }

        public short MapX { get; set; }

        public short MapY { get; set; }

        public int MasterPoints { get; set; }

        public int MasterTicket { get; set; }

        public Instant MasterArenaResetAt { get; set; }

        public int TalentEntriesLeft { get; set; }

        public Instant TalentEntriesResetAt { get; set; }

        public Instant SpPointsRefilledAt { get; set; }

        public Instant Act4ResetAt { get; set; }

        public long MonthlyReputation { get; set; }

        public long LastMonthReputation { get; set; }

        public short LastMonthCompliment { get; set; }

        public Instant RankingMonthAt { get; set; }

        public int LandOfLifeMinutes { get; set; }

        public Instant LandOfLifeResetAt { get; set; }

        public virtual ICollection<CharacterQuest> CharacterQuest { get; set; }

        public virtual ICollection<CompletedTimeSpace> CompletedTimeSpace { get; set; }

        public virtual ICollection<CharacterFish> CharacterFish { get; set; }

        public virtual ICollection<MallDelivery> MallDelivery { get; set; }
        public virtual ICollection<TimeSpaceRecord> TimeSpaceRecord { get; set; }

        public virtual ICollection<RaidHelp> RaidHelp { get; set; }

        public virtual ICollection<RaidWin> RaidWin { get; set; }


        public virtual ICollection<Mate> Mate { get; set; }

        public byte MaxMateCount { get; set; }

        public byte MaxPartnerCount { get; set; }

        public bool MinilandInviteBlocked { get; set; }

        public bool MouseAimLock { get; set; }

        public bool PetAutoRelive { get; set; }

        public bool PartnerAutoRelive { get; set; }

        public bool GroupSharing { get; set; }

        public bool HatInvisible { get; set; }

        public bool LockInterface { get; set; }

        public bool ToggleCooldown { get; set; }

        public bool ToggleHp { get; set; }

        public int Mp { get; set; }

        [MaxLength(25)]
        public string? Prefix { get; set; }

        [Required]
        [MaxLength(255)]
        public required string Name { get; set; }

        public bool QuickGetUp { get; set; }

        public virtual ICollection<QuicklistEntry> QuicklistEntry { get; set; }

        public long RagePoint { get; set; }

        public long Reput { get; set; }

        public virtual ICollection<Respawn> Respawn { get; set; }

        public byte Slot { get; set; }

        public int Fullness { get; set; }

        public int SpAdditionPoint { get; set; }

        // A character created above job level 50 never receives the skill points of the levels it skipped.
        public int WithheldSkillPoints { get; set; }

        public int SpPoint { get; set; }

        public CharacterState State { get; set; }

        public Instant? DeletedAt { get; set; }

        public Instant? LastOnlineAt { get; set; }

        public virtual ICollection<StaticBonus> StaticBonus { get; set; }
        public virtual ICollection<Title> Title { get; set; }
        public virtual ICollection<StaticBuff> StaticBuff { get; set; }

        public int TalentLose { get; set; }

        public int TalentSurrender { get; set; }

        public int TalentWin { get; set; }

        public bool WhisperBlocked { get; set; }
        public virtual ICollection<Warehouse> Warehouses { get; set; }
    }
}
