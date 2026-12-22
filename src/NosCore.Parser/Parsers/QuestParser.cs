//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Parser.Parsers.Generic;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers

{

    //BEGIN
    //VNUM    {QuestId}     {QuestType}   {autoFinish}    {QuestLineId}	{requiredQuest}    {Secondary}
    //LEVEL   {LevelMin}	{LevelMax}
    //TITLE   {Title}
    //DESC    {Desc}
    //TALK    {StartDialogId}	{EndDialogId}	{InterimNpcVNum}	{InterimDialogId}
    //TARGET  {TargetX}    {TargetY}	{TargetMap}
    //DATA	  {FirstData}    {SecondData}	{ThirdData}     {FourthData}
    //PRIZE	  {firstPrizeVNUM}	{secondPrizeVNUM}	{thirdPrizeVNUM}	{fourthPrizeVNUM}
    //LINK	  {NextQuest}
    //END
    //
    //#=======

    public class QuestParser(IDao<QuestDto, short> questDao, IDao<QuestObjectiveDto, Guid> questObjectiveDao,
        IDao<QuestRewardDto, short> questRewardDao, IDao<QuestQuestRewardDto, Guid> questQuestRewardDao,
        IDao<QuestCardRewardDto, Guid> questCardRewardDao, ILoggerFactory loggerFactory, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => ImportQuestsAsync(input.Folder);

        private readonly ILogger<QuestParser> _logger = loggerFactory.CreateLogger<QuestParser>();
        private readonly string _fileQuestDat = $"{Path.DirectorySeparatorChar}quest.dat";
        private Dictionary<short, QuestRewardDto>? _questRewards;

        public FluentParserBuilder<QuestDto> BuildParser(string folder)
        {
            return FluentParserBuilder<QuestDto>.Create(folder + _fileQuestDat, "END", 0)
                .Field(x => x.QuestId, chunk => Convert.ToInt16(chunk["VNUM"][0][1]), [("VNUM", 0, 1)], description: "Quest id")
                .Field(x => x.QuestType, chunk => (QuestType)Enum.Parse(typeof(QuestType), chunk["VNUM"][0][2]),
                    [("VNUM", 0, 2)], description: "What the objectives count; it decides how the DATA rows read")
                .Field(x => x.AutoFinish, chunk => chunk["VNUM"][0][3] == "1", [("VNUM", 0, 3)],
                    description: "1 on 259 quests, mostly dialog (12), time-space point (11) and time-space (7) quests; the server does not use it yet")
                .Field(x => x.IsDaily, chunk => DailyQuests.Contains(Convert.ToInt16(chunk["VNUM"][0][1])),
                    source: "DailyQuests", description: "No column says it: the quests whose title ends in (Daily)")
                .Field(x => x.OfferedBy, chunk => DialogQuestOffers.OfferedBy(Convert.ToInt16(chunk["VNUM"][0][1])),
                    source: "DialogQuestOffers", description: "NPC whose dialog hands the quest out")
                .Field(x => x.OfferOption, chunk => DialogQuestOffers.OfferOption(Convert.ToInt16(chunk["VNUM"][0][1])),
                    source: "DialogQuestOffers", description: "Dialog option that hands it out")
                .Field(x => x.RequiredQuestId, chunk => chunk["VNUM"][0][5] != "-1" ? short.Parse(chunk["VNUM"][0][5]) : (short?)null,
                    [("VNUM", 0, 5)], description: "Quest to complete first, -1 for none")
                .Field(x => x.IsSecondary, chunk => chunk["VNUM"][0][6] != "-1", [("VNUM", 0, 6)],
                    description: "Anything but -1 marks a side quest")
                .Field(x => x.QuestLineId, chunk => short.TryParse(chunk["VNUM"][0][4], out var line) ? line : (short)-1,
                    [("VNUM", 0, 4)], description: "First quest of the line; the client skips this column. Worked out from LINK where it is 1 or -1")
                // Three Act 5 quests write their minimum as -90, beside siblings at 90.
                .Field(x => x.LevelMin, chunk => (byte)Math.Abs(Convert.ToInt32(chunk["LEVEL"][0][1])), [("LEVEL", 0, 1)],
                    description: "Lowest level that can take the quest")
                .Field(x => x.LevelMax, chunk => Convert.ToByte(chunk["LEVEL"][0][2]), [("LEVEL", 0, 2)],
                    description: "Highest level that can take the quest")
                .Field(x => x.TitleI18NKey, chunk => chunk["TITLE"][0][1], [("TITLE", 0, 1)], description: "Title key in _code_{lang}_quest.txt")
                .Field(x => x.DescI18NKey, chunk => chunk["DESC"][0][1], [("DESC", 0, 1)], description: "Description key in _code_{lang}_quest.txt")
                .Field(x => x.TargetX, chunk => HasTarget(chunk) ? Convert.ToInt16(chunk["TARGET"][0][1]) : null, [("TARGET", 0, 1)],
                    description: "Cell the quest arrow points at")
                .Field(x => x.TargetY, chunk => HasTarget(chunk) ? Convert.ToInt16(chunk["TARGET"][0][2]) : null, [("TARGET", 0, 2)],
                    description: "Cell the quest arrow points at")
                .Field(x => x.TargetMap, chunk => HasTarget(chunk) ? Convert.ToInt16(chunk["TARGET"][0][3]) : null, [("TARGET", 0, 3)],
                    description: "Map of the target; 0 and -1 mean none")
                .Field(x => x.StartDialogId, chunk => chunk["TALK"][0][1] == "-1" ? (int?)null : Convert.ToInt32(chunk["TALK"][0][1]),
                    [("TALK", 0, 1)], description: "Dialog shown when the quest starts")
                .Field(x => x.EndDialogId, chunk => chunk["TALK"][0][2] == "-1" ? (int?)null : Convert.ToInt32(chunk["TALK"][0][2]),
                    [("TALK", 0, 2)], description: "Dialog shown when the quest is handed in")
                .Field(x => x.InterimNpcVNum, chunk => Convert.ToInt16(chunk["TALK"][0][3]) is > 0 and var npc ? npc : null,
                    [("TALK", 0, 3)], description: "NPC to talk to on the way; the client skips this column")
                .Field(x => x.InterimDialogId, chunk => Convert.ToInt32(chunk["TALK"][0][4]) is > 0 and var dialog ? dialog : null,
                    [("TALK", 0, 4)], description: "Dialog that NPC shows; the client skips this column")
                .Field(x => x.NextQuestId, chunk => chunk["LINK"][0][1] is "-1" or ByClassLink ? null : Convert.ToInt16(chunk["LINK"][0][1]),
                    [("LINK", 0, 1)], description: "Quest that follows, -1 for none, 9999 for one quest per class in the next columns")
                .Field(x => x.SwordsmanNextQuestId, chunk => ClassLink(chunk, 2), [("LINK", 0, 2)], description: "After LINK 9999")
                .Field(x => x.ArcherNextQuestId, chunk => ClassLink(chunk, 3), [("LINK", 0, 3)], description: "After LINK 9999")
                .Field(x => x.MageNextQuestId, chunk => ClassLink(chunk, 4), [("LINK", 0, 4)], description: "After LINK 9999")
                .Field(x => x.MartialArtistNextQuestId, chunk => ClassLink(chunk, 5), [("LINK", 0, 5)], description: "After LINK 9999")
                .Field(x => x.QuestQuestReward, chunk => ImportQuestQuestRewards(chunk),
                    [("PRIZE", 0, 1), ("PRIZE", 0, 2), ("PRIZE", 0, 3), ("PRIZE", 0, 4)], source: "UnlistedQuestPrizes",
                    description: "qstprize.dat ids, -1 for none")
                .Field(x => x.QuestCardReward, chunk => ImportQuestCardRewards(chunk),
                    source: "QuestCardRewards", description: "Cards the quest ends with, one picked at random")
                .Field(x => x.QuestObjective, chunk => ImportQuestObjectives(chunk),
                    [("DATA", 0, 1), ("DATA", 0, 2), ("DATA", 0, 3), ("DATA", 0, 4)],
                    description: "One objective per DATA row, skipped when the first column is -1")
                .Describe("VNUM", "Rows 9000-9199 and 9400-9499 are family missions and achievements, read by FamilyQuestParser with "
                    + "their own layout. Rows 9200-9299 are character achievements in that layout too; nothing reads them.")
                .Describe("DATA", "As many DATA rows as the quest has objectives. What each column holds depends on the quest type.")
                .Doc("LEVEL", 3, "unknown", "On 536 quests only: 2 on 500 of them between 4530 and 7178, 1 on 36. The client skips it.");
        }

        public async Task ImportQuestsAsync(string folder)
        {
            _questRewards = (await questRewardDao.LoadAllAsync()).ToDictionary(x => x.QuestRewardId, x => x);
            var parser = BuildParser(folder).Build(loggerFactory, logLanguage);
            var quests = await parser.GetDtosAsync();
            await KeepExistingIdsAsync(quests);
            SetQuestLines(quests);
            DropUnknownRequirements(quests);

            await questDao.TryInsertOrUpdateAsync(quests).OrThrowAsync();
            await questQuestRewardDao.TryInsertOrUpdateAsync(quests.Where(s => s.QuestQuestReward != null).SelectMany(s => s.QuestQuestReward)).OrThrowAsync();
            await questObjectiveDao.TryInsertOrUpdateAsync(quests.Where(s => s.QuestObjective != null).SelectMany(s => s.QuestObjective)).OrThrowAsync();
            await questCardRewardDao.TryInsertOrUpdateAsync(quests.Where(s => s.QuestCardReward != null).SelectMany(s => s.QuestCardReward)).OrThrowAsync();

            _logger.LogInformation(logLanguage[LogLanguageKey.QUESTS_PARSED], quests.Count);
        }

        // No player can complete a quest the file does not hold, so requiring one would lock the quest for good.
        private static void DropUnknownRequirements(List<QuestDto> quests)
        {
            var known = quests.Select(q => q.QuestId).ToHashSet();
            foreach (var quest in quests.Where(q => q.RequiredQuestId is { } required && !known.Contains(required)))
            {
                quest.RequiredQuestId = null;
            }
        }

        // LINK 9999 is followed by one quest per class, Swordsman to Martial Artist.
        private const string ByClassLink = "9999";

        private static short? ClassLink(Dictionary<string, string[][]> chunk, int column) =>
            chunk["LINK"][0] is [_, ByClassLink, ..] link && link.Length > column && link[column] != "-1"
                ? Convert.ToInt16(link[column])
                : null;

        // There is no map 0: "0 0 0" is the other way the file writes "no target".
        private static bool HasTarget(Dictionary<string, string[][]> chunk) => Convert.ToInt16(chunk["TARGET"][0][3]) > 0;

        // VNUM c3 names the first quest of the line, which also covers lines that carry on through NPC dialogs
        // rather than LINK. The story quests tutorial.dat drives write 1 there and the rest -1; for those the
        // line is worked out from LINK.
        private static void SetQuestLines(List<QuestDto> quests)
        {
            var known = quests.Select(q => q.QuestId).ToHashSet();
            var previous = quests.Where(q => q.NextQuestId is not null)
                .GroupBy(q => q.NextQuestId.GetValueOrDefault())
                .ToDictionary(g => g.Key, g => g.Min(q => q.QuestId));
            foreach (var quest in quests)
            {
                if (quest.QuestLineId > 1 && known.Contains(quest.QuestLineId))
                {
                    continue;
                }

                var head = quest.QuestId;
                var visited = new HashSet<short>();
                while (visited.Add(head) && previous.TryGetValue(head, out var before))
                {
                    head = before;
                }

                quest.QuestLineId = previous.ContainsKey(head) ? visited.Min() : head;
            }
        }

        // Child rows have no id in the file, so a re-import reuses the stored row with the same
        // content instead of adding a duplicate that character progress would not point to.
        private async Task KeepExistingIdsAsync(IEnumerable<QuestDto> quests)
        {
            var links = (await questQuestRewardDao.LoadAllAsync())
                .ToDictionary(l => (l.QuestId, l.QuestRewardId), l => l.Id);
            var cards = (await questCardRewardDao.LoadAllAsync())
                .ToDictionary(c => (c.QuestId, c.CardId), c => c.Id);
            var objectives = (await questObjectiveDao.LoadAllAsync())
                .ToDictionary(o => (o.QuestId, o.FirstData, o.SecondData, o.ThirdData, o.FourthData), o => o.QuestObjectiveId);

            foreach (var quest in quests)
            {
                foreach (var link in quest.QuestQuestReward ?? [])
                {
                    if (links.TryGetValue((link.QuestId, link.QuestRewardId), out var id))
                    {
                        link.Id = id;
                    }
                }

                foreach (var card in quest.QuestCardReward ?? [])
                {
                    if (cards.TryGetValue((card.QuestId, card.CardId), out var id))
                    {
                        card.Id = id;
                    }
                }

                foreach (var objective in quest.QuestObjective ?? [])
                {
                    if (objectives.TryGetValue((objective.QuestId, objective.FirstData, objective.SecondData, objective.ThirdData, objective.FourthData), out var id))
                    {
                        objective.QuestObjectiveId = id;
                    }
                }
            }
        }

        private List<QuestQuestRewardDto> ImportQuestQuestRewards(Dictionary<string, string[][]> chunk)
        {
            var questId = Convert.ToInt16(chunk["VNUM"][0][1]);
            var prizes = Enumerable.Range(1, 4).Select(i => Convert.ToInt16(chunk["PRIZE"][0][i]))
                .Concat(UnlistedQuestPrizes.All.Where(p => p.QuestId == questId).Select(p => p.QuestRewardId));
            var currentRewards = new List<QuestQuestRewardDto>();
            foreach (var prize in prizes)
            {
                if ((prize == -1) || (_questRewards?.ContainsKey(prize) == false))
                {
                    continue;
                }

                currentRewards.Add(new QuestQuestRewardDto
                {
                    Id = Guid.NewGuid(),
                    QuestId = questId,
                    QuestRewardId = prize,
                });
            }

            return currentRewards;
        }

        private static List<QuestCardRewardDto> ImportQuestCardRewards(Dictionary<string, string[][]> chunk)
        {
            var questId = Convert.ToInt16(chunk["VNUM"][0][1]);
            return QuestCardRewards.All.TryGetValue(questId, out var cards)
                ? cards.Select(card => new QuestCardRewardDto { Id = Guid.NewGuid(), QuestId = questId, CardId = card }).ToList()
                : [];
        }

        private List<QuestObjectiveDto> ImportQuestObjectives(Dictionary<string, string[][]> chunk)
        {
            var objectivsDtos = new List<QuestObjectiveDto>();
            foreach (var line in chunk["DATA"])
            {
                if (line[1] != "-1")
                {
                    objectivsDtos.Add(new QuestObjectiveDto
                    {
                        QuestId = Convert.ToInt16(chunk["VNUM"][0][1]),
                        FirstData = Convert.ToInt32(line[1]),
                        SecondData = line[2] == "-1" ? (int?)null : Convert.ToInt32(line[2]),
                        ThirdData = line[3] == "-1" ? (int?)null : Convert.ToInt32(line[3]),
                        FourthData = line[4] == "-1" ? (int?)null : Convert.ToInt32(line[4]),
                        Position = (byte)objectivsDtos.Count,
                        QuestObjectiveId = Guid.NewGuid()
                    });
                }
            }
            return objectivsDtos;
        }
    }
}
