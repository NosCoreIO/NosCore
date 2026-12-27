//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.I18N;

namespace NosCore.Parser.Parsers
{
    // A teleport is captured as the n_run the player sent to the NPC followed by the at packet of the
    // map they arrived on; the option index is the n_run type. An NPC that carries players across its
    // own map answers its talk with a bar whose follow-up names the destination cell.
    public class TeleporterParser(IDao<TeleporterDto, short> teleporterDao, IDao<MapNpcDto, int> mapNpcDao,
        IDao<NpcTalkButtonDto, Guid> npcTalkButtonDao, ILogger<TeleporterParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertTeleportersAsync(input.Packets);

        public static readonly IReadOnlySet<NrunRunnerType> TeleportRunners = new HashSet<NrunRunnerType>
        {
            NrunRunnerType.Teleport,
            NrunRunnerType.TeleportActV,
            NrunRunnerType.GoToWeddingGazebo,
            NrunRunnerType.GoToGlacerusCave,
            NrunRunnerType.GoToForgottenArchipelago,
            NrunRunnerType.ReturnFromMortazDesert,
            NrunRunnerType.ReturnFromGlacernon,
            NrunRunnerType.GoToGrenigasTemple,
            NrunRunnerType.GoToTartHapendam,
            NrunRunnerType.ReturnFromTartHapendam,
            NrunRunnerType.GoToShip,
            NrunRunnerType.GoToAncelloansWill,
            NrunRunnerType.GoToCylloan,
            NrunRunnerType.TravelToMap,
            NrunRunnerType.MoveToMap,
            NrunRunnerType.GoToNextDimension,
            NrunRunnerType.EnterLandOfLife,
            NrunRunnerType.EnterAdvancedLandOfLife,
            NrunRunnerType.EnterExpertLandOfLife,
            NrunRunnerType.EnterCelestialSpireGroundFloor,
        };

        // Menus whose option is the destination map id: a landing elsewhere answered another request.
        public static readonly IReadOnlySet<NrunRunnerType> MapIdRunners = new HashSet<NrunRunnerType>
        {
            NrunRunnerType.TravelToMap,
            NrunRunnerType.MoveToMap,
            NrunRunnerType.GoToNextDimension,
        };

        // Menus whose option names one place whatever NPC offers it, as their buttons say ("To Western Krem").
        public static readonly IReadOnlySet<NrunRunnerType> SharedDestinationRunners = new HashSet<NrunRunnerType>
        {
            NrunRunnerType.Teleport,
            NrunRunnerType.TeleportActV,
        };

        public async Task InsertTeleportersAsync(IReadOnlyList<IPacket> packets)
        {
            var npcs = (await mapNpcDao.LoadAllAsync()).ToDictionary(s => s.MapNpcId);
            var stored = await teleporterDao.LoadAllAsync();
            var captured = new Dictionary<(int MapNpcId, NrunRunnerType? Runner, short Index), TeleporterDto>();
            (int MapNpcId, NrunRunnerType? Runner, short Index)? pending = null;

            foreach (var packet in packets)
            {
                if (packet is DelayPacket { Type: DelayPacketType.Button, Packet: GuriMapTeleporterPacket guri }
                    && npcs.TryGetValue((int)guri.NpcId, out var stone))
                {
                    captured.TryAdd((stone.MapNpcId, null, 0), new TeleporterDto
                    {
                        MapNpcId = stone.MapNpcId,
                        MapId = stone.MapId,
                        MapX = guri.DestinationX,
                        MapY = guri.DestinationY,
                        Type = TeleporterType.TeleporterOnMapAfterBar,
                    });
                    continue;
                }

                if (packet is NrunPacket nrun)
                {
                    pending = TeleportRunners.Contains(nrun.Runner) && nrun is { Type: { } index, VisualId: { } npcId }
                        && npcs.ContainsKey((int)npcId) ? ((int)npcId, nrun.Runner, index) : null;
                    continue;
                }

                if (packet is not AtPacket at || pending == null)
                {
                    continue;
                }

                var key = pending.Value;
                pending = null;
                var landing = key.Runner is { } trip && SharedDestinationRunners.Contains(trip) && TownPlaces.All.TryGetValue(at.MapId, out var town)
                    ? town
                    : (X: at.PositionX, Y: at.PositionY);
                if (captured.ContainsKey(key) || (key.Runner is { } runner && MapIdRunners.Contains(runner) && at.MapId != key.Index))
                {
                    continue;
                }

                captured[key] = new TeleporterDto
                {
                    MapNpcId = key.MapNpcId,
                    Runner = key.Runner,
                    Index = key.Index,
                    MapId = at.MapId,
                    MapX = landing.X,
                    MapY = landing.Y,
                    Type = at.MapId == npcs[key.MapNpcId].MapId ? TeleporterType.TeleporterOnMap : TeleporterType.Teleporter,
                };
            }

            // The same NPC was often recorded under several ids, and only one of them was used for a
            // given option, so its copies take the destinations it has. A stone's bar is its own: only
            // the copies standing where it stands take its destination.
            foreach (var group in npcs.Values.GroupBy(s => (s.MapId, s.VNum, s.Dialog)))
            {
                var inGroup = captured.Where(t => group.Any(n => n.MapNpcId == t.Key.MapNpcId)).ToList();
                foreach (var npc in group)
                {
                    var known = inGroup
                        .Where(t => t.Key.Runner != null || (npcs[t.Key.MapNpcId].MapX, npcs[t.Key.MapNpcId].MapY) == (npc.MapX, npc.MapY))
                        .GroupBy(t => (t.Key.Runner, t.Key.Index)).Select(g => g.First()).ToList();
                    foreach (var (key, teleporter) in known.Where(t => !captured.ContainsKey((npc.MapNpcId, t.Key.Runner, t.Key.Index))))
                    {
                        captured[(npc.MapNpcId, key.Runner, key.Index)] = new TeleporterDto
                        {
                            MapNpcId = npc.MapNpcId,
                            Runner = teleporter.Runner,
                            Index = teleporter.Index,
                            MapId = teleporter.MapId,
                            MapX = teleporter.MapX,
                            MapY = teleporter.MapY,
                            Type = teleporter.Type,
                        };
                    }
                }
            }

            // An option nobody took at one NPC leads where the same option took the player at another.
            var taken = captured.Values.Where(t => t.Runner is { } r && SharedDestinationRunners.Contains(r))
                .OrderBy(t => t.MapNpcId).GroupBy(t => (t.Runner, t.Index)).ToDictionary(g => g.Key, g => g.First());
            var offered = (await npcTalkButtonDao.LoadAllAsync())
                .Where(b => b.Runner is { } r && SharedDestinationRunners.Contains(r))
                .ToLookup(b => b.DialogId, b => (b.Runner, Index: b.Argument));
            foreach (var npc in npcs.Values)
            {
                foreach (var option in offered[npc.Dialog ?? -1].Distinct())
                {
                    if (captured.ContainsKey((npc.MapNpcId, option.Runner, option.Index)) || !taken.TryGetValue(option, out var known))
                    {
                        continue;
                    }

                    captured[(npc.MapNpcId, option.Runner, option.Index)] = new TeleporterDto
                    {
                        MapNpcId = npc.MapNpcId,
                        Runner = option.Runner,
                        Index = option.Index,
                        MapId = known.MapId,
                        MapX = known.MapX,
                        MapY = known.MapY,
                        Type = known.MapId == npc.MapId ? TeleporterType.TeleporterOnMap : TeleporterType.Teleporter,
                    };
                }
            }

            // The capture holds every destination of the NPCs it shows; a destination stored before its
            // runner was recorded takes the runner it was captured under.
            var capturedNpcs = CaptureSessions.NpcIds(packets);
            var teleporters = new List<TeleporterDto>();
            var kept = new HashSet<short>();
            foreach (var teleporter in captured.Values)
            {
                var dialog = npcs[teleporter.MapNpcId].Dialog;
                (teleporter.Fare, teleporter.FareItemVNum) = TeleporterFares.Of(teleporter.Runner, teleporter.Index, dialog);
                teleporter.MinimumHeroLevel = TeleporterFares.MinimumHeroLevel(teleporter.Runner, dialog);
                teleporter.ArrivalMessage = TeleporterFares.ArrivalMessage(teleporter.Runner);
                var row = stored.FirstOrDefault(s => !kept.Contains(s.TeleporterId) && s.MapNpcId == teleporter.MapNpcId && s.Runner == teleporter.Runner && s.Index == teleporter.Index)
                    ?? stored.FirstOrDefault(s => !kept.Contains(s.TeleporterId) && s.MapNpcId == teleporter.MapNpcId && s.Runner == null && s.Index == teleporter.Index);
                if (row == null)
                {
                    teleporters.Add(teleporter);
                    continue;
                }

                kept.Add(row.TeleporterId);
                if ((row.Runner, row.MapId, row.MapX, row.MapY, row.Type, row.Fare, row.FareItemVNum, row.MinimumHeroLevel, row.ArrivalMessage)
                    != (teleporter.Runner, teleporter.MapId, teleporter.MapX, teleporter.MapY, teleporter.Type, teleporter.Fare, teleporter.FareItemVNum, teleporter.MinimumHeroLevel, teleporter.ArrivalMessage))
                {
                    row.ArrivalMessage = teleporter.ArrivalMessage;
                    row.MinimumHeroLevel = teleporter.MinimumHeroLevel;
                    row.Fare = teleporter.Fare;
                    row.FareItemVNum = teleporter.FareItemVNum;
                    row.Runner = teleporter.Runner;
                    row.MapId = teleporter.MapId;
                    row.MapX = teleporter.MapX;
                    row.MapY = teleporter.MapY;
                    row.Type = teleporter.Type;
                    teleporters.Add(row);
                }
            }

            await teleporterDao.TryDeleteAsync(stored
                .Where(s => capturedNpcs.Contains(s.MapNpcId) && !kept.Contains(s.TeleporterId))
                .Select(s => s.TeleporterId).ToList()).OrThrowAsync();
            await teleporterDao.TryInsertOrUpdateAsync(teleporters).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.TELEPORTERS_PARSED], teleporters.Count);
        }
    }
}
