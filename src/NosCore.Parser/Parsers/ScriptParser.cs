//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class ScriptParser(IDao<ScriptDto, Guid> scriptDao, IDao<ScriptRunRewardDto, Guid> scriptRunRewardDao,
        IDao<ItemDto, short> itemDao, IDao<SkillDto, short> skillDao,
        ILogger<ScriptParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertScriptsAsync(input.Folder);

        //script {ScriptId}	
        //{ScriptStepId}	{StepType} {Argument}
        private readonly string _fileCardDat = $"{Path.DirectorySeparatorChar}tutorial.dat";

        public async Task InsertScriptsAsync(string folder)
        {
            var stored = (await scriptDao.LoadAllAsync()).ToDictionary(s => (s.ScriptId, s.ScriptStepId), s => s.Id);
            using var stream = new StreamReader(folder + _fileCardDat, Encoding.Default);
            var scripts = new List<ScriptDto>();
            string? line;
            byte scriptId = 0;
            while ((line = await stream.ReadLineAsync()) != null)
            {
                var split = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (line.StartsWith("#"))
                {
                    continue;
                }
                if (split.Length > 1 && split[0] == "script")
                {
                    scriptId = Convert.ToByte(split[1]);
                }
                else if (split.Length > 1 && short.TryParse(split[0], out var stepId))
                {
                    var argument = split.ElementAtOrDefault(2);
                    var canParse = short.TryParse(argument, out var argument1);
                    var stringArgument = !canParse ? argument : null;
                    var teleport = split[1] == "run" && canParse && ScriptRunTeleports.All.TryGetValue(argument1, out var destination)
                        ? destination
                        : ((short MapId, short X, short Y)?)null;
                    scripts.Add(new ScriptDto()
                    {
                        Id = stored.TryGetValue((scriptId, stepId), out var id) ? id : Guid.NewGuid(),
                        ScriptStepId = stepId,
                        StepType = split[1],
                        StringArgument = stringArgument,
                        Argument1 = canParse ? argument1 : (short?)null,
                        Argument2 = split.Length > 3 && short.TryParse(split[3], out var argument2) ? argument2 : (short?)null,
                        Argument3 = split.Length > 4 && short.TryParse(split[4], out var argument3) ? argument3 : (short?)null,
                        TeleportMapId = teleport?.MapId,
                        TeleportX = teleport?.X,
                        TeleportY = teleport?.Y,
                        ScriptId = scriptId
                    });
                }
            }

            await scriptDao.TryInsertOrUpdateAsync(scripts).OrThrowAsync();
            await InsertRunRewardsAsync(scripts);
            logger.LogInformation(logLanguage[LogLanguageKey.SCRIPTS_PARSED], scripts.Count);
        }

        private async Task InsertRunRewardsAsync(List<ScriptDto> scripts)
        {
            var stored = (await scriptRunRewardDao.LoadAllAsync()).ToDictionary(r => (r.ScriptId, r.Order), r => r.Id);
            var items = (await itemDao.LoadAllAsync()).Select(i => i.VNum).ToHashSet();
            var skills = (await skillDao.LoadAllAsync()).Select(s => s.SkillVNum).ToHashSet();
            var rewards = new List<ScriptRunRewardDto>();
            foreach (var step in scripts.Where(s => s.StepType == "run" && s.Argument1 is { } run && ScriptRunRewards.All.ContainsKey(run)))
            {
                var lines = ScriptRunRewards.All[step.Argument1 ?? 0];
                if (lines.Any(l => (l.ItemVNum is { } item && !items.Contains(item)) || (l.SkillVNum is { } skill && !skills.Contains(skill))))
                {
                    continue;
                }

                rewards.AddRange(lines.Select((line, order) => new ScriptRunRewardDto
                {
                    Id = stored.TryGetValue((step.Id, (byte)order), out var id) ? id : Guid.NewGuid(),
                    ScriptId = step.Id,
                    Order = (byte)order,
                    SkillVNum = line.SkillVNum,
                    ItemVNum = line.ItemVNum,
                    Amount = line.Amount,
                    Rare = line.Rare,
                    Upgrade = line.Upgrade,
                    Level = line.Level,
                    JobLevel = line.JobLevel,
                    Line = line.Line,
                    Notice = line.Notice,
                }));
            }

            if (rewards.Count > 0)
            {
                await scriptRunRewardDao.TryInsertOrUpdateAsync(rewards).OrThrowAsync();
            }
        }
    }
}
