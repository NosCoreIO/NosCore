//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    //VNUM	{ground}
    //LEVEL	{minimum}	{maximum}
    //MAPT	{maps}
    //MAP	{index}	{map vnum}
    //POST	{map index}	{spots}
    //POS	{map index}	{spot index}	{x}	{y}	{direction}
    //ITEMT	{fish}
    //ITEM	{index}	{item vnum}	{chance out of 10 000}
    //BASICT	{extras}
    //BASIC	{index}	{item vnum}	{chance out of 100 000}
    public class FishingParser(IDao<FishDto, short> fishDao, IDao<FishingGroundDto, short> groundDao, IDao<FishingSpotDto, short> spotDao,
        IDao<FishingCatchDto, short> catchDao, IDao<MapDto, short> mapDao, ILogger<FishingParser> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        private const string FishDat = "fish.dat";
        private const string ItemDat = "Item.dat";
        private const int ChancePerFishPoint = 10;

        public Task ImportAsync(ImportInput input) => InsertFishingAsync(input.Folder);

        public async Task InsertFishingAsync(string folder)
        {
            var grounds = new List<FishingGroundDto>();
            var catches = new List<FishingCatchDto>();
            var spots = new List<(short GroundId, short MapId, short X, short Y)>();
            var maps = new Dictionary<int, short>();
            foreach (var line in await ReadAsync(folder, FishDat))
            {
                switch (line[0])
                {
                    case "VNUM":
                        maps.Clear();
                        grounds.Add(new FishingGroundDto { FishingGroundId = Short(line[1]), TitleVNum = Fishing.GroundTitles[Short(line[1])] });
                        break;
                    case "LEVEL":
                        grounds[^1].LevelMinimum = (byte)Short(line[1]);
                        grounds[^1].LevelMaximum = (byte)Short(line[2]);
                        break;
                    case "MAP":
                        maps[Short(line[1])] = Short(line[2]);
                        break;
                    case "POS":
                        spots.Add((grounds[^1].FishingGroundId, maps[Short(line[1])], Short(line[3]), Short(line[4])));
                        break;
                    case "ITEM":
                        AddCatch(line, ChancePerFishPoint, isExtra: false);
                        break;
                    case "BASIC":
                        AddCatch(line, 1, isExtra: true);
                        break;
                }
            }

            var known = (await mapDao.LoadAllAsync()).Select(map => map.MapId).ToHashSet();
            var spotRows = spots.Where(spot => known.Contains(spot.MapId)).DistinctBy(spot => (spot.MapId, spot.X, spot.Y))
                .Select((spot, index) => new FishingSpotDto
                {
                    FishingSpotId = (short)(index + 1),
                    FishingGroundId = spot.GroundId,
                    MapId = spot.MapId,
                    MapX = spot.X,
                    MapY = spot.Y,
                }).ToList();

            await spotDao.TryDeleteAsync((await spotDao.LoadAllAsync()).Select(spot => spot.FishingSpotId).ToList()).OrThrowAsync();
            await catchDao.TryDeleteAsync((await catchDao.LoadAllAsync()).Select(row => row.FishingCatchId).ToList()).OrThrowAsync();
            var fish = await ReadFishAsync(folder, catches.Where(row => !row.IsExtra).Select(row => row.ItemVNum).ToHashSet());
            await fishDao.TryInsertOrUpdateAsync(fish).OrThrowAsync();
            await groundDao.TryInsertOrUpdateAsync(grounds).OrThrowAsync();
            await spotDao.TryInsertOrUpdateAsync(spotRows).OrThrowAsync();
            await catchDao.TryInsertOrUpdateAsync(catches).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.FISHING_PARSED], fish.Count, spotRows.Count);

            void AddCatch(string[] line, int scale, bool isExtra) => catches.Add(new FishingCatchDto
            {
                FishingCatchId = (short)(catches.Count + 1),
                FishingGroundId = grounds[^1].FishingGroundId,
                ItemVNum = Short(line[2]),
                Chance = Short(line[3]) * scale,
                IsExtra = isExtra,
            });
        }

        // A fish's DATA line starts with its row in the fish log; the third value is its grade.
        private static async Task<List<FishDto>> ReadFishAsync(string folder, HashSet<short> caught)
        {
            var fish = new List<FishDto>();
            short vNum = 0;
            foreach (var line in await ReadAsync(folder, ItemDat))
            {
                if (line[0] == "VNUM")
                {
                    vNum = Short(line[1]);
                }
                else if (line[0] == "DATA" && caught.Contains(vNum))
                {
                    var grade = Fishing.Grades[Short(line[3])];
                    fish.Add(new FishDto
                    {
                        ItemVNum = vNum,
                        LogIndex = (byte)Short(line[1]),
                        IsLegendary = grade.IsLegendary,
                        MinimumSize = grade.MinimumSize,
                        MaximumSize = grade.MaximumSize,
                        JobExperience = grade.JobExperience,
                    });
                }
            }

            return fish;
        }

        private static async Task<List<string[]>> ReadAsync(string folder, string file) =>
            (await File.ReadAllTextAsync(Path.Combine(folder, file), Encoding.Latin1))
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Split('\t', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Where(line => line.Length > 1 && !line[0].StartsWith('#'))
                .ToList();

        private static short Short(string value) => short.Parse(value, CultureInfo.InvariantCulture);
    }
}
