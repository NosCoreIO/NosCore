//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers

{
    public class MapTypeMapParser(IDao<MapTypeMapDto, short> mapTypeMapDao, IDao<MapDto, short> mapDao) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertMapTypeMapsAsync();

        public async Task InsertMapTypeMapsAsync()
        {
            var maptypemaps = new List<MapTypeMapDto>();
            var typed = new HashSet<(short, MapTypeType)>();
            var mapTypeId = MapTypeType.Act1;
            var mapsdb = await mapDao.LoadAllAsync();
            var maptypemapdb = await mapTypeMapDao.LoadAllAsync();
            // Every stored map, not a fixed range: some map types are on ids far above 300 (the Oasis towers 2615-2620).
            foreach (var i in mapsdb.Select(s => (int)s.MapId).Order())
            {
                var objectset = false;
                if ((i < 3) || ((i > 48) && (i < 53)) || ((i > 67) && (i < 76)) || (i == 102) || (i == 264) ||
                    ((i > 103) && (i < 105))
                    || ((i > 144) && (i < 149)))
                {
                    // "act1"
                    mapTypeId = MapTypeType.Act1;
                    objectset = true;
                }
                else if (((i > 19) && (i < 34)) || ((i > 52) && (i < 68)) || ((i > 84) && (i < 101)))
                {
                    // "act2"
                    mapTypeId = MapTypeType.Act2;
                    objectset = true;
                }
                else if (((i > 40) && (i < 45)) || ((i > 45) && (i < 48)) || ((i > 99) && (i < 102)) ||
                    ((i > 104) && (i < 128)))
                {
                    // "act3"
                    mapTypeId = MapTypeType.Act3;
                    objectset = true;
                }
                else if (i == 260)
                {
                    // "act3.2"
                    mapTypeId = MapTypeType.Act32;
                    objectset = true;
                }
                else if (((i > 129) && (i <= 134)) || (i == 135) || (i == 137) || (i == 139) || (i == 141) ||
                    ((i > 150) && (i < 153)))
                {
                    // "act4"
                    mapTypeId = MapTypeType.Act4;
                    objectset = true;
                }
                else if (i == 153)
                {
                    // "act4.2"
                    mapTypeId = MapTypeType.Act42;
                    objectset = true;
                }
                else if (((i > 169) && (i < 205)) || i is 2536 or 2553 or 2556 or 2567 or 2587 or 2590)
                {
                    // "act5.1", with the caves and paths that open off the desert
                    mapTypeId = MapTypeType.Act51;
                    objectset = true;
                }
                else if ((i > 204) && (i < 221))
                {
                    // "act5.2"
                    mapTypeId = MapTypeType.Act52;
                    objectset = true;
                }
                else if (((i > 227) && (i < 241)) || i is 2600 or 2601 or 2603 or 2604)
                {
                    mapTypeId = MapTypeType.Act61;
                    objectset = true;
                }
                else if (((i > 240) && (i < 251)) || (i == 299))
                {
                    // "act6.2"
                    mapTypeId = MapTypeType.Act62;
                    objectset = true;
                }
                else if (((i > 260) && (i < 264)) || ((i > 2612) && (i < 2621)))
                {
                    // "Oasis"
                    mapTypeId = MapTypeType.Oasis;
                    objectset = true;
                }
                else if (i == 103)
                {
                    // "Comet plain"
                    mapTypeId = MapTypeType.CometPlain;
                    objectset = true;
                }
                else if (i == 6)
                {
                    // "Mine1"
                    mapTypeId = MapTypeType.Mine1;
                    objectset = true;
                }
                else if ((i > 6) && (i < 9))
                {
                    // "Mine2"
                    mapTypeId = MapTypeType.Mine2;
                    objectset = true;
                }
                else if (i == 3)
                {
                    // "Meadown of mine"
                    mapTypeId = MapTypeType.MeadowOfMine;
                    objectset = true;
                }
                else if (i == 4)
                {
                    // "Sunny plain"
                    mapTypeId = MapTypeType.SunnyPlain;
                    objectset = true;
                }
                else if (i == 5)
                {
                    // "Fernon"
                    mapTypeId = MapTypeType.Fernon;
                    objectset = true;
                }
                else if (((i > 9) && (i < 19)) || ((i > 79) && (i < 85)))
                {
                    // "FernonF"
                    mapTypeId = MapTypeType.FernonF;
                    objectset = true;
                }
                else if ((i > 75) && (i < 79))
                {
                    // "Cliff"
                    mapTypeId = MapTypeType.Cliff;
                    objectset = true;
                }
                else if (i == 150)
                {
                    // "Land of the dead"
                    mapTypeId = MapTypeType.LandOfTheDead;
                    objectset = true;
                }
                else if (i == 138)
                {
                    // "Cleft of Darkness"
                    mapTypeId = MapTypeType.CleftOfDarkness;
                    objectset = true;
                }
                else if (((i > 2629) && (i < 2639)) || ((i > 2639) && (i < 2642)))
                {
                    // Act 7: the field maps of Moritius. Its harbours, ships and villages have no monsters to loot.
                    mapTypeId = MapTypeType.Act7;
                    objectset = true;
                }
                else if ((i > 2643) && (i < 2649))
                {
                    // "Celestial Spire" floors 1-5
                    mapTypeId = MapTypeType.CelestialSpire;
                    objectset = true;
                }

                else if (i > 2699 && i < 2724)
                {
                    // Act 8: Dragonveil and its surroundings.
                    mapTypeId = MapTypeType.Act8;
                    objectset = true;
                }
                else if (i > 2749 && i < 2759)
                {
                    mapTypeId = MapTypeType.LandOfLife;
                    objectset = true;
                }
                else if ((i > 264) && (i < 284))
                {
                    // Act 9: the invaded Western Mine, its laboratories and the Undercity.
                    mapTypeId = MapTypeType.Act9;
                    objectset = true;
                }
                else if ((i > 292) && (i < 308))
                {
                    // Act 10: Dimensio's Lab, the five dimensions, the rifts and Nezarun's Fortress.
                    // The Abyssal maps (284-289) and the caves 290-292 are left out: nothing places them yet.
                    mapTypeId = MapTypeType.Act10;
                    objectset = true;
                }

                if (objectset)
                {
                    Add(i, mapTypeId);
                }

                // Heaven's Gate and Hell's Gate, with the ruins behind them, are Act 6.1 maps whose monsters also drop their side's loot.
                if (i is > 228 and < 233 or 237 or 238 or 2600 or 2601)
                {
                    Add(i, MapTypeType.Act61A);
                }
                else if (i is > 232 and < 237 or 239 or 240 or 2603 or 2604)
                {
                    Add(i, MapTypeType.Act61D);
                }

                // The citadels are Act 4 maps that also belong to one faction.
                if (i == 130)
                {
                    Add(i, MapTypeType.CitadelAngel);
                }
                else if (i == 131)
                {
                    Add(i, MapTypeType.CitadelDemon);
                }
            }

            var stale = maptypemapdb.Where(s => !typed.Contains((s.MapId, s.MapTypeId))).Select(s => s.MapTypeMapId).ToList();
            if (stale.Count > 0)
            {
                await mapTypeMapDao.TryDeleteAsync(stale).OrThrowAsync();
            }

            IEnumerable<MapTypeMapDto> mapDtos = maptypemaps;
            await mapTypeMapDao.TryInsertOrUpdateAsync(mapDtos).OrThrowAsync();

            void Add(int mapId, MapTypeType type)
            {
                typed.Add(((short)mapId, type));
                if (mapsdb.Any(s => s.MapId == mapId)
                    && !maptypemapdb.Any(s => s.MapId == mapId && s.MapTypeId == type))
                {
                    maptypemaps.Add(new MapTypeMapDto { MapId = (short)mapId, MapTypeId = type });
                }
            }
        }
    }
}
