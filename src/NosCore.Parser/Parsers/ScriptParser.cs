//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Dao;
using NosCore.Dao.Interfaces;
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
    public class ScriptParser(IDao<ScriptDto, Guid> scriptDao, ILogger<ScriptParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertScriptsAsync(input.Folder);

        //script {ScriptId}	
        //{ScriptStepId}	{StepType} {Argument}
        private readonly string _fileCardDat = $"{Path.DirectorySeparatorChar}tutorial.dat";

        public async Task InsertScriptsAsync(string folder)
        {
            var stored = scriptDao.LoadAll().ToDictionary(s => (s.ScriptId, s.ScriptStepId), s => s.Id);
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
                else if (split.Length > 2)
                {
                    var stepId = Convert.ToInt16(split[0]);
                    var canParse = short.TryParse(split[2], out var argument1);
                    var stringArgument = !canParse ? split[2] : null;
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
            logger.LogInformation(logLanguage[LogLanguageKey.SCRIPTS_PARSED], scripts.Count);
        }
    }
}
