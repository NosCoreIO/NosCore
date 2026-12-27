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
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class PortalParser(ILogger<PortalParser> logger, IDao<MapDto, short> mapDao, IDao<PortalDto, int> portalDao, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertPortalsAsync(input.Packets);

        private readonly List<PortalDto> _listPortals2 = new();
        private List<PortalDto> _listPortals1 = new();

        public async Task InsertPortalsAsync(IReadOnlyList<IPacket> packets)
        {
            var portalsdb = await portalDao.LoadAllAsync();
            var maps = await mapDao.LoadAllAsync();
            short map = 0;
            var portals = new List<PortalDto>();
            var lodPortal = new PortalDto
            {
                SourceMapId = 150,
                SourceX = 172,
                SourceY = 171,
                DestinationMapId = 98,
                Type = PortalType.MapPortal,
                DestinationX = 6,
                DestinationY = 36,
                IsDisabled = false
            };
            portals.Add(lodPortal);

            var minilandPortal = new PortalDto
            {
                SourceMapId = 20001,
                SourceX = 3,
                SourceY = 8,
                DestinationMapId = 1,
                Type = PortalType.MapPortal,
                DestinationX = 48,
                DestinationY = 132,
                IsDisabled = false
            };

            portals.Add(minilandPortal);

            // A miniland entrance leads to the miniland of whoever walks in, so the server
            // only takes its position and the miniland map from here.
            foreach (var minilandEntrance in new[]
            {
                new PortalDto { SourceMapId = 1, SourceX = 48, SourceY = 132 },
                new PortalDto { SourceMapId = 145, SourceX = 9, SourceY = 171 },
                new PortalDto { SourceMapId = 2628, SourceX = 60, SourceY = 120 },
            }.Where(s => maps.Any(m => m.MapId == s.SourceMapId)))
            {
                minilandEntrance.DestinationMapId = 20001;
                minilandEntrance.DestinationX = 5;
                minilandEntrance.DestinationY = 8;
                minilandEntrance.Type = PortalType.Miniland;
                portals.Add(minilandEntrance);
            }

            var weddingPortal = new PortalDto
            {
                SourceMapId = 2586,
                SourceX = 34,
                SourceY = 54,
                DestinationMapId = 145,
                Type = PortalType.MapPortal,
                DestinationX = 61,
                DestinationY = 165,
                IsDisabled = false
            };
            portals.Add(weddingPortal);

            var glacerusCavernPortal = new PortalDto
            {
                SourceMapId = 2587,
                SourceX = 42,
                SourceY = 3,
                DestinationMapId = 189,
                Type = PortalType.MapPortal,
                DestinationX = 48,
                DestinationY = 156,
                IsDisabled = false
            };
            portals.Add(glacerusCavernPortal);

            // Dragon Cavern Path opens off Volcano Gate.
            foreach (var dragonCavernPortal in new[]
                     {
                         new PortalDto
                         {
                             SourceMapId = 179, SourceX = 153, SourceY = 100, DestinationMapId = 2567,
                             DestinationX = 16, DestinationY = 37, Type = PortalType.MapPortal
                         },
                         new PortalDto
                         {
                             SourceMapId = 2567, SourceX = 16, SourceY = 37, DestinationMapId = 179,
                             DestinationX = 153, DestinationY = 100, Type = PortalType.MapPortal
                         },
                     })
            {
                if (maps.Any(s => s.MapId == dragonCavernPortal.SourceMapId) && maps.Any(s => s.MapId == dragonCavernPortal.DestinationMapId))
                {
                    portals.Add(dragonCavernPortal);
                }
            }

            // The way up to the wolves' cave in Eastern Krem stays on its map, so nothing pairs with it. It comes out on
            // the ledge in front of the cave, where Master Wolf's quest 6338 sends the player.
            if (maps.Any(s => s.MapId == 21))
            {
                portals.Add(new PortalDto
                {
                    SourceMapId = 21, SourceX = 96, SourceY = 150, DestinationMapId = 21,
                    DestinationX = 77, DestinationY = 153, Type = PortalType.MapPortal
                });
            }

            // The arenas and the soulstone rooms are entered through an NPC, so no portal of the capture
            // pairs with their way out. The Grey Soulstone's room (2112) is left by its portal to Fir
            // Forest, which lands next to the Mysterious Soulstone.
            foreach (var arenaExit in new[]
                     {
                         new PortalDto
                         {
                             SourceMapId = 2107, SourceX = 11, SourceY = 5, DestinationMapId = 4,
                             DestinationX = 213, DestinationY = 111, Type = PortalType.MapPortal
                         },
                         new PortalDto
                         {
                             SourceMapId = 2112, SourceX = 11, SourceY = 5, DestinationMapId = 46,
                             DestinationX = 11, DestinationY = 43, Type = PortalType.MapPortal
                         },
                         new PortalDto
                         {
                             SourceMapId = 2006, SourceX = 37, SourceY = 15, DestinationMapId = 1,
                             DestinationX = 50, DestinationY = 66, Type = PortalType.MapPortal
                         },
                         new PortalDto
                         {
                             SourceMapId = 2106, SourceX = 38, SourceY = 3, DestinationMapId = 1,
                             DestinationX = 50, DestinationY = 66, Type = PortalType.MapPortal
                         },
                     })
            {
                if (maps.Any(s => s.MapId == arenaExit.SourceMapId))
                {
                    portals.Add(arenaExit);
                }
            }

            var grids = SharedGrids(packets, maps);
            var lastShown = new Dictionary<(short, short, short, short), int>();
            var shown = 0;
            foreach (var packet in packets)
            {
                if (ShownMaps.Follow(packet, ref map))
                {
                    map = grids.GetValueOrDefault(map, map);
                    continue;
                }

                if (packet is not GpPacket gp)
                {
                    continue;
                }

                var portal = new PortalDto
                {
                    SourceMapId = map,
                    SourceX = gp.SourceX,
                    SourceY = gp.SourceY,
                    DestinationMapId = grids.GetValueOrDefault(gp.MapId, gp.MapId),
                    Type = gp.PortalType,
                    DestinationX = -1,
                    DestinationY = -1,
                    IsDisabled = false
                };
                lastShown[Way(portal)] = shown++;

                if (_listPortals1.Any(s =>
                        (s.SourceMapId == map) && (s.SourceX == portal.SourceX) && (s.SourceY == portal.SourceY)
                        && (s.DestinationMapId == portal.DestinationMapId))
                    || portal.DestinationMapId == portal.SourceMapId
                    || maps.All(s => s.MapId != portal.SourceMapId)
                    || maps.All(s => s.MapId != portal.DestinationMapId))
                {
                    // Portal already in list
                    continue;
                }

                _listPortals1.Add(portal);
            }

            _listPortals1 = _listPortals1.OrderBy(s => s.SourceMapId).ThenBy(s => s.DestinationMapId)
                .ThenBy(s => s.SourceY).ThenBy(s => s.SourceX).ToList();
            foreach (var portal in _listPortals1)
            {
                var p = _listPortals1.Except(_listPortals2).FirstOrDefault(s =>
                    (s.SourceMapId == portal.DestinationMapId) && (s.DestinationMapId == portal.SourceMapId));
                if (p == null)
                {
                    continue;
                }

                portal.DestinationX = p.SourceX;
                portal.DestinationY = p.SourceY;
                p.DestinationY = portal.SourceY;
                p.DestinationX = portal.SourceX;
                _listPortals2.Add(p);
                _listPortals2.Add(portal);
            }

            // A cell leads to one place: when the game moved it, such as the way from Heaven's Gate to its ruins, the
            // last visit shows where it leads now.
            portals.AddRange(_listPortals2.GroupBy(p => (p.SourceMapId, p.SourceX, p.SourceY))
                .Select(sameCell => sameCell.MaxBy(p => lastShown[Way(p)])).OfType<PortalDto>());
            portals = portals.DistinctBy(Way).ToList();

            // A stored portal this import no longer yields is removed, such as one stored before its destination had a
            // map of its own, or one leading to the map it is shown on, and so is a second copy of the same portal.
            var yielded = portals.Select(Way).ToHashSet();
            var gone = portalsdb.GroupBy(Way).SelectMany(same => same.Skip(yielded.Contains(same.Key) ? 1 : 0)).ToList();
            if (gone.Count > 0)
            {
                await portalDao.TryDeleteAsync(gone.Select(s => s.PortalId).ToList()).OrThrowAsync();
                portalsdb = portalsdb.Except(gone).ToList();
            }

            var changed = new List<PortalDto>();
            foreach (var portal in portals)
            {
                var stored = portalsdb.FirstOrDefault(s => Way(s) == Way(portal));
                if (stored != null)
                {
                    if ((stored.DestinationX, stored.DestinationY, stored.Type, stored.IsDisabled)
                        == (portal.DestinationX, portal.DestinationY, portal.Type, portal.IsDisabled))
                    {
                        continue;
                    }

                    portal.PortalId = stored.PortalId;
                }

                changed.Add(portal);
            }

            await portalDao.TryInsertOrUpdateAsync(changed).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.PORTALS_PARSED], changed.Count);
        }

        private static (short, short, short, short) Way(PortalDto portal) =>
            (portal.SourceMapId, portal.SourceX, portal.SourceY, portal.DestinationMapId);

        // A map shown on another map's grid, such as Sunny Meadows' hidden chicken place (2110 on grid
        // 2104), is its own map once the map import has given it a row. Without one, its portals stand on
        // the grid and portals into it lead there.
        private static Dictionary<short, short> SharedGrids(IEnumerable<IPacket> packets, List<MapDto> maps)
        {
            var known = maps.Select(m => m.MapId).ToHashSet();
            return ShownMaps.Grids(packets).Where(g => !known.Contains(g.Key))
                .ToDictionary(g => g.Key, g => g.Value.MapId);
        }
    }
}
