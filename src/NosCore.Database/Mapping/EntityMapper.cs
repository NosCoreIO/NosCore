//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Database.Entities;
using Riok.Mapperly.Abstractions;

namespace NosCore.Database.Mapping;

// One mapper per DAO pair. A pair PersistenceModule discovers without a method here fails
// EntityMapperTests; a column the DTO lacks fails the build.
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public sealed partial class EntityMapper :
    IDaoMapper<Account, AccountDto>,
    IDaoMapper<Act, ActDto>,
    IDaoMapper<ActPart, ActPartDto>,
    IDaoMapper<AuditLog, AuditLogDto>,
    IDaoMapper<BazaarItem, BazaarItemDto>,
    IDaoMapper<BazaarOperation, BazaarOperationDto>,
    IDaoMapper<BCard, BCardDto>,
    IDaoMapper<Card, CardDto>,
    IDaoMapper<Character, CharacterDto>,
    IDaoMapper<CharacterActPart, CharacterActPartDto>,
    IDaoMapper<CharacterQuest, CharacterQuestDto>,
    IDaoMapper<CharacterQuestObjective, CharacterQuestObjectiveDto>,
    IDaoMapper<CharacterRelation, CharacterRelationDto>,
    IDaoMapper<CharacterSkill, CharacterSkillDto>,
    IDaoMapper<ChatterLine, ChatterLineDto>,
    IDaoMapper<Combo, ComboDto>,
    IDaoMapper<CompletedTimeSpace, CompletedTimeSpaceDto>,
    IDaoMapper<CostumeMorph, CostumeMorphDto>,
    IDaoMapper<DignityLevel, DignityLevelDto>,
    IDaoMapper<Drop, DropDto>,
    IDaoMapper<EquipmentOption, EquipmentOptionDto>,
    IDaoMapper<Family, FamilyDto>,
    IDaoMapper<FamilyCharacter, FamilyCharacterDto>,
    IDaoMapper<FamilyLog, FamilyLogDto>,
    IDaoMapper<FamilyQuest, FamilyQuestDto>,
    IDaoMapper<FamilyQuestContribution, FamilyQuestContributionDto>,
    IDaoMapper<FamilyQuestProgress, FamilyQuestProgressDto>,
    IDaoMapper<FamilyUpgrade, FamilyUpgradeDto>,
    IDaoMapper<HairStyleDye, HairStyleDyeDto>,
    IDaoMapper<I18NActDesc, I18NActDescDto>,
    IDaoMapper<I18NBCard, I18NBCardDto>,
    IDaoMapper<I18NCard, I18NCardDto>,
    IDaoMapper<I18NItem, I18NItemDto>,
    IDaoMapper<I18NMapIdData, I18NMapIdDataDto>,
    IDaoMapper<I18NMapPointData, I18NMapPointDataDto>,
    IDaoMapper<I18NNpcMonster, I18NNpcMonsterDto>,
    IDaoMapper<I18NNpcMonsterTalk, I18NNpcMonsterTalkDto>,
    IDaoMapper<I18NQuest, I18NQuestDto>,
    IDaoMapper<I18NSkill, I18NSkillDto>,
    IDaoMapper<InstantCombatDrop, InstantCombatDropDto>,
    IDaoMapper<InstantCombatMonster, InstantCombatMonsterDto>,
    IDaoMapper<InventoryItemInstance, InventoryItemInstanceDto>,
    IDaoMapper<Item, ItemDto>,
    IDaoMapper<ItemSummon, ItemSummonDto>,
    IDaoMapper<ItemTargetMonster, ItemTargetMonsterDto>,
    IDaoMapper<Mail, MailDto>,
    IDaoMapper<MallDelivery, MallDeliveryDto>,
    IDaoMapper<Map, MapDto>,
    IDaoMapper<MapMonster, MapMonsterDto>,
    IDaoMapper<MapNpc, MapNpcDto>,
    IDaoMapper<MapSpot, MapSpotDto>,
    IDaoMapper<MapType, MapTypeDto>,
    IDaoMapper<MapTypeMap, MapTypeMapDto>,
    IDaoMapper<Mate, MateDto>,
    IDaoMapper<MinigameReward, MinigameRewardDto>,
    IDaoMapper<MinigameScore, MinigameScoreDto>,
    IDaoMapper<Miniland, MinilandDto>,
    IDaoMapper<MinilandObject, MinilandObjectDto>,
    IDaoMapper<MountMapSpeed, MountMapSpeedDto>,
    IDaoMapper<NpcExchange, NpcExchangeDto>,
    IDaoMapper<NpcExchangeMaterial, NpcExchangeMaterialDto>,
    IDaoMapper<NpcMonster, NpcMonsterDto>,
    IDaoMapper<NpcMonsterSkill, NpcMonsterSkillDto>,
    IDaoMapper<NpcTalk, NpcTalkDto>,
    IDaoMapper<NpcTalkButton, NpcTalkButtonDto>,
    IDaoMapper<PenaltyLog, PenaltyLogDto>,
    IDaoMapper<Portal, PortalDto>,
    IDaoMapper<Quest, QuestDto>,
    IDaoMapper<QuestObjective, QuestObjectiveDto>,
    IDaoMapper<QuestQuestReward, QuestQuestRewardDto>,
    IDaoMapper<QuestReward, QuestRewardDto>,
    IDaoMapper<QuicklistEntry, QuicklistEntryDto>,
    IDaoMapper<RaidHelp, RaidHelpDto>,
    IDaoMapper<Recipe, RecipeDto>,
    IDaoMapper<RecipeItem, RecipeItemDto>,
    IDaoMapper<ReputationLevel, ReputationLevelDto>,
    IDaoMapper<Respawn, RespawnDto>,
    IDaoMapper<RespawnMapType, RespawnMapTypeDto>,
    IDaoMapper<RollGeneratedItem, RollGeneratedItemDto>,
    IDaoMapper<Script, ScriptDto>,
    IDaoMapper<ScriptedInstance, ScriptedInstanceDto>,
    IDaoMapper<ScriptOffer, ScriptOfferDto>,
    IDaoMapper<Shop, ShopDto>,
    IDaoMapper<ShopItem, ShopItemDto>,
    IDaoMapper<ShopSkill, ShopSkillDto>,
    IDaoMapper<ShopTypeService, ShopTypeServiceDto>,
    IDaoMapper<Skill, SkillDto>,
    IDaoMapper<SkillSummon, SkillSummonDto>,
    IDaoMapper<StaticBonus, StaticBonusDto>,
    IDaoMapper<StaticBuff, StaticBuffDto>,
    IDaoMapper<TeamBlessing, TeamBlessingDto>,
    IDaoMapper<TeamBlessingMember, TeamBlessingMemberDto>,
    IDaoMapper<Teleporter, TeleporterDto>,
    IDaoMapper<TimeSpaceRecord, TimeSpaceRecordDto>,
    IDaoMapper<Title, TitleDto>,
    IDaoMapper<UpgradeCost, UpgradeCostDto>,
    IDaoMapper<UpgradeCostMaterial, UpgradeCostMaterialDto>,
    IDaoMapper<Warehouse, WarehouseDto>,
    IDaoMapper<WarehouseItem, WarehouseItemDto>,
    IDaoMapper<ItemInstance, IItemInstanceDto?>
{
    public static EntityMapper Instance { get; } = new();

    public partial AccountDto ToDto(Account entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Account ToEntity(AccountDto dto);

    [MapProperty(nameof(Act.Title), nameof(ActDto.TitleI18NKey))]
    [MapperIgnoreTarget(nameof(ActDto.Title))]
    public partial ActDto ToDto(Act entity);

    [MapProperty(nameof(ActDto.TitleI18NKey), nameof(Act.Title))]
    [MapperIgnoreSource(nameof(ActDto.Title))]
    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Act ToEntity(ActDto dto);

    public partial ActPartDto ToDto(ActPart entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ActPart ToEntity(ActPartDto dto);

    public partial AuditLogDto ToDto(AuditLog entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial AuditLog ToEntity(AuditLogDto dto);

    public partial BazaarItemDto ToDto(BazaarItem entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial BazaarItem ToEntity(BazaarItemDto dto);

    public partial BazaarOperationDto ToDto(BazaarOperation entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial BazaarOperation ToEntity(BazaarOperationDto dto);

    public partial BCardDto ToDto(BCard entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial BCard ToEntity(BCardDto dto);

    [MapProperty(nameof(Card.Name), nameof(CardDto.NameI18NKey))]
    [MapperIgnoreTarget(nameof(CardDto.Name))]
    public partial CardDto ToDto(Card entity);

    [MapProperty(nameof(CardDto.NameI18NKey), nameof(Card.Name))]
    [MapperIgnoreSource(nameof(CardDto.Name))]
    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Card ToEntity(CardDto dto);

    public partial CharacterDto ToDto(Character entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Character ToEntity(CharacterDto dto);

    public partial CharacterActPartDto ToDto(CharacterActPart entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial CharacterActPart ToEntity(CharacterActPartDto dto);

    public partial CharacterQuestDto ToDto(CharacterQuest entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial CharacterQuest ToEntity(CharacterQuestDto dto);

    public partial CharacterQuestObjectiveDto ToDto(CharacterQuestObjective entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial CharacterQuestObjective ToEntity(CharacterQuestObjectiveDto dto);

    public partial CharacterRelationDto ToDto(CharacterRelation entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial CharacterRelation ToEntity(CharacterRelationDto dto);

    public partial CharacterSkillDto ToDto(CharacterSkill entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial CharacterSkill ToEntity(CharacterSkillDto dto);

    public partial ChatterLineDto ToDto(ChatterLine entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ChatterLine ToEntity(ChatterLineDto dto);

    public partial ComboDto ToDto(Combo entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Combo ToEntity(ComboDto dto);

    public partial CompletedTimeSpaceDto ToDto(CompletedTimeSpace entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial CompletedTimeSpace ToEntity(CompletedTimeSpaceDto dto);

    public partial CostumeMorphDto ToDto(CostumeMorph entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial CostumeMorph ToEntity(CostumeMorphDto dto);

    public partial DignityLevelDto ToDto(DignityLevel entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial DignityLevel ToEntity(DignityLevelDto dto);

    public partial DropDto ToDto(Drop entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Drop ToEntity(DropDto dto);

    public partial EquipmentOptionDto ToDto(EquipmentOption entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial EquipmentOption ToEntity(EquipmentOptionDto dto);

    public partial FamilyDto ToDto(Family entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Family ToEntity(FamilyDto dto);

    public partial FamilyCharacterDto ToDto(FamilyCharacter entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial FamilyCharacter ToEntity(FamilyCharacterDto dto);

    public partial FamilyLogDto ToDto(FamilyLog entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial FamilyLog ToEntity(FamilyLogDto dto);

    public partial FamilyQuestDto ToDto(FamilyQuest entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial FamilyQuest ToEntity(FamilyQuestDto dto);

    public partial FamilyQuestContributionDto ToDto(FamilyQuestContribution entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial FamilyQuestContribution ToEntity(FamilyQuestContributionDto dto);

    public partial FamilyQuestProgressDto ToDto(FamilyQuestProgress entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial FamilyQuestProgress ToEntity(FamilyQuestProgressDto dto);

    public partial FamilyUpgradeDto ToDto(FamilyUpgrade entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial FamilyUpgrade ToEntity(FamilyUpgradeDto dto);

    public partial HairStyleDyeDto ToDto(HairStyleDye entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial HairStyleDye ToEntity(HairStyleDyeDto dto);

    public partial I18NActDescDto ToDto(I18NActDesc entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial I18NActDesc ToEntity(I18NActDescDto dto);

    public partial I18NBCardDto ToDto(I18NBCard entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial I18NBCard ToEntity(I18NBCardDto dto);

    public partial I18NCardDto ToDto(I18NCard entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial I18NCard ToEntity(I18NCardDto dto);

    public partial I18NItemDto ToDto(I18NItem entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial I18NItem ToEntity(I18NItemDto dto);

    public partial I18NMapIdDataDto ToDto(I18NMapIdData entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial I18NMapIdData ToEntity(I18NMapIdDataDto dto);

    public partial I18NMapPointDataDto ToDto(I18NMapPointData entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial I18NMapPointData ToEntity(I18NMapPointDataDto dto);

    public partial I18NNpcMonsterDto ToDto(I18NNpcMonster entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial I18NNpcMonster ToEntity(I18NNpcMonsterDto dto);

    public partial I18NNpcMonsterTalkDto ToDto(I18NNpcMonsterTalk entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial I18NNpcMonsterTalk ToEntity(I18NNpcMonsterTalkDto dto);

    public partial I18NQuestDto ToDto(I18NQuest entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial I18NQuest ToEntity(I18NQuestDto dto);

    public partial I18NSkillDto ToDto(I18NSkill entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial I18NSkill ToEntity(I18NSkillDto dto);

    public partial InstantCombatDropDto ToDto(InstantCombatDrop entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial InstantCombatDrop ToEntity(InstantCombatDropDto dto);

    public partial InstantCombatMonsterDto ToDto(InstantCombatMonster entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial InstantCombatMonster ToEntity(InstantCombatMonsterDto dto);

    public partial InventoryItemInstanceDto ToDto(InventoryItemInstance entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial InventoryItemInstance ToEntity(InventoryItemInstanceDto dto);

    [MapProperty(nameof(Item.Name), nameof(ItemDto.NameI18NKey))]
    [MapperIgnoreTarget(nameof(ItemDto.Name))]
    public partial ItemDto ToDto(Item entity);

    [MapProperty(nameof(ItemDto.NameI18NKey), nameof(Item.Name))]
    [MapperIgnoreSource(nameof(ItemDto.Name))]
    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Item ToEntity(ItemDto dto);

    public partial ItemSummonDto ToDto(ItemSummon entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ItemSummon ToEntity(ItemSummonDto dto);

    public partial ItemTargetMonsterDto ToDto(ItemTargetMonster entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ItemTargetMonster ToEntity(ItemTargetMonsterDto dto);

    public partial MailDto ToDto(Mail entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Mail ToEntity(MailDto dto);

    public partial MallDeliveryDto ToDto(MallDelivery entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial MallDelivery ToEntity(MallDeliveryDto dto);

    [MapProperty(nameof(Map.Name), nameof(MapDto.NameI18NKey))]
    [MapperIgnoreTarget(nameof(MapDto.Name))]
    public partial MapDto ToDto(Map entity);

    [MapProperty(nameof(MapDto.NameI18NKey), nameof(Map.Name))]
    [MapperIgnoreSource(nameof(MapDto.Name))]
    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Map ToEntity(MapDto dto);

    public partial MapMonsterDto ToDto(MapMonster entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial MapMonster ToEntity(MapMonsterDto dto);

    public partial MapNpcDto ToDto(MapNpc entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial MapNpc ToEntity(MapNpcDto dto);

    public partial MapSpotDto ToDto(MapSpot entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial MapSpot ToEntity(MapSpotDto dto);

    public partial MapTypeDto ToDto(MapType entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial MapType ToEntity(MapTypeDto dto);

    public partial MapTypeMapDto ToDto(MapTypeMap entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial MapTypeMap ToEntity(MapTypeMapDto dto);

    public partial MateDto ToDto(Mate entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Mate ToEntity(MateDto dto);

    public partial MinigameRewardDto ToDto(MinigameReward entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial MinigameReward ToEntity(MinigameRewardDto dto);

    public partial MinigameScoreDto ToDto(MinigameScore entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial MinigameScore ToEntity(MinigameScoreDto dto);

    public partial MinilandDto ToDto(Miniland entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Miniland ToEntity(MinilandDto dto);

    public partial MinilandObjectDto ToDto(MinilandObject entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial MinilandObject ToEntity(MinilandObjectDto dto);

    public partial MountMapSpeedDto ToDto(MountMapSpeed entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial MountMapSpeed ToEntity(MountMapSpeedDto dto);

    public partial NpcExchangeDto ToDto(NpcExchange entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial NpcExchange ToEntity(NpcExchangeDto dto);

    public partial NpcExchangeMaterialDto ToDto(NpcExchangeMaterial entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial NpcExchangeMaterial ToEntity(NpcExchangeMaterialDto dto);

    [MapProperty(nameof(NpcMonster.Name), nameof(NpcMonsterDto.NameI18NKey))]
    [MapperIgnoreTarget(nameof(NpcMonsterDto.Name))]
    public partial NpcMonsterDto ToDto(NpcMonster entity);

    [MapProperty(nameof(NpcMonsterDto.NameI18NKey), nameof(NpcMonster.Name))]
    [MapperIgnoreSource(nameof(NpcMonsterDto.Name))]
    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial NpcMonster ToEntity(NpcMonsterDto dto);

    public partial NpcMonsterSkillDto ToDto(NpcMonsterSkill entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial NpcMonsterSkill ToEntity(NpcMonsterSkillDto dto);

    [MapProperty(nameof(NpcTalk.Name), nameof(NpcTalkDto.NameI18NKey))]
    [MapperIgnoreTarget(nameof(NpcTalkDto.Name))]
    public partial NpcTalkDto ToDto(NpcTalk entity);

    [MapProperty(nameof(NpcTalkDto.NameI18NKey), nameof(NpcTalk.Name))]
    [MapperIgnoreSource(nameof(NpcTalkDto.Name))]
    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial NpcTalk ToEntity(NpcTalkDto dto);

    public partial NpcTalkButtonDto ToDto(NpcTalkButton entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial NpcTalkButton ToEntity(NpcTalkButtonDto dto);

    public partial PenaltyLogDto ToDto(PenaltyLog entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial PenaltyLog ToEntity(PenaltyLogDto dto);

    public partial PortalDto ToDto(Portal entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Portal ToEntity(PortalDto dto);

    [MapProperty(nameof(Quest.Title), nameof(QuestDto.TitleI18NKey))]
    [MapProperty(nameof(Quest.Desc), nameof(QuestDto.DescI18NKey))]
    [MapperIgnoreTarget(nameof(QuestDto.Title))]
    [MapperIgnoreTarget(nameof(QuestDto.Desc))]
    public partial QuestDto ToDto(Quest entity);

    [MapProperty(nameof(QuestDto.TitleI18NKey), nameof(Quest.Title))]
    [MapProperty(nameof(QuestDto.DescI18NKey), nameof(Quest.Desc))]
    [MapperIgnoreSource(nameof(QuestDto.Title))]
    [MapperIgnoreSource(nameof(QuestDto.Desc))]
    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Quest ToEntity(QuestDto dto);

    public partial QuestObjectiveDto ToDto(QuestObjective entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial QuestObjective ToEntity(QuestObjectiveDto dto);

    public partial QuestQuestRewardDto ToDto(QuestQuestReward entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial QuestQuestReward ToEntity(QuestQuestRewardDto dto);

    public partial QuestRewardDto ToDto(QuestReward entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial QuestReward ToEntity(QuestRewardDto dto);

    public partial QuicklistEntryDto ToDto(QuicklistEntry entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial QuicklistEntry ToEntity(QuicklistEntryDto dto);

    public partial RaidHelpDto ToDto(RaidHelp entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial RaidHelp ToEntity(RaidHelpDto dto);

    public partial RecipeDto ToDto(Recipe entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Recipe ToEntity(RecipeDto dto);

    public partial RecipeItemDto ToDto(RecipeItem entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial RecipeItem ToEntity(RecipeItemDto dto);

    public partial ReputationLevelDto ToDto(ReputationLevel entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ReputationLevel ToEntity(ReputationLevelDto dto);

    public partial RespawnDto ToDto(Respawn entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Respawn ToEntity(RespawnDto dto);

    public partial RespawnMapTypeDto ToDto(RespawnMapType entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial RespawnMapType ToEntity(RespawnMapTypeDto dto);

    public partial RollGeneratedItemDto ToDto(RollGeneratedItem entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial RollGeneratedItem ToEntity(RollGeneratedItemDto dto);

    public partial ScriptDto ToDto(Script entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Script ToEntity(ScriptDto dto);

    public partial ScriptedInstanceDto ToDto(ScriptedInstance entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ScriptedInstance ToEntity(ScriptedInstanceDto dto);

    public partial ScriptOfferDto ToDto(ScriptOffer entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ScriptOffer ToEntity(ScriptOfferDto dto);

    public partial ShopDto ToDto(Shop entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Shop ToEntity(ShopDto dto);

    public partial ShopItemDto ToDto(ShopItem entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ShopItem ToEntity(ShopItemDto dto);

    public partial ShopSkillDto ToDto(ShopSkill entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ShopSkill ToEntity(ShopSkillDto dto);

    public partial ShopTypeServiceDto ToDto(ShopTypeService entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ShopTypeService ToEntity(ShopTypeServiceDto dto);

    [MapProperty(nameof(Skill.Name), nameof(SkillDto.NameI18NKey))]
    [MapperIgnoreTarget(nameof(SkillDto.Name))]
    public partial SkillDto ToDto(Skill entity);

    [MapProperty(nameof(SkillDto.NameI18NKey), nameof(Skill.Name))]
    [MapperIgnoreSource(nameof(SkillDto.Name))]
    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Skill ToEntity(SkillDto dto);

    public partial SkillSummonDto ToDto(SkillSummon entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial SkillSummon ToEntity(SkillSummonDto dto);

    public partial StaticBonusDto ToDto(StaticBonus entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial StaticBonus ToEntity(StaticBonusDto dto);

    public partial StaticBuffDto ToDto(StaticBuff entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial StaticBuff ToEntity(StaticBuffDto dto);

    public partial TeamBlessingDto ToDto(TeamBlessing entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial TeamBlessing ToEntity(TeamBlessingDto dto);

    public partial TeamBlessingMemberDto ToDto(TeamBlessingMember entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial TeamBlessingMember ToEntity(TeamBlessingMemberDto dto);

    public partial TeleporterDto ToDto(Teleporter entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Teleporter ToEntity(TeleporterDto dto);

    public partial TimeSpaceRecordDto ToDto(TimeSpaceRecord entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial TimeSpaceRecord ToEntity(TimeSpaceRecordDto dto);

    public partial TitleDto ToDto(Title entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Title ToEntity(TitleDto dto);

    public partial UpgradeCostDto ToDto(UpgradeCost entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial UpgradeCost ToEntity(UpgradeCostDto dto);

    public partial UpgradeCostMaterialDto ToDto(UpgradeCostMaterial entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial UpgradeCostMaterial ToEntity(UpgradeCostMaterialDto dto);

    public partial WarehouseDto ToDto(Warehouse entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial Warehouse ToEntity(WarehouseDto dto);

    public partial WarehouseItemDto ToDto(WarehouseItem entity);

    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial WarehouseItem ToEntity(WarehouseItemDto dto);

    [MapDerivedType<BoxInstance, BoxInstanceDto>]
    [MapDerivedType<SpecialistInstance, SpecialistInstanceDto>]
    [MapDerivedType<WearableInstance, WearableInstanceDto>]
    [MapDerivedType<UsableInstance, UsableInstanceDto>]
    [MapDerivedType<ItemInstance, ItemInstanceDto>]
    public partial IItemInstanceDto? ToDto(ItemInstance entity);

    [MapDerivedType<BoxInstanceDto, BoxInstance>]
    [MapDerivedType<SpecialistInstanceDto, SpecialistInstance>]
    [MapDerivedType<WearableInstanceDto, WearableInstance>]
    [MapDerivedType<UsableInstanceDto, UsableInstance>]
    [MapDerivedType<ItemInstanceDto, ItemInstance>]
    [MapperRequiredMapping(RequiredMappingStrategy.Source)]
    public partial ItemInstance ToEntity(IItemInstanceDto? dto);
}
