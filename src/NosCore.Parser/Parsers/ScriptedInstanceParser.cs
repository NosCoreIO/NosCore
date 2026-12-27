//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class ScriptedInstanceParser(ILogger<ScriptedInstanceParser> logger,
        IDao<MapDto, short> mapDao, IDao<ScriptedInstanceDto, short> scriptedInstanceDao,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertScriptedInstancesAsync(input.Packets);

        private static readonly PortalType[] RaidPortals =
            [PortalType.Raid, PortalType.BlueRaid, PortalType.DarkRaid];

        public async Task InsertScriptedInstancesAsync(IReadOnlyList<IPacket> packets)
        {
            var maps = (await mapDao.LoadAllAsync()).Select(s => s.MapId).ToHashSet();
            var stored = (await scriptedInstanceDao.LoadAllAsync())
                .ToDictionary(s => (s.MapId, s.PositionX, s.PositionY), s => s);
            var seen = new HashSet<(short, short, short)>();
            var found = new List<ScriptedInstanceDto>();
            short currentMap = 0;

            foreach (var packet in packets)
            {
                if (ShownMaps.Follow(packet, ref currentMap))
                {
                    continue;
                }

                switch (packet)
                {
                    case WpPacket wp:
                        Collect(new ScriptedInstanceDto
                        {
                            MapId = currentMap,
                            PositionX = wp.PositionX,
                            PositionY = wp.PositionY,
                            Type = ScriptedInstanceType.TimeSpace,
                            TimeSpaceId = wp.ScriptedInstanceId,
                            IsHeroic = ((byte)wp.PortalType & 8) != 0,
                            LevelMinimum = wp.LevelMinimum,
                            LevelMaximum = wp.LevelMaximum,
                            Script = $"timespace-{wp.ScriptedInstanceId:00}"
                        }, $"timespace-{wp.ScriptedInstanceId}");
                        continue;

                    case GpPacket gp when RaidPortals.Contains(gp.PortalType):
                        Collect(new ScriptedInstanceDto
                        {
                            MapId = currentMap,
                            PositionX = gp.SourceX,
                            PositionY = gp.SourceY,
                            Type = ScriptedInstanceType.Raid
                        });
                        continue;
                }
            }

            foreach (var ((mapId, x, y), _) in RaidGateScripts.All)
            {
                Collect(new ScriptedInstanceDto { MapId = mapId, PositionX = x, PositionY = y, Type = ScriptedInstanceType.Raid });
            }

            // The capture and the gate list are the only sources of entrances, so a stored one neither yields was put on the
            // wrong map or cell by an earlier import.
            if (packets.Count > 0)
            {
                await scriptedInstanceDao.TryDeleteAsync(stored.Values.Where(s => !seen.Contains((s.MapId, s.PositionX, s.PositionY)))
                    .Select(s => s.ScriptedInstanceId).ToList()).OrThrowAsync();
            }

            await scriptedInstanceDao.TryInsertOrUpdateAsync(found).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.TIMESPACES_PARSED], found.Count);
            return;

            // An entrance a previous import pointed at the unpadded script name moves to the new one.
            void Collect(ScriptedInstanceDto entrance, string? unpaddedScript = null)
            {
                if (!maps.Contains(entrance.MapId))
                {
                    return;
                }

                var key = (entrance.MapId, entrance.PositionX, entrance.PositionY);

                if (!seen.Add(key))
                {
                    return;
                }

                if (stored.TryGetValue(key, out var existing))
                {
                    entrance.ScriptedInstanceId = existing.ScriptedInstanceId;
                    entrance.Script = existing.Script is { } kept && kept != unpaddedScript ? kept : entrance.Script;
                }

                if (entrance.Type == ScriptedInstanceType.Raid && RaidGateScripts.All.TryGetValue(key, out var script))
                {
                    entrance.Script = script;
                }

                found.Add(entrance);
            }
        }
    }
}
