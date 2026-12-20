//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers.Generic;
using NosCore.Shared.I18N;

namespace NosCore.Parser.Parsers
{
    // team.dat rows below 1000 are the NosMate team blessings; the rows from 1000 on are the
    // Celestial Spire ranking prizes, which nothing hands out yet.
    public class TeamBlessingParser(IDao<CardDto, short> cardDao, IDao<NpcMonsterDto, short> npcMonsterDao,
        IDao<TeamBlessingDto, short> teamBlessingDao, IDao<TeamBlessingMemberDto, int> teamBlessingMemberDao,
        ILoggerFactory loggerFactory, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertTeamBlessingsAsync(input.Folder);

        private const short FirstPrizeRow = 1000;
        private readonly ILogger<TeamBlessingParser> _logger = loggerFactory.CreateLogger<TeamBlessingParser>();
        private readonly string _fileTeamDat = $"{Path.DirectorySeparatorChar}team.dat";

        public FluentParserBuilder<TeamRow> BuildParser(string folder)
        {
            return FluentParserBuilder<TeamRow>.Create(folder + _fileTeamDat, "#=======", 0)
                .Field(x => x.Id, "VNUM", 0, 1, description: "Row id")
                .Field(x => x.Members, chunk => Enumerable.Range(1, 4)
                        .Select(i => Convert.ToInt16(chunk["TARGET"][0][i]))
                        .Where(vnum => vnum > 0)
                        .ToArray(),
                    [("TARGET", 0, 1), ("TARGET", 0, 2), ("TARGET", 0, 3), ("TARGET", 0, 4)],
                    description: "Blessing: the NosMates of the team. Prize: the items handed out")
                .Field(x => x.Scope, chunk => (TeamBlessingScope)Convert.ToByte(chunk["BUFF"][0][2]),
                    [("BUFF", 0, 2)], description: "Blessing: 0 everywhere, 1 in the Celestial Spire only")
                .Field(x => x.Target, chunk => (TeamBlessingTarget)Convert.ToByte(chunk["BUFF"][0][3]),
                    [("BUFF", 0, 3)], description: "Blessing: 0 everyone, 1 the character, 2 the pet, 3 the partner, 4 the pet and the partner")
                .Field(x => x.CardId, chunk => Convert.ToInt16(chunk["BUFF"][0][4]),
                    [("BUFF", 0, 4)], description: "Blessing: the card granted")
                .Doc("BUFF", 1, "slot", "Blessing: a slot number, 0 on every row. Prize: the BUFF columns are the amounts of the TARGET items")
                .Doc("TITLE", 1, "name", "Name key in _code_{lang}_team.txt")
                .Doc("DESC", 1, "description", "Description key; prizes have none");
        }

        public async Task InsertTeamBlessingsAsync(string folder)
        {
            var rows = await BuildParser(folder).Build(loggerFactory, logLanguage).GetDtosAsync();
            var cards = (await cardDao.LoadAllAsync()).Select(c => c.CardId).ToHashSet();
            var monsters = (await npcMonsterDao.LoadAllAsync()).Select(m => m.NpcMonsterVNum).ToHashSet();
            var blessings = rows
                .Where(r => r.Id < FirstPrizeRow && cards.Contains(r.CardId) && r.Members.Length > 0 && r.Members.All(monsters.Contains))
                .OrderBy(r => r.Id)
                .ToList();

            await teamBlessingDao.TryInsertOrUpdateAsync(blessings.Select(r => new TeamBlessingDto
            {
                TeamBlessingId = r.Id,
                CardId = r.CardId,
                Scope = r.Scope,
                Target = r.Target,
            }).ToList()).OrThrowAsync();
            await teamBlessingMemberDao.TryInsertOrUpdateAsync(blessings.SelectMany(r => r.Members.Select((vnum, i) => new TeamBlessingMemberDto
            {
                TeamBlessingMemberId = r.Id * 10 + i,
                TeamBlessingId = r.Id,
                NpcMonsterVNum = vnum,
            })).ToList()).OrThrowAsync();
            _logger.LogInformation(logLanguage[LogLanguageKey.TEAM_BLESSINGS_PARSED], blessings.Count);
        }

        public class TeamRow
        {
            public short Id { get; set; }

            public short[] Members { get; set; } = [];

            public TeamBlessingScope Scope { get; set; }

            public TeamBlessingTarget Target { get; set; }

            public short CardId { get; set; }
        }
    }
}
