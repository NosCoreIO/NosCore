//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Dto;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NosCore.Dao.Extensions;
using NosCore.Data.Enumerations.Character;
using NosCore.Database.Entities;
using Npgsql;
using System;
using System.Linq;

namespace NosCore.Database
{
    public class NosCoreContext : DbContext
    {
        public NosCoreContext(DbContextOptions options) : base(options)
        {
        }

        public virtual DbSet<Account>? Account { get; set; }

        public virtual DbSet<PlayerActionLog>? PlayerActionLog { get; set; }

        public virtual DbSet<Script>? Script { get; set; }

        public virtual DbSet<ScriptOffer>? ScriptOffer { get; set; }

        public virtual DbSet<ScriptRunReward>? ScriptRunReward { get; set; }

        public virtual DbSet<ChatterLine>? ChatterLine { get; set; }

        public virtual DbSet<BazaarItem>? BazaarItem { get; set; }

        public virtual DbSet<Card>? Card { get; set; }

        public virtual DbSet<Miniland>? Miniland { get; set; }

        public virtual DbSet<BCard>? BCard { get; set; }

        public virtual DbSet<EquipmentOption>? EquipmentOption { get; set; }

        public virtual DbSet<Character>? Character { get; set; }

        public virtual DbSet<CharacterQuest>? CharacterQuest { get; set; }

        public virtual DbSet<CharacterQuestObjective>? CharacterQuestObjective { get; set; }

        public virtual DbSet<CharacterRelation>? CharacterRelation { get; set; }

        public virtual DbSet<CompletedTimeSpace>? CompletedTimeSpace { get; set; }

        public virtual DbSet<MallDelivery>? MallDelivery { get; set; }
        public virtual DbSet<TimeSpaceRecord>? TimeSpaceRecord { get; set; }

        public virtual DbSet<RaidHelp>? RaidHelp { get; set; }

        public virtual DbSet<RaidWin>? RaidWin { get; set; }


        public virtual DbSet<CharacterSkill>? CharacterSkill { get; set; }

        public virtual DbSet<RollGeneratedItem>? RollGeneratedItem { get; set; }

        public virtual DbSet<Combo>? Combo { get; set; }

        public virtual DbSet<DignityLevel>? DignityLevel { get; set; }

        public virtual DbSet<Drop>? Drop { get; set; }

        public virtual DbSet<Family>? Family { get; set; }

        public virtual DbSet<FamilyCharacter>? FamilyCharacter { get; set; }

        public virtual DbSet<CharacterRanking>? CharacterRanking { get; set; }

        public virtual DbSet<CharacterRankingPlace>? CharacterRankingPlace { get; set; }

        public virtual DbSet<FamilyLog>? FamilyLog { get; set; }

        public virtual DbSet<FamilyQuest>? FamilyQuest { get; set; }

        public virtual DbSet<FamilyQuestProgress>? FamilyQuestProgress { get; set; }

        public virtual DbSet<FamilyQuestContribution>? FamilyQuestContribution { get; set; }

        public virtual DbSet<FamilyUpgrade>? FamilyUpgrade { get; set; }

        public virtual DbSet<FamilyWait>? FamilyWait { get; set; }

        public virtual DbSet<HandledReport>? HandledReport { get; set; }

        public virtual DbSet<FactionWarSide>? FactionWarSide { get; set; }

        public virtual DbSet<BaseCamp>? BaseCamp { get; set; }

        public virtual DbSet<Act4RaidWin>? Act4RaidWin { get; set; }

        public virtual DbSet<Fish>? Fish { get; set; }

        public virtual DbSet<FishingGround>? FishingGround { get; set; }

        public virtual DbSet<FishingSpot>? FishingSpot { get; set; }

        public virtual DbSet<FishingCatch>? FishingCatch { get; set; }

        public virtual DbSet<CharacterFish>? CharacterFish { get; set; }

        public virtual DbSet<MinigameReward>? MinigameReward { get; set; }

        public virtual DbSet<MinigameBox>? MinigameBox { get; set; }

        public virtual DbSet<MinigameScore>? MinigameScore { get; set; }

        public virtual DbSet<MountMapSpeed>? MountMapSpeed { get; set; }

        public virtual DbSet<HairStyleDye>? HairStyleDye { get; set; }

        public virtual DbSet<ItemSummon>? ItemSummon { get; set; }

        public virtual DbSet<SkillSummon>? SkillSummon { get; set; }

