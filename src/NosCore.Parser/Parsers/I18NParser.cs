//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.Enumerations;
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
    public class I18NParser<TDto, TPk>(IDao<TDto, TPk> dao, ILogger<I18NParser<TDto, TPk>> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    where TDto : II18NDto, new()
    where TPk : struct
    {
        private string I18NTextFileName(string textfilename, RegionType region)
        {
            var regioncode = region.ToString().ToLower();
            regioncode = regioncode == "en" ? "uk" : regioncode == "cs" ? "cz" : regioncode;
            return string.Format(textfilename, regioncode);
        }

        public async Task InsertI18NAsync(string file, LogLanguageKey logLanguageKey)
        {
            var stored = (await dao.LoadAllAsync()).ToDictionary(x => (x.Key, x.RegionType));

            await Task.WhenAll(((RegionType[])Enum.GetValues(typeof(RegionType))).Select(async region =>
            {
                var dtos = new List<TDto>();
                var seen = new HashSet<string>();
                try
                {
                    using var stream = new StreamReader(I18NTextFileName(file, region),
                        Encoding.Default);
                    var lines = (await stream.ReadToEndAsync()).Split(
                        new[] { "\r\n", "\r", "\n" },
                        StringSplitOptions.None
                    );
                    foreach (var line in lines)
                    {
                        var currentLine = line.Split('\t');
                        if (currentLine.Length <= 1 || !seen.Add(currentLine[0]))
                        {
                            continue;
                        }

                        var text = currentLine[1];
                        if (!stored.TryGetValue((currentLine[0], region), out var row))
                        {
                            dtos.Add(new TDto()
                            {
                                Key = currentLine[0],
                                RegionType = region,
                                Text = text,
                            });
                        }
                        else if (row.Text != text)
                        {
                            row.Text = text;
                            dtos.Add(row);
                        }
                    }
                    await dao.TryInsertOrUpdateAsync(dtos).OrThrowAsync();

                    logger.LogInformation(
                        logLanguage[logLanguageKey],
                        dtos.Count,
                        region);
                }
                catch (FileNotFoundException)
                {
                    logger.LogWarning(logLanguage[LogLanguageKey.LANGUAGE_MISSING], I18NTextFileName(file, region));
                }
            }));
        }
    }
}
