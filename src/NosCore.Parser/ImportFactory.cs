//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.I18N;
using NosCore.Packets.Interfaces;
using NosCore.Parser.Parsers;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace NosCore.Parser
{
    public class ImportFactory(CardParser cardParser, DropParser dropParser, ItemParser itemParser,
        MapMonsterParser mapMonsterParser,
        MapNpcParser mapNpcParser, MapParser mapParser, MapTypeMapParser mapTypeMapParser,
        MapTypeParser mapTypeParser, NpcMonsterParser npcMonsterParser,
        PortalParser portalParser, RespawnMapTypeParser respawnMapTypeParser, MapSpotParser mapSpotParser,
        ShopItemParser shopItemParser, ShopSkillParser shopSkillParser, FamilyUpgradeParser familyUpgradeParser, MinigameParser minigameParser, BoxContentParser boxContentParser, MountScrollParser mountScrollParser, RefinerParser refinerParser, NpcExchangeParser npcExchangeParser, UpgradeCostParser upgradeCostParser, SpeedBoostParser speedBoostParser, PartnerSpecialistNameParser partnerSpecialistNameParser, PetTrainerBeadParser petTrainerBeadParser, MountMapSpeedParser mountMapSpeedParser, HairStyleDyeParser hairStyleDyeParser, ItemSummonParser itemSummonParser, SkillSummonParser skillSummonParser, ItemTargetMonsterParser itemTargetMonsterParser, TeamBlessingParser teamBlessingParser, CostumeMorphParser costumeMorphParser, ShopParser shopParser, ShopTypeServiceParser shopTypeServiceParser, TeleporterParser teleporterParser, RecipeParser recipeParser, SkillParser skillParser, NpcTalkParser npcTalkParser,
        QuestPrizeParser questPrizeParser, QuestParser questParser, FamilyQuestParser familyQuestParser, ActParser actParser, ScriptParser scriptParser, ScriptOfferParser scriptOfferParser, ChatterLineParser chatterLineParser,
        ConstStringParser constStringParser, ScriptedInstanceParser scriptedInstanceParser, InstantCombatParser instantCombatParser,
        AccountParser accountParser, IDao<I18NQuestDto, int> i18NQuestDao, IDao<I18NSkillDto, int> i18NSkillDao,
        IDao<I18NNpcMonsterTalkDto, int> i18NNpcMonsterTalkDao,
        IDao<I18NNpcMonsterDto, int> i18NNpcMonsterDao, IDao<I18NMapPointDataDto, int> i18NMapPointDataDao,
        IDao<I18NMapIdDataDto, int> i18NMapIdDataDao,
        IDao<I18NItemDto, int> i18NItemDao, IDao<I18NBCardDto, int> i18NbCardDao,
        IDao<I18NCardDto, int> i18NCardDao, IDao<I18NActDescDto, int> i18NActDescDao, PacketTrace packetTrace, ILoggerFactory loggerFactory, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        private List<IPacket> _packets = [];
        private string _folder = "";

        public IReadOnlyList<ImportStep> Steps =>
        [
            new(LogLanguageKey.PARSE_ACCOUNTS, accountParser.InsertAccountsAsync),
            new(LogLanguageKey.PARSE_MAPS, () => mapParser.InsertOrUpdateMapsAsync(_folder, _packets)),
            new(LogLanguageKey.PARSE_MAPTYPES, async () =>
            {
                await respawnMapTypeParser.InsertRespawnMapTypeAsync();
                await mapSpotParser.InsertMapSpotsAsync();
                await mapTypeParser.InsertMapTypesAsync();
                await mapTypeMapParser.InsertMapTypeMapsAsync();
            }),
            new(LogLanguageKey.PARSE_PORTALS, () => portalParser.InsertPortalsAsync(_packets)),
            new(LogLanguageKey.PARSE_TIMESPACES, () => scriptedInstanceParser.InsertScriptedInstancesAsync(_packets)),
            new(LogLanguageKey.PARSE_I18N, async () =>
            {
                await ImportI18NAsync();
                await constStringParser.InsertLaddersAsync(_folder);
            }),
            new(LogLanguageKey.PARSE_ITEMS, async () =>
            {
                await itemParser.ParseAsync(_folder);
                await minigameParser.InsertMinigamesAsync();
                await boxContentParser.InsertBoxContentsAsync();
                await mountScrollParser.InsertMountScrollsAsync();
                await refinerParser.InsertRefinerRollsAsync();
                await npcExchangeParser.InsertNpcExchangesAsync();
                await upgradeCostParser.InsertUpgradeCostsAsync();
                await speedBoostParser.InsertSpeedBoostsAsync();
                await partnerSpecialistNameParser.InsertPartnerSpecialistNamesAsync();
                await petTrainerBeadParser.InsertPetTrainerBeadsAsync();
                await mountMapSpeedParser.InsertMountMapSpeedsAsync();
                await hairStyleDyeParser.InsertHairStyleDyesAsync();
            }),
            new(LogLanguageKey.PARSE_SKILLS, () => skillParser.InsertSkillsAsync(_folder)),
            new(LogLanguageKey.PARSE_CARDS, () => cardParser.InsertCardsAsync(_folder)),
            new(LogLanguageKey.PARSE_NPCMONSTERS, async () =>
            {
                await npcMonsterParser.InsertNpcMonstersAsync(_folder);
                await chatterLineParser.InsertChatterLinesAsync();
                await itemSummonParser.InsertItemSummonsAsync();
                await skillSummonParser.InsertSkillSummonsAsync();
                await itemTargetMonsterParser.InsertItemTargetMonstersAsync();
                await costumeMorphParser.InsertCostumeMorphsAsync();
                await teamBlessingParser.InsertTeamBlessingsAsync(_folder);
            }),
            new(LogLanguageKey.PARSE_DROPS, async () =>
            {
                await dropParser.InsertDropAsync();
                await instantCombatParser.InsertInstantCombatWavesAsync();
            }),
            new(LogLanguageKey.PARSE_MAPNPCS, async () =>
            {
                await npcTalkParser.ParseAsync(_folder);
                await mapNpcParser.InsertMapNpcsAsync(_packets);
            }),
            new(LogLanguageKey.PARSE_MONSTERS, () => mapMonsterParser.InsertMapMonsterAsync(_packets)),
            new(LogLanguageKey.PARSE_SHOPS, async () =>
            {
                await shopParser.InsertShopsAsync(_packets);
                await shopTypeServiceParser.InsertShopTypeServicesAsync(_folder);
            }),
            new(LogLanguageKey.PARSE_TELEPORTERS, () => teleporterParser.InsertTeleportersAsync(_packets)),
            new(LogLanguageKey.PARSE_SHOPITEMS, async () =>
            {
                await shopItemParser.InsertShopItemsAsync(_packets);
                await familyUpgradeParser.InsertFamilyUpgradesAsync(_folder, _packets);
            }),
            new(LogLanguageKey.PARSE_SHOPSKILLS, () => shopSkillParser.InsertShopSkillsAsync(_packets)),
            new(LogLanguageKey.PARSE_RECIPES, () => recipeParser.InsertRecipesAsync(_packets)),
            new(LogLanguageKey.PARSE_SCRIPTS, async () =>
            {
                await scriptParser.InsertScriptsAsync(_folder);
                await scriptOfferParser.InsertScriptOffersAsync(_folder);
            }),
            new(LogLanguageKey.PARSE_QUESTS, async () =>
            {
                await actParser.ImportActAsync(_folder);
                await questPrizeParser.ImportQuestPrizesAsync(_folder);
                await questPrizeParser.ImportUnlistedQuestPrizesAsync();
                await questParser.ImportQuestsAsync(_folder);
                await familyQuestParser.InsertFamilyQuestsAsync(_folder);
            }),
        ];

        public async Task ImportPacketsAsync()
        {
            var filePacket = $"{_folder}{Path.DirectorySeparatorChar}packet.txt";
            if (!File.Exists(filePacket))
            {
                loggerFactory.CreateLogger<ImportFactory>().LogWarning(logLanguage[LogLanguageKey.PACKET_CAPTURE_MISSING], filePacket);
                return;
            }

            _packets = await packetTrace.ReadAsync(filePacket);
            CaptureSessions.MergeRepeatedEntities(_packets);
        }

        private async Task ImportI18NAsync()
        {
            await new I18NParser<I18NActDescDto, int>(i18NActDescDao, loggerFactory.CreateLogger<I18NParser<I18NActDescDto, int>>(), logLanguage).InsertI18NAsync(_folder + Path.DirectorySeparatorChar + "_code_{0}_act_desc.txt", LogLanguageKey.I18N_ACTDESC_PARSED);
            await new I18NParser<I18NBCardDto, int>(i18NbCardDao, loggerFactory.CreateLogger<I18NParser<I18NBCardDto, int>>(), logLanguage).InsertI18NAsync(_folder + Path.DirectorySeparatorChar + "_code_{0}_BCard.txt", LogLanguageKey.I18N_BCARD_PARSED);
            await new I18NParser<I18NCardDto, int>(i18NCardDao, loggerFactory.CreateLogger<I18NParser<I18NCardDto, int>>(), logLanguage).InsertI18NAsync(_folder + Path.DirectorySeparatorChar + "_code_{0}_Card.txt", LogLanguageKey.I18N_CARD_PARSED);
            await new I18NParser<I18NItemDto, int>(i18NItemDao, loggerFactory.CreateLogger<I18NParser<I18NItemDto, int>>(), logLanguage).InsertI18NAsync(_folder + Path.DirectorySeparatorChar + "_code_{0}_Item.txt", LogLanguageKey.I18N_ITEM_PARSED);
            await new I18NParser<I18NMapIdDataDto, int>(i18NMapIdDataDao, loggerFactory.CreateLogger<I18NParser<I18NMapIdDataDto, int>>(), logLanguage).InsertI18NAsync(_folder + Path.DirectorySeparatorChar + "_code_{0}_MapIDData.txt", LogLanguageKey.I18N_MAPIDDATA_PARSED);
            await new I18NParser<I18NMapPointDataDto, int>(i18NMapPointDataDao, loggerFactory.CreateLogger<I18NParser<I18NMapPointDataDto, int>>(), logLanguage).InsertI18NAsync(_folder + Path.DirectorySeparatorChar + "_code_{0}_MapPointData.txt", LogLanguageKey.I18N_MAPPOINTDATA_PARSED);
            await new I18NParser<I18NNpcMonsterDto, int>(i18NNpcMonsterDao, loggerFactory.CreateLogger<I18NParser<I18NNpcMonsterDto, int>>(), logLanguage).InsertI18NAsync(_folder + Path.DirectorySeparatorChar + "_code_{0}_monster.txt", LogLanguageKey.I18N_MPCMONSTER_PARSED);
            await new I18NParser<I18NQuestDto, int>(i18NQuestDao, loggerFactory.CreateLogger<I18NParser<I18NQuestDto, int>>(), logLanguage).InsertI18NAsync(_folder + Path.DirectorySeparatorChar + "_code_{0}_quest.txt", LogLanguageKey.I18N_QUEST_PARSED);
            await new I18NParser<I18NSkillDto, int>(i18NSkillDao, loggerFactory.CreateLogger<I18NParser<I18NSkillDto, int>>(), logLanguage).InsertI18NAsync(_folder + Path.DirectorySeparatorChar + "_code_{0}_Skill.txt", LogLanguageKey.I18N_SKILL_PARSED);
            await new I18NParser<I18NNpcMonsterTalkDto, int>(i18NNpcMonsterTalkDao, loggerFactory.CreateLogger<I18NParser<I18NNpcMonsterTalkDto, int>>(), logLanguage).InsertI18NAsync(_folder + Path.DirectorySeparatorChar + "_code_{0}_npctalk.txt", LogLanguageKey.I18N_NPCMONSTERTALK_PARSED);
        }

        public void SetFolder(string folder)
        {
            _folder = folder;
        }
    }
}
