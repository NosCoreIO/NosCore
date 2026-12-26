//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Parser.Parsers.Generic;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    // Family missions and achievements are quest.dat rows 9000-9199 and 9400-9499, laid out as
    // VNUM {id} {name item} {kind} {category} {sub-type} {?}.
    public class FamilyQuestParser(IDao<FamilyQuestDto, short> familyQuestDao, ILoggerFactory loggerFactory,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertFamilyQuestsAsync(input.Folder);

        private readonly ILogger<FamilyQuestParser> _logger = loggerFactory.CreateLogger<FamilyQuestParser>();
        private readonly string _fileQuestDat = $"{Path.DirectorySeparatorChar}quest.dat";
        private readonly string _fileItemDat = $"{Path.DirectorySeparatorChar}Item.dat";

        public static bool IsFamilyQuest(short questId) => questId is >= 9000 and <= 9199 or >= 9400 and <= 9499;

        public FluentParserBuilder<FamilyQuestDto> BuildParser(string folder)
        {
            var bonuses = FamilyBonusItems.Read(folder + _fileItemDat);
            return FluentParserBuilder<FamilyQuestDto>.Create(folder + _fileQuestDat, "END", 0)
                .Field(x => x.QuestId, chunk => Convert.ToInt16(chunk["VNUM"][0][1]), [("VNUM", 0, 1)], description: "Quest id")
                .Field(x => x.NameItemVNum, chunk => Number(chunk["VNUM"][0][2]) is { } item ? (short)item : (short)0,
                    [("VNUM", 0, 2)], description: "Item whose name the family window shows")
                .Field(x => x.Kind, chunk => (FamilyQuestKind)(Number(chunk["VNUM"][0][3]) ?? 0),
                    [("VNUM", 0, 3)], description: "0 mission, 1 achievement")
                .Field(x => x.Objective, chunk => Objective(chunk),
                    [("VNUM", 0, 3), ("VNUM", 0, 4), ("VNUM", 0, 5)], description: "Kind, category and sub-type pick what the quest counts")
                .Field(x => x.FamilyLevelMinimum, chunk => (byte)Math.Max(0, Number(chunk["LEVEL"][0][1]) ?? 0),
                    [("LEVEL", 0, 1)], description: "Family level needed")
                .Field(x => x.Target, chunk => Number(chunk["DATA"][0][1]) ?? 0, [("DATA", 0, 1)], description: "Count to reach")
                .Field(x => x.Parameter, chunk => Number(chunk["DATA"][0][2]), [("DATA", 0, 2)],
                    description: "What is counted, such as the family level of a level achievement")
                .Field(x => x.PreviousQuestId, chunk => Number(chunk["LINK"][0][1]) is { } previous ? (short)previous : null,
                    [("LINK", 0, 1)], description: "Achievement to unlock first")
                .Field(x => x.Experience, chunk => Enumerable.Range(1, 4)
                        .Select(i => Number(chunk["PRIZE"][0][i]))
                        .Sum(prize => prize is { } vnum ? FamilyExperiencePrizes.All.GetValueOrDefault((short)vnum) : 0),
                    [("PRIZE", 0, 1), ("PRIZE", 0, 2), ("PRIZE", 0, 3), ("PRIZE", 0, 4)],
                    description: "Family experience from the reward items")
                .Field(x => x.Bonus, chunk => BonusPrize(chunk, bonuses)?.Bonus,
                    [("PRIZE", 0, 1), ("PRIZE", 0, 2), ("PRIZE", 0, 3), ("PRIZE", 0, 4)],
                    source: "Item.dat DATA[3] of the prize item",
                    description: "Family bonus a reward item grants")
                .Field(x => x.BonusLevel, chunk => BonusPrize(chunk, bonuses)?.Level ?? 0,
                    [("PRIZE", 0, 1), ("PRIZE", 0, 2), ("PRIZE", 0, 3), ("PRIZE", 0, 4)],
                    source: "Item.dat DATA[4] of the prize item",
                    description: "Level of that bonus, 0 for Level 1")
                .Field(x => x.BonusItemVNum, chunk => BonusPrize(chunk, bonuses)?.VNum,
                    [("PRIZE", 0, 1), ("PRIZE", 0, 2), ("PRIZE", 0, 3), ("PRIZE", 0, 4)],
                    description: "Prize item whose BCards are what the bonus does")
                .Field(x => x.ResetsDaily, chunk => (Kind(chunk), Number(chunk["VNUM"][0][4])) is (FamilyQuestKind.Mission, 1),
                    [("VNUM", 0, 3), ("VNUM", 0, 4)], description: "Category 1 missions are daily")
                .Field(x => x.OncePerMemberPerDay, chunk => FamilyMissionLimits.OncePerMemberPerDay.Contains(Convert.ToInt16(chunk["VNUM"][0][1])),
                    [("VNUM", 0, 1)], description: "Each member counts once a day");
        }

        public async Task InsertFamilyQuestsAsync(string folder)
        {
            var parser = BuildParser(folder).Build(loggerFactory, logLanguage);
            var quests = (await parser.GetDtosAsync()).Where(s => IsFamilyQuest(s.QuestId)).ToList();
            await familyQuestDao.TryInsertOrUpdateAsync(quests).OrThrowAsync();
            _logger.LogInformation(logLanguage[LogLanguageKey.FAMILY_QUESTS_PARSED], quests.Count);
        }

        private static (short VNum, FamilyBonus Bonus, byte Level)? BonusPrize(Dictionary<string, string[][]> chunk,
            IReadOnlyDictionary<short, (FamilyBonus Bonus, byte Level)> bonuses) =>
            Enumerable.Range(1, 4)
                .Select(i => Number(chunk["PRIZE"][0][i]))
                .Select(prize => prize is { } vnum && bonuses.TryGetValue((short)vnum, out var bonus)
                    ? ((short)vnum, bonus.Bonus, bonus.Level) : ((short, FamilyBonus, byte)?)null)
                .FirstOrDefault(bonus => bonus != null);

        private static FamilyQuestObjective? Objective(Dictionary<string, string[][]> chunk) =>
            (Kind(chunk), Number(chunk["VNUM"][0][4]), Number(chunk["VNUM"][0][5])) switch
            {
                (FamilyQuestKind.Achievement, 0, 0) => FamilyQuestObjective.FamilyLevel,
                (FamilyQuestKind.Achievement, 0, 1) => FamilyQuestObjective.DailyMessage,
                (FamilyQuestKind.Mission, 0, 0) => FamilyQuestObjective.MonthlyExperienceRanking,
                (FamilyQuestKind.Mission, 0, 2) => FamilyQuestObjective.MonthlyAngelRanking,
                (FamilyQuestKind.Mission, 0, 3) => FamilyQuestObjective.MonthlyDemonRanking,
                (FamilyQuestKind.Mission, 1, 4) => FamilyQuestObjective.InstantCombat,
                (FamilyQuestKind.Mission, 1, 3) => FamilyQuestObjective.Raid,
                (FamilyQuestKind.Mission, 1, 9) or (FamilyQuestKind.Achievement, 3, _) => FamilyQuestObjective.HeroicRaid,
                (FamilyQuestKind.Mission, 1, 2) or (FamilyQuestKind.Achievement, 2, 0) => FamilyQuestObjective.GlacernonRaid,
                (FamilyQuestKind.Achievement, 2, 1) => FamilyQuestObjective.GlacernonRaidBoss,
                (FamilyQuestKind.Mission, 1, 5) => FamilyQuestObjective.GlacernonRaidInTenMinutes,
                (FamilyQuestKind.Mission, 1, 6) => FamilyQuestObjective.GlacernonRaidWithoutLoss,
                (FamilyQuestKind.Mission, 1, 8) => FamilyQuestObjective.GlacernonEnemy,
                (FamilyQuestKind.Mission, 1, 0) or (FamilyQuestKind.Achievement, 1, 0) => FamilyQuestObjective.RainbowBattle,
                (FamilyQuestKind.Mission, 1, 1) or (FamilyQuestKind.Achievement, 1, 1) => FamilyQuestObjective.RainbowBattleWon,
                (FamilyQuestKind.Mission, 1, 7) => FamilyQuestObjective.RaidHelper,
                (FamilyQuestKind.Mission, 1, 10) => FamilyQuestObjective.HeroicRaidBossInFiveMinutes,
                (FamilyQuestKind.Mission, 1, 11) => FamilyQuestObjective.HeroicRaidWithoutLoss,
                _ => null
            };

        private static FamilyQuestKind? Kind(Dictionary<string, string[][]> chunk) =>
            Number(chunk["VNUM"][0][3]) is { } kind ? (FamilyQuestKind)kind : null;

        private static int? Number(string value) => int.TryParse(value, out var number) && number != -1 ? number : null;
    }
}
