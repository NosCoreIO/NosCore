//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Autofac;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Packets.Interfaces;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser
{
    public class ImportFactory(ILifetimeScope scope, PacketTrace packetTrace, ILogger<ImportFactory> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        // In import order: an importer may read what the ones above it wrote.
        private static readonly (LogLanguageKey Prompt, Type[] Importers)[] Order =
        [
            (LogLanguageKey.PARSE_ACCOUNTS, [typeof(AccountParser)]),
            (LogLanguageKey.PARSE_MAPS, [typeof(MapParser)]),
            (LogLanguageKey.PARSE_MAPTYPES, [typeof(RespawnMapTypeParser), typeof(MapSpotParser), typeof(MapTypeParser), typeof(MapTypeMapParser)]),
            (LogLanguageKey.PARSE_PORTALS, [typeof(PortalParser)]),
            (LogLanguageKey.PARSE_TIMESPACES, [typeof(ScriptedInstanceParser)]),
            (LogLanguageKey.PARSE_I18N, [typeof(I18NTextParser), typeof(ConstStringParser)]),
            (LogLanguageKey.PARSE_ITEMS, [typeof(ItemParser), typeof(EquipmentSetParser), typeof(MinigameParser), typeof(BoxContentParser), typeof(MountScrollParser),
                typeof(RefinerParser), typeof(NpcExchangeParser), typeof(UpgradeCostParser), typeof(SpeedBoostParser),
                typeof(PartnerSpecialistNameParser), typeof(PetTrainerBeadParser), typeof(MountMapSpeedParser), typeof(HairStyleDyeParser),
                typeof(ServicePriceParser), typeof(FishingParser), typeof(TrainedSpecialistParser)]),
            (LogLanguageKey.PARSE_SKILLS, [typeof(SkillParser)]),
            (LogLanguageKey.PARSE_CARDS, [typeof(CardParser), typeof(SpecialistGaugeParser)]),
            (LogLanguageKey.PARSE_NPCMONSTERS, [typeof(NpcMonsterParser), typeof(ChatterLineParser), typeof(ItemSummonParser),
                typeof(SkillSummonParser), typeof(ItemTargetMonsterParser), typeof(CostumeMorphParser), typeof(TeamBlessingParser)]),
            (LogLanguageKey.PARSE_DROPS, [typeof(DropParser), typeof(InstantCombatParser)]),
            (LogLanguageKey.PARSE_MAPNPCS, [typeof(NpcTalkParser), typeof(MapNpcParser)]),
            (LogLanguageKey.PARSE_MONSTERS, [typeof(MapMonsterParser)]),
            (LogLanguageKey.PARSE_SHOPS, [typeof(ShopParser), typeof(ShopTypeServiceParser)]),
            (LogLanguageKey.PARSE_TELEPORTERS, [typeof(TeleporterParser)]),
            (LogLanguageKey.PARSE_SHOPITEMS, [typeof(ShopItemParser), typeof(FamilyUpgradeParser)]),
            (LogLanguageKey.PARSE_SHOPSKILLS, [typeof(ShopSkillParser)]),
            (LogLanguageKey.PARSE_RECIPES, [typeof(RecipeParser)]),
            (LogLanguageKey.PARSE_SCRIPTS, [typeof(ScriptParser), typeof(ScriptOfferParser)]),
            (LogLanguageKey.PARSE_QUESTS, [typeof(ActParser), typeof(QuestPrizeParser), typeof(QuestParser), typeof(FamilyQuestParser)]),
        ];

        private ImportInput _input = new("", []);

        public bool IsIncomplete => _input.IsIncomplete;

        public static IEnumerable<Type> Importers => Order.SelectMany(s => s.Importers);

        public IReadOnlyList<ImportStep> Steps => Order
            .Select(step => new ImportStep(step.Prompt, async () =>
            {
                foreach (var importer in step.Importers)
                {
                    await ((IImporter)scope.Resolve(importer)).ImportAsync(_input);
                }
            }))
            .ToList();

        public async Task ImportPacketsAsync()
        {
            var filePacket = $"{_input.Folder}{Path.DirectorySeparatorChar}packet.txt";
            if (!File.Exists(filePacket))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.PACKET_CAPTURE_MISSING], filePacket);
                return;
            }

            var packets = await packetTrace.ReadAsync(filePacket);
            var mapFolder = $"{_input.Folder}{Path.DirectorySeparatorChar}map";
            if (Directory.Exists(mapFolder))
            {
                UnmarkedMapChanges.Drop(packets, UnmarkedMapChanges.ReadGrids(mapFolder));
            }

            CaptureSessions.MergeRepeatedEntities(packets);
            _input = _input with { Packets = packets };
        }

        public void SetFolder(string folder)
        {
            _input = _input with { Folder = folder };
        }
    }
}
