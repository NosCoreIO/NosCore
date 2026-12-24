//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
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
    public class MapParser(IDao<MapDto, short> mapDao, ILoggerFactory loggerFactory, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertOrUpdateMapsAsync(input.Folder, input.Packets);

        // startMapId endMapId worldMap worldMapIndex name, then a DATA line holding the world region.
        // One line names every map from startMapId to endMapId.

        private readonly ILogger<MapParser> _logger = loggerFactory.CreateLogger<MapParser>();
        private const short NosVille = 1;
        private readonly string _fileMapIdDat = $"{Path.DirectorySeparatorChar}MapIDData.dat";
        private readonly string _folderMap = $"{Path.DirectorySeparatorChar}map";

        public async Task<List<MapDto>> ParseDatAsync(string folder)
        {
            using var stream = new StreamReader(folder + _fileMapIdDat, Encoding.Default);
            var content = await stream.ReadToEndAsync();
            var maps = new Dictionary<short, MapDto>();
            foreach (var line in content.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                var columns = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (columns.Length < 5 || !short.TryParse(columns[0], out var start) || !short.TryParse(columns[1], out var end))
                {
                    continue;
                }

                for (int mapId = start; mapId <= end; mapId++)
                {
                    maps.TryAdd((short)mapId, new MapDto { MapId = (short)mapId, NameI18NKey = columns[4] });
                }
            }

            return maps.Values.ToList();
        }

        public async Task InsertOrUpdateMapsAsync(string folder, IReadOnlyList<IPacket> packets)
        {
            var dictionaryId = await ParseDatAsync(folder);
            var folderMap = folder + _folderMap;
            var atByMap = packets.OfType<AtPacket>()
                .GroupBy(x => x.MapId)
                .ToDictionary(x => x.Key, x => x.OrderBy(a => a.MapType == MapType.TimeSpace).First());
            var maps = new DirectoryInfo(folderMap).GetFiles().Select(file => new MapDto
            {
                NameI18NKey = dictionaryId.FirstOrDefault(s => s.MapId == int.Parse(file.Name))?.NameI18NKey ?? string.Empty,
                Music = atByMap.TryGetValue(short.Parse(file.Name), out var at) ? at.Music : 0,
                // A time-space room is a kind of instance, which MapInstance reports itself, not a kind of map.
                MapType = at is { MapType: not MapType.TimeSpace } ? at.MapType : MapType.Normal,
                MapId = short.Parse(file.Name),
                Data = File.ReadAllBytes(file.FullName),
                ShopAllowed = short.Parse(file.Name) == 147,
                AllowsSignposts = short.Parse(file.Name) == NosVille,
                Arena = MapArenas.ByMapId.GetValueOrDefault(short.Parse(file.Name), ArenaType.None)
            }).ToList();

            // A map the server shows on another map's grid is a copy of the grid under its own id, so it holds
            // its own NPCs while the client draws the grid. Where the map also has a file, the client never
            // loads it there: what stands on the map was recorded on the grid.
            var files = maps.ToDictionary(m => m.MapId);
            var fileData = maps.ToDictionary(m => m.MapId, m => m.Data);
            foreach (var (shown, grid) in ShownMaps.Grids(packets))
            {
                if (!files.TryGetValue(grid.MapId, out var gridMap) || !fileData.TryGetValue(grid.MapId, out var gridData))
                {
                    continue;
                }

                if (files.TryGetValue(shown, out var file))
                {
                    file.GridMapId = grid.MapId;
                    file.Data = gridData;
                    file.Music = grid.Music;
                    continue;
                }

                maps.Add(new MapDto
                {
                    NameI18NKey = dictionaryId.FirstOrDefault(s => s.MapId == shown)?.NameI18NKey ?? string.Empty,
                    Music = grid.Music,
                    MapType = gridMap.MapType,
                    MapId = shown,
                    GridMapId = grid.MapId,
                    Data = gridData,
                    Arena = ArenaType.None
                });
            }

            foreach (var (shown, (gridMapId, music)) in ShownMaps.Known)
            {
                if (maps.Any(m => m.MapId == shown) || !files.TryGetValue(gridMapId, out var gridMap))
                {
                    continue;
                }

                maps.Add(new MapDto
                {
                    NameI18NKey = dictionaryId.FirstOrDefault(s => s.MapId == shown)?.NameI18NKey ?? string.Empty,
                    Music = music,
                    MapType = gridMap.MapType,
                    MapId = shown,
                    GridMapId = gridMapId,
                    Data = gridMap.Data,
                    Arena = ArenaType.None
                });
            }

            foreach (var map in maps)
            {
                (map.MinimumHeroLevel, map.MaximumHeroLevel) = MapChampionLevels.Of(map.MapId);
            }

            await mapDao.TryInsertOrUpdateAsync(maps).OrThrowAsync();
            _logger.LogInformation(logLanguage[LogLanguageKey.MAPS_PARSED], maps.Count);
        }
    }
}