        public virtual DbSet<SpecialistGauge>? SpecialistGauge { get; set; }

        public virtual DbSet<SpecialistGaugeTier>? SpecialistGaugeTier { get; set; }

        public virtual DbSet<TrainedSpecialist>? TrainedSpecialist { get; set; }

        public virtual DbSet<CostumeMorph>? CostumeMorph { get; set; }
        public virtual DbSet<ItemTargetMonster>? ItemTargetMonster { get; set; }

        public virtual DbSet<TeamBlessing>? TeamBlessing { get; set; }

        public virtual DbSet<TeamBlessingMember>? TeamBlessingMember { get; set; }
        public virtual DbSet<MapSpot>? MapSpot { get; set; }

        public virtual DbSet<ServicePrice>? ServicePrice { get; set; }

        public virtual DbSet<EquipmentSet>? EquipmentSet { get; set; }

        public virtual DbSet<EquipmentSetPiece>? EquipmentSetPiece { get; set; }

        public virtual DbSet<ShopTypeService>? ShopTypeService { get; set; }

        public virtual DbSet<NpcExchange>? NpcExchange { get; set; }

        public virtual DbSet<NpcExchangeMaterial>? NpcExchangeMaterial { get; set; }

        public virtual DbSet<UpgradeCost>? UpgradeCost { get; set; }

        public virtual DbSet<UpgradeCostMaterial>? UpgradeCostMaterial { get; set; }

        public virtual DbSet<InstantCombatDrop>? InstantCombatDrop { get; set; }

        public virtual DbSet<InstantCombatMonster>? InstantCombatMonster { get; set; }

        public virtual DbSet<InstantCombatPrizeRequirement>? InstantCombatPrizeRequirement { get; set; }

        public virtual DbSet<Item>? Item { get; set; }

        public virtual DbSet<ItemInstance>? ItemInstance { get; set; }

        public virtual DbSet<Mail>? Mail { get; set; }

        public virtual DbSet<Map>? Map { get; set; }

        public virtual DbSet<MapMonster>? MapMonster { get; set; }

        public virtual DbSet<MapNpc>? MapNpc { get; set; }

        public virtual DbSet<MapType>? MapType { get; set; }

        public virtual DbSet<MapTypeMap>? MapTypeMap { get; set; }

        public virtual DbSet<Mate>? Mate { get; set; }

        public virtual DbSet<MinilandObject>? MinilandObject { get; set; }

        public virtual DbSet<NpcMonster>? NpcMonster { get; set; }

        public virtual DbSet<NpcMonsterSkill>? NpcMonsterSkill { get; set; }

        public virtual DbSet<PenaltyLog>? PenaltyLog { get; set; }

        public virtual DbSet<CharacterActPart>? CharacterActPart { get; set; }

        public virtual DbSet<ActPart>? ActPart { get; set; }

        public virtual DbSet<Act>? Act { get; set; }

        public virtual DbSet<Portal>? Portal { get; set; }

        public virtual DbSet<Quest>? Quest { get; set; }

        public virtual DbSet<QuestReward>? QuestReward { get; set; }

        public virtual DbSet<QuestCardReward>? QuestCardReward { get; set; }

        public virtual DbSet<QuicklistEntry>? QuicklistEntry { get; set; }

        public virtual DbSet<Recipe>? Recipe { get; set; }

        public virtual DbSet<RecipeItem>? RecipeItem { get; set; }

        public virtual DbSet<ReputationLevel>? ReputationLevel { get; set; }

        public virtual DbSet<Respawn>? Respawn { get; set; }

        public virtual DbSet<RespawnMapType>? RespawnMapType { get; set; }

        public virtual DbSet<ScriptedInstance>? ScriptedInstance { get; set; }

        public virtual DbSet<Shop>? Shop { get; set; }

        public virtual DbSet<ShopItem>? ShopItem { get; set; }

        public virtual DbSet<ShopSkill>? ShopSkill { get; set; }

        public virtual DbSet<Skill>? Skill { get; set; }

        public virtual DbSet<StaticBonus>? StaticBonus { get; set; }

        public virtual DbSet<Teleporter>? Teleporter { get; set; }

        public virtual DbSet<StaticBuff>? StaticBuff { get; set; }

        public virtual DbSet<I18NActDesc>? I18NActDesc { get; set; }

        public virtual DbSet<I18NBCard>? I18NbCard { get; set; }

        public virtual DbSet<I18NCard>? I18NCard { get; set; }

