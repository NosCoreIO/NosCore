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
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class MapMonsterParser(IDao<MapMonsterDto, int> mapMonsterDao, IDao<NpcMonsterDto, short> npcMonsterDao,
        ILogger<MapMonsterParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertMapMonsterAsync(input.Packets);

        public async Task InsertMapMonsterAsync(IReadOnlyList<IPacket> packets)
        {
            short map = 0;
            var monsters = new Dictionary<int, MapMonsterDto>();
            var hurt = new HashSet<int>();
            var stored = (await mapMonsterDao.LoadAllAsync()).ToDictionary(s => s.MapMonsterId);
            var npcMonsterdb = (await npcMonsterDao.LoadAllAsync()).ToDictionary(n => n.NpcMonsterVNum);

            foreach (var packet in packets)
            {
                if (ShownMaps.Follow(packet, ref map))
                {
                    continue;
                }

                if (packet is not InPacket { VisualType: VisualType.Monster, VisualId: <= 20000, InNonPlayerSubPacket: { } sub } inPacket
                    || !short.TryParse(inPacket.VNum, out var vnum) || !npcMonsterdb.ContainsKey(vnum))
                {
                    continue;
                }

                var monster = new MapMonsterDto
                {
                    MapId = map,
                    VNum = vnum,
                    MapMonsterId = (int)inPacket.VisualId,
                    MapX = inPacket.PositionX,
                    MapY = inPacket.PositionY,
                    Direction = inPacket.Direction ?? 0,
                    Dialog = sub.Dialog > 0 ? sub.Dialog : null,
                    IsDisabled = false
                };

                // A hurt monster was drawn away from its place, so the first sighting of it unhurt replaces that one.
                var isHurt = sub.InAliveSubPacket is { Hp: < 100 };
                if (monsters.TryGetValue(monster.MapMonsterId, out var seen))
                {
                    if (isHurt || (seen.MapId, seen.VNum) != (monster.MapId, monster.VNum) || !hurt.Remove(monster.MapMonsterId))
                    {
                        continue;
                    }
                }
                else if (isHurt)
                {
                    hurt.Add(monster.MapMonsterId);
                }

                monsters[monster.MapMonsterId] = monster;
            }

            // The capture is the only source of map monsters, so a stored row it no longer yields is a copy
            // an earlier import made.
            if (monsters.Count > 0)
            {
                await mapMonsterDao.TryDeleteAsync(stored.Keys.Where(id => !monsters.ContainsKey(id)).ToList()).OrThrowAsync();
            }

            var changed = monsters.Values.Where(s => !stored.TryGetValue(s.MapMonsterId, out var row)
                || (row.MapId, row.VNum, row.MapX, row.MapY, row.Direction, row.Dialog, row.IsDisabled) != (s.MapId, s.VNum, s.MapX, s.MapY, s.Direction, s.Dialog, s.IsDisabled)).ToList();
            await mapMonsterDao.TryInsertOrUpdateAsync(changed).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.MONSTERS_PARSED], changed.Count);
        }
    }
}