        public virtual DbSet<I18NItem>? I18NItem { get; set; }

        public virtual DbSet<I18NMapIdData>? I18NMapIdData { get; set; }

        public virtual DbSet<I18NMapPointData>? I18NMapPointData { get; set; }

        public virtual DbSet<I18NNpcMonster>? I18NNpcMonster { get; set; }

        public virtual DbSet<I18NNpcMonsterTalk>? I18NNpcMonsterTalk { get; set; }

        public virtual DbSet<I18NQuest>? I18NQuest { get; set; }

        public virtual DbSet<I18NSkill>? I18NSkill { get; set; }

        public virtual DbSet<NpcTalk>? NpcTalk { get; set; }

        public virtual DbSet<NpcTalkButton>? NpcTalkButton { get; set; }

        private const int MaxEnumLabelLength = 63;

        static void HasPostgresEnum(ModelBuilder modelBuilder, Type type)
        {
#pragma warning disable CS0618
            var translator = NpgsqlConnection.GlobalTypeMapper.DefaultNameTranslator;
#pragma warning restore CS0618
            var labels = Enum.GetNames(type).Select(x => translator.TranslateMemberName(x)).ToArray();
            // Postgres refuses labels over 63 bytes, and the columns hold the number, not the label.
            if (labels.Any(l => l.Length > MaxEnumLabelLength))
            {
                return;
            }

            modelBuilder.HasPostgresEnum(translator.TranslateTypeName(type.Name), labels);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            typeof(NosCoreContext).Assembly
                .GetTypes()
                .SelectMany(t => t.GetProperties())
                .Where(t => t.PropertyType.IsEnum && t.PropertyType.IsPublic)
                .Select(t => t.PropertyType)
                .Distinct()
                .ToList().ForEach(t => HasPostgresEnum(modelBuilder, t));


            // remove automatic pluralization
            modelBuilder.RemovePluralizingTableNameConvention();

            // One column on the item, so the runes follow it through a trade, a parcel or the warehouse.
            modelBuilder.Entity<WearableInstance>().Property(w => w.Runes)
                .HasColumnType("jsonb")
                .HasConversion(
                    runes => JsonSerializer.Serialize(runes, JsonSerializerOptions.Default),
                    json => JsonSerializer.Deserialize<List<CarvedRune>>(json, JsonSerializerOptions.Default),
                    new ValueComparer<List<CarvedRune>>(
                        (left, right) => (left ?? new()).SequenceEqual(right ?? new()),
                        runes => runes.Aggregate(0, (hash, rune) => HashCode.Combine(hash, rune)),
                        runes => runes.ToList()));

            // build TPH tables for inheritance
            modelBuilder.Entity<ItemInstance>()
                .HasDiscriminator<string>("Discriminator")
                .HasValue<WearableInstance>("WearableInstance")
                .HasValue<SpecialistInstance>("SpecialistInstance")
                .HasValue<UsableInstance>("UsableInstance")
                .HasValue<BoxInstance>("BoxInstance");

            modelBuilder.Entity<InventoryItemInstance>()
                .HasIndex(e => new { e.CharacterId, e.Slot, e.Type })
                .IsUnique();

            modelBuilder.Entity<MapTypeMap>()
                .HasIndex(e => new { e.MapId, e.MapTypeId })
                .IsUnique();

            modelBuilder.Entity<Account>()
                .HasIndex(e => new { e.Name })
                .IsUnique();

            modelBuilder.Entity<PlayerActionLog>()
                .HasIndex(e => new { e.CharacterId, e.Time });

            modelBuilder.Entity<PlayerActionLog>()
                .HasIndex(e => e.Time);

            modelBuilder.Entity<PlayerActionLog>()
                .HasIndex(e => e.ItemInstanceId);

            modelBuilder.Entity<PlayerActionLog>()
                .HasIndex(e => e.OtherCharacterId);

            modelBuilder.Entity<FamilyLog>()
                .HasIndex(e => new { e.FamilyId, e.Timestamp });

            // The mail no channel has shown yet, which the master looks for every minute.
            modelBuilder.Entity<Mail>()
                .HasIndex(e => e.Date)
                .HasFilter($"\"{nameof(Entities.Mail.BoxNumber)}\" IS NULL");

            modelBuilder.Entity<Script>()
                .HasIndex(e => new { e.ScriptId, e.ScriptStepId })
                .IsUnique();

            modelBuilder.Entity<QuestObjective>()
                .HasIndex(e => new { e.QuestId, e.FirstData, e.SecondData, e.ThirdData, e.FourthData })
                .IsUnique()
                .AreNullsDistinct(false);

            modelBuilder.Entity<QuestQuestReward>()
                .HasIndex(e => new { e.QuestId, e.QuestRewardId })
                .IsUnique();

            modelBuilder.Entity<QuestCardReward>()
                .HasIndex(e => new { e.QuestId, e.CardId })
                .IsUnique();

            modelBuilder.Entity<I18NActDesc>()
                .HasIndex(e => new { e.Key, e.RegionType })
                .IsUnique();

            modelBuilder.Entity<I18NBCard>()
                .HasIndex(e => new { e.Key, e.RegionType })
                .IsUnique();

            modelBuilder.Entity<I18NCard>()
                .HasIndex(e => new { e.Key, e.RegionType })
                .IsUnique();

            modelBuilder.Entity<I18NItem>()
                .HasIndex(e => new { e.Key, e.RegionType })
                .IsUnique();

            modelBuilder.Entity<I18NMapIdData>()
                .HasIndex(e => new { e.Key, e.RegionType })
                .IsUnique();

            modelBuilder.Entity<I18NMapPointData>()
                .HasIndex(e => new { e.Key, e.RegionType })
                .IsUnique();

            modelBuilder.Entity<I18NNpcMonster>()
                .HasIndex(e => new { e.Key, e.RegionType })
                .IsUnique();

            modelBuilder.Entity<I18NNpcMonsterTalk>()
                .HasIndex(e => new { e.Key, e.RegionType })
                .IsUnique();

            modelBuilder.Entity<I18NQuest>()
                .HasIndex(e => new { e.Key, e.RegionType })
                .IsUnique();

            modelBuilder.Entity<I18NSkill>()
                .HasIndex(e => new { e.Key, e.RegionType })
                .IsUnique();

            modelBuilder.Entity<Title>()
                .HasIndex(e => new { e.CharacterId, e.TitleType })
                .IsUnique();

            modelBuilder.Entity<CompletedTimeSpace>()
                .HasIndex(e => new { e.CharacterId, e.TimeSpaceId })
                .IsUnique();

            modelBuilder.Entity<CharacterFish>()
                .HasIndex(e => new { e.CharacterId, e.FishItemVNum })
                .IsUnique();

            modelBuilder.Entity<FishingSpot>()
                .HasIndex(e => new { e.MapId, e.MapX, e.MapY })
                .IsUnique();

            modelBuilder.Entity<TimeSpaceRecord>()
                .HasIndex(e => e.TimeSpaceId)
                .IsUnique();

            modelBuilder.Entity<RaidHelp>()
                .HasIndex(e => new { e.CharacterId, e.RaidId })
                .IsUnique();

            modelBuilder.Entity<RaidWin>()
                .HasIndex(e => new { e.CharacterId, e.RaidId })
                .IsUnique();

            modelBuilder.Entity<Map>()
                .HasMany(e => e.MapTypeMap)
                .WithOne(e => e.Map)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MapType>()
                .HasMany(e => e.MapTypeMap)
                .WithOne(e => e.MapType)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Account>()
                .Property(e => e.Password)
                .IsUnicode(false);

            modelBuilder.Entity<Account>()
                .HasMany(e => e.Character)
                .WithOne(e => e.Account)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Account>()
                .HasMany(e => e.PenaltyLog)
                .WithOne(e => e.Account)
                .HasForeignKey(e => e.AccountId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .Property(e => e.Name)
                .IsUnicode(false);

            // Deleted characters keep their name and slot, so only the active ones must be unique.
            var activeCharacter = $"\"{nameof(Entities.Character.State)}\" = {(byte)CharacterState.Active}";
            modelBuilder.Entity<Character>()
                .HasIndex(e => new { e.ServerId, e.Name })
                .IsUnique()
                .HasFilter(activeCharacter);

            modelBuilder.Entity<Character>()
                .HasIndex(e => new { e.AccountId, e.ServerId, e.Slot })
                .IsUnique()
                .HasFilter(activeCharacter);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.Inventory)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.Mate)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.CharacterQuest)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);


            modelBuilder.Entity<Character>()
                .HasMany(e => e.CharacterSkill)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.StaticBonus)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<NpcTalk>()
                .HasMany(e => e.MapNpc)
                .WithOne(e => e.NpcTalk)
                .HasForeignKey(e => e.Dialog)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<NpcTalk>()
                .HasMany(e => e.NpcTalkButton)
                .WithOne(e => e.NpcTalk)
                .HasForeignKey(e => e.DialogId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.Title)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.RaidHelp)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.RaidWin)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.CompletedTimeSpace)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.CharacterFish)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.MallDelivery)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.TimeSpaceRecord)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.CharacterRelation1)
                .WithOne(e => e.Character1)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.CharacterRelation2)
                .WithOne(e => e.Character2)
                .HasForeignKey(e => e.RelatedCharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasOne(e => e.Script)
                .WithMany(e => e.Characters)
                .HasForeignKey(e => e.CurrentScriptId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.StaticBuff)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Card>()
                .HasMany(e => e.StaticBuff)
                .WithOne(e => e.Card)
                .HasForeignKey(e => e.CardId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.QuicklistEntry)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.Respawn)
                .WithOne(e => e.Character)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.Mail)
                .WithOne(e => e.Sender)
                .IsRequired(false)
                .HasForeignKey(e => e.SenderId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Miniland>()
                .HasOne(e => e.Owner)
                .WithMany(e => e.Miniland)
                .HasForeignKey(e => e.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.Mail1)
                .WithOne(e => e.Receiver)
                .HasForeignKey(e => e.ReceiverId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Family>()
                .HasMany(e => e.FamilyLogs)
                .WithOne(e => e.Family)
                .HasForeignKey(e => e.FamilyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Family>()
                .HasMany(e => e.FamilyQuestProgresses)
                .WithOne(e => e.Family)
                .HasForeignKey(e => e.FamilyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FamilyQuestProgress>()
                .HasIndex(e => new { e.FamilyId, e.QuestId })
                .IsUnique();

            modelBuilder.Entity<Family>()
                .HasMany(e => e.FamilyQuestContributions)
                .WithOne(e => e.Family)
                .HasForeignKey(e => e.FamilyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FamilyQuestContribution>()
                .HasIndex(e => new { e.FamilyId, e.QuestId, e.CharacterId })
                .IsUnique();

            modelBuilder.Entity<FamilyCharacter>()
                .HasOne(e => e.Character)
                .WithMany(e => e.FamilyCharacter)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Account>()
                .Property(e => e.PlaySessionId)
                .IsConcurrencyToken();

            modelBuilder.Entity<BazaarItem>()
                .Property(e => e.Revision)
                .IsConcurrencyToken();

            modelBuilder.Entity<BazaarItem>()
                .HasOne(e => e.Seller)
                .WithMany(e => e.BazaarItem)
                .HasForeignKey(e => e.SellerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BazaarItem>()
                .HasOne(e => e.ItemInstance)
                .WithMany(e => e.BazaarItem)
                .HasForeignKey(e => e.ItemInstanceId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<InventoryItemInstance>()
                .HasOne(e => e.ItemInstance)
                .WithMany(e => e.InventoryItemInstance)
                .HasForeignKey(e => e.ItemInstanceId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Mail>()
                .HasOne(e => e.ItemInstance)
                .WithMany(e => e.Mail)
                .HasForeignKey(e => e.ItemInstanceId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MinilandObject>()
                .HasOne(e => e.InventoryItemInstance)
                .WithMany(e => e.MinilandObject)
                .HasForeignKey(e => e.InventoryItemInstanceId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FamilyCharacter>()
                .HasOne(e => e.Family)
                .WithMany(e => e.FamilyCharacters)
                .HasForeignKey(e => e.FamilyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Item>()
                .HasMany(e => e.Drop)
                .WithOne(e => e.Item)
                .HasForeignKey(e => e.VNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Item>()
                .HasMany(e => e.Recipe)
                .WithOne(e => e.Item)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Item>()
                .HasMany(e => e.ScrollRecipe)
                .WithOne(e => e.Scroll)
                .HasForeignKey(e => e.ScrollVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Item>()
                .HasMany(e => e.RecipeItem)
                .WithOne(e => e.Item)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Item>()
                .HasMany(e => e.NpcExchange)
                .WithOne(e => e.Item)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Item>()
                .HasMany(e => e.NpcExchangeMaterial)
                .WithOne(e => e.Item)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<NpcExchange>()
                .HasMany(e => e.NpcExchangeMaterial)
                .WithOne(e => e.NpcExchange)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Item>()
                .HasMany(e => e.UpgradeCostMaterial)
                .WithOne(e => e.Item)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UpgradeCost>()
                .HasMany(e => e.UpgradeCostMaterial)
                .WithOne(e => e.UpgradeCost)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Item>()
                .HasMany(e => e.ItemInstances)
                .WithOne(e => e.Item)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Item>()
                .HasMany(e => e.ShopItem)
                .WithOne(e => e.Item)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Fish>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FishingGround>()
                .HasOne(e => e.Title)
                .WithMany()
                .HasForeignKey(e => e.TitleVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FishingSpot>()
                .HasOne(e => e.FishingGround)
                .WithMany(e => e.FishingSpots)
                .HasForeignKey(e => e.FishingGroundId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FishingSpot>()
                .HasOne(e => e.Map)
                .WithMany()
                .HasForeignKey(e => e.MapId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FishingCatch>()
                .HasOne(e => e.FishingGround)
                .WithMany(e => e.FishingCatches)
                .HasForeignKey(e => e.FishingGroundId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FishingCatch>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CharacterFish>()
                .HasOne(e => e.Fish)
                .WithMany()
                .HasForeignKey(e => e.FishItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MinigameReward>()
                .HasOne(e => e.Minigame)
                .WithMany()
                .HasForeignKey(e => e.MinigameVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MinigameBox>()
                .HasOne(e => e.Minigame)
                .WithMany()
                .HasForeignKey(e => e.MinigameVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MinigameReward>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BCard>()
                .HasOne(e => e.EquipmentSet)
                .WithMany(e => e.BCards)
                .HasForeignKey(e => e.EquipmentSetId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EquipmentSetPiece>()
                .HasOne(e => e.EquipmentSet)
                .WithMany(e => e.Pieces)
                .HasForeignKey(e => e.EquipmentSetId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EquipmentSetPiece>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MountMapSpeed>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<HairStyleDye>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ItemSummon>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ItemSummon>()
                .HasOne(e => e.NpcMonster)
                .WithMany()
                .HasForeignKey(e => e.NpcMonsterVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SkillSummon>()
                .HasOne(e => e.Skill)
                .WithMany()
                .HasForeignKey(e => e.SkillVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SkillSummon>()
                .HasOne(e => e.NpcMonster)
                .WithMany()
                .HasForeignKey(e => e.NpcMonsterVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SpecialistGauge>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SpecialistGaugeTier>()
                .HasOne(e => e.SpecialistGauge)
                .WithMany(e => e.Tiers)
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SpecialistGaugeTier>()
                .HasOne(e => e.Card)
                .WithMany()
                .HasForeignKey(e => e.CardId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TrainedSpecialist>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CostumeMorph>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MapSpot>()
                .HasOne(e => e.Map)
                .WithMany()
                .HasForeignKey(e => e.MapId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ItemTargetMonster>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TeamBlessing>()
                .HasOne(e => e.Card)
                .WithMany()
                .HasForeignKey(e => e.CardId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TeamBlessingMember>()
                .HasOne(e => e.TeamBlessing)
                .WithMany(e => e.TeamBlessingMember)
                .HasForeignKey(e => e.TeamBlessingId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TeamBlessingMember>()
                .HasOne(e => e.NpcMonster)
                .WithMany()
                .HasForeignKey(e => e.NpcMonsterVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ItemTargetMonster>()
                .HasOne(e => e.NpcMonster)
                .WithMany()
                .HasForeignKey(e => e.NpcMonsterVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CharacterRankingPlace>()
                .HasOne(e => e.CharacterRanking)
                .WithMany(e => e.Places)
                .HasForeignKey(e => e.CharacterRankingId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FamilyWait>()
                .HasOne(e => e.Character)
                .WithOne()
                .HasForeignKey<FamilyWait>(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<FamilyUpgrade>()
                .HasOne(e => e.Item)
                .WithOne()
                .HasForeignKey<FamilyUpgrade>(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Mail>()
                .HasOne(e => e.ItemInstance)
                .WithMany(e => e.Mail)
                .HasForeignKey(e => e.ItemInstanceId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RollGeneratedItem>()
                .HasOne(e => e.OriginalItem)
                .WithMany(e => e.RollGeneratedItem)
                .HasForeignKey(e => e.OriginalItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RollGeneratedItem>()
                .HasOne(e => e.ItemGenerated)
                .WithMany(e => e.RollGeneratedItem2)
                .HasForeignKey(e => e.ItemGeneratedVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Map>()
                .HasMany(e => e.Character)
                .WithOne(e => e.Map)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Map>()
                .HasMany(e => e.MapMonster)
                .WithOne(e => e.Map)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Respawn>()
                .HasOne(e => e.Map)
                .WithMany(e => e.Respawn)
                .HasForeignKey(e => e.MapId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Respawn>()
                .HasOne(e => e.RespawnMapType)
                .WithMany(e => e.Respawn)
                .HasForeignKey(e => e.RespawnMapTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RespawnMapType>()
                .HasOne(e => e.Map)
                .WithMany(e => e.RespawnMapType)
                .HasForeignKey(e => e.MapId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MapType>()
                .HasOne(e => e.RespawnMapType)
                .WithMany(e => e.MapTypes)
                .HasForeignKey(e => e.RespawnMapTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MapType>()
                .HasOne(e => e.ReturnMapType)
                .WithMany(e => e.MapTypes1)
                .HasForeignKey(e => e.ReturnMapTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Map>()
                .HasMany(e => e.MapNpc)
                .WithOne(e => e.Map)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Map>()
                .HasMany(e => e.Portal)
                .WithOne(e => e.Map)
                .HasForeignKey(e => e.DestinationMapId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Map>()
                .HasMany(e => e.Portal1)
                .WithOne(e => e.Map1)
                .HasForeignKey(e => e.SourceMapId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Map>()
                .HasMany(e => e.ScriptedInstance)
                .WithOne(e => e.Map)
                .HasForeignKey(e => e.MapId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Map>()
                .HasMany(e => e.Teleporter)
                .WithOne(e => e.Map)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BCard>()
                .HasOne(e => e.Skill)
                .WithMany(e => e.BCards)
                .HasForeignKey(e => e.SkillVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BCard>()
                .HasOne(e => e.NpcMonster)
                .WithMany(e => e.BCards)
                .HasForeignKey(e => e.NpcMonsterVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BCard>()
                .HasOne(e => e.Card)
                .WithMany(e => e.BCards)
                .HasForeignKey(e => e.CardId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Quest>()
                .HasMany(e => e.QuestObjective)
                .WithOne(e => e.Quest)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<QuestObjective>()
                .HasOne(e => e.Quest)
                .WithMany(e => e.QuestObjective)
                .HasForeignKey(e => e.QuestId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BCard>()
                .HasOne(e => e.Item)
                .WithMany(e => e.BCards)
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MapTypeMap>()
                .HasOne(e => e.Map)
                .WithMany(e => e.MapTypeMap)
                .HasForeignKey(e => e.MapId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MapTypeMap>()
                .HasOne(e => e.MapType)
                .WithMany(e => e.MapTypeMap)
                .HasForeignKey(e => e.MapTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Map>()
                .HasMany(e => e.Drops)
                .WithOne(e => e.Map)
                .HasForeignKey(e => e.MapId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MapType>()
                .HasMany(e => e.Drops)
                .WithOne(e => e.MapType)
                .HasForeignKey(e => e.MapTypeId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MapNpc>()
                .HasMany(e => e.Recipe)
                .WithOne(e => e.MapNpc)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MapNpc>()
                .HasMany(e => e.Shop)
                .WithOne(e => e.MapNpc)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MapNpc>()
                .HasMany(e => e.Teleporter)
                .WithOne(e => e.MapNpc)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<NpcMonster>()
                .HasMany(e => e.Drop)
                .WithOne(e => e.NpcMonster)
                .HasForeignKey(e => e.MonsterVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<NpcMonster>()
                .HasMany(e => e.Mate)
                .WithOne(e => e.NpcMonster)
                .HasForeignKey(e => e.VNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Quest>()
                .HasMany(e => e.CharacterQuest)
                .WithOne(e => e.Quest)
                .HasForeignKey(e => e.QuestId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CharacterQuest>()
                .HasMany(e => e.CharacterQuestObjective)
                .WithOne(e => e.CharacterQuest)
                .HasForeignKey(e => e.CharacterQuestId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CharacterQuestObjective>()
                .HasOne(e => e.QuestObjective)
                .WithMany(e => e.CharacterQuestObjective)
                .HasForeignKey(e => e.QuestObjectiveId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CharacterQuestObjective>()
                .HasIndex(e => new { e.CharacterQuestId, e.QuestObjectiveId })
                .IsUnique();

            modelBuilder.Entity<QuestQuestReward>()
                .HasOne(e => e.Quest)
                .WithMany(e => e.QuestQuestReward)
                .HasForeignKey(e => e.QuestId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<QuestQuestReward>()
                .HasOne(e => e.QuestReward)
                .WithMany(e => e.QuestQuestReward)
                .HasForeignKey(e => e.QuestRewardId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ScriptRunReward>()
                .HasOne(e => e.Script)
                .WithMany()
                .HasForeignKey(e => e.ScriptId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ScriptRunReward>()
                .HasOne(e => e.Skill)
                .WithMany()
                .HasForeignKey(e => e.SkillVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ScriptRunReward>()
                .HasOne(e => e.Item)
                .WithMany()
                .HasForeignKey(e => e.ItemVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<QuestCardReward>()
                .HasOne(e => e.Quest)
                .WithMany(e => e.QuestCardReward)
                .HasForeignKey(e => e.QuestId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<QuestCardReward>()
                .HasOne(e => e.Card)
                .WithMany(e => e.QuestCardReward)
                .HasForeignKey(e => e.CardId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<NpcMonster>()
                .HasMany(e => e.MapMonster)
                .WithOne(e => e.NpcMonster)
                .HasForeignKey(e => e.VNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<NpcMonster>()
                .HasMany(e => e.MapNpc)
                .WithOne(e => e.NpcMonster)
                .HasForeignKey(e => e.VNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<NpcMonster>()
                .HasMany(e => e.NpcMonsterSkill)
                .WithOne(e => e.NpcMonster)
                .HasForeignKey(e => e.NpcMonsterVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Recipe>()
                .HasMany(e => e.RecipeItem)
                .WithOne(e => e.Recipe)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Shop>()
                .HasMany(e => e.ShopItem)
                .WithOne(e => e.Shop)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Shop>()
                .HasMany(e => e.ShopSkill)
                .WithOne(e => e.Shop)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Skill>()
                .HasMany(e => e.CharacterSkill)
                .WithOne(e => e.Skill)
                .HasForeignKey(e => e.SkillVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Skill>()
                .HasMany(e => e.Combo)
                .WithOne(e => e.Skill)
                .HasForeignKey(e => e.SkillVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Skill>()
                .HasMany(e => e.NpcMonsterSkill)
                .WithOne(e => e.Skill)
                .HasForeignKey(e => e.SkillVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Skill>()
                .HasMany(e => e.ShopSkill)
                .WithOne(e => e.Skill)
                .HasForeignKey(e => e.SkillVNum)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Character>()
                .HasMany(e => e.Warehouses)
                .WithOne(e => e.Character)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Account>()
                .HasMany(e => e.Warehouses)
                .WithOne(e => e.Account)
                .HasForeignKey(e => e.AccountId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Family>()
                .HasMany(e => e.Warehouses)
                .WithOne(e => e.Family)
                .HasForeignKey(e => e.FamilyId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<WarehouseItem>()
                .HasOne(e => e.Warehouse)
                .WithMany(e => e.WarehouseItems)
                .HasForeignKey(e => e.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<WarehouseItem>()
                .HasIndex(e => new { e.WarehouseId, e.Slot })
                .IsUnique();

            modelBuilder.Entity<Warehouse>()
                .HasIndex(e => new { e.CharacterId, e.Type })
                .IsUnique();

            modelBuilder.Entity<Warehouse>()
                .HasIndex(e => new { e.FamilyId, e.Type })
                .IsUnique();

            modelBuilder.Entity<Warehouse>()
                .HasIndex(e => new { e.AccountId, e.ServerId, e.Type })
                .IsUnique();

            // PostgreSQL's own row version: an update of a row changed since it was read is refused.
            modelBuilder.Entity<ItemInstance>()
                .Property<uint>("xmin")
                .IsRowVersion();

            modelBuilder.Entity<ActPart>()
                .HasOne(e => e.Act)
                .WithMany(e => e.ActParts)
                .HasForeignKey(e => e.ActId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CharacterActPart>()
                .HasOne(e => e.Character)
                .WithMany(e => e.CharacterActParts)
                .HasForeignKey(e => e.CharacterId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CharacterActPart>()
                .HasOne(e => e.ActPart)
                .WithMany(e => e.CharacterActParts)
                .HasForeignKey(e => e.ActPartId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<WarehouseItem>()
                .HasOne(e => e.ItemInstance)
                .WithMany(e => e.WarehouseItems)
                .HasForeignKey(e => e.ItemInstanceId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
