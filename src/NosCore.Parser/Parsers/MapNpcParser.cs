//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Entities;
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
    // Map NPCs come only from the capture, so a stored row it no longer yields is
    // removed with its shops, teleports and recipes; the NPC's own row is
    // brought in line with the capture.
    public class MapNpcParser(IDao<MapNpcDto, int> mapNpcDao, IDao<NpcMonsterDto, short> npcMonsterDao, IDao<NpcTalkDto, short> npcTalkDao,
        IDao<ShopDto, int> shopDao, IDao<ShopItemDto, int> shopItemDao, IDao<ShopSkillDto, int> shopSkillDao,
        IDao<TeleporterDto, short> teleporterDao, IDao<RecipeDto, short> recipeDao, IDao<RecipeItemDto, short> recipeItemDao,
        ILogger<MapNpcParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertMapNpcsAsync(input.Packets);

        // Packet traces number the NPCs standing on a map up to five digits (the soulstones are
        // 40673 and 40712, the arena's NPCs 54047 to 54050); player shops, pets and time-space NPCs the
        // server spawns take six or seven, or have an owner.
        private const long LastMapNpcId = 99999;

        public async Task InsertMapNpcsAsync(IReadOnlyList<IPacket> packets)
        {
            var npcmonsterdb = (await npcMonsterDao.LoadAllAsync()).ToDictionary(n => n.NpcMonsterVNum);
            var stored = (await mapNpcDao.LoadAllAsync()).ToDictionary(s => s.MapNpcId);
            short map = 0;
            var npcs = new List<MapNpcDto>();
            var npcTalks = (await npcTalkDao.LoadAllAsync()).ToDictionary(s => s.DialogId, s => s);
            var walking = WalkingNpcs(packets);
            foreach (var packet in packets)
            {
                if (ShownMaps.Follow(packet, ref map))
                {
                    continue;
                }

                if (packet is not InPacket { VisualType: VisualType.Npc, VisualId: <= LastMapNpcId, InNonPlayerSubPacket: { Owner: null or <= 0 } npc } inPacket
                    || !short.TryParse(inPacket.VNum, out var vnum) || !npcmonsterdb.TryGetValue(vnum, out var npcMonster))
                {
                    continue;
                }

                var npctest = new MapNpcDto
                {
                    MapX = inPacket.PositionX,
                    MapY = inPacket.PositionY,
                    MapId = map,
                    VNum = vnum,
                    MapNpcId = (int)inPacket.VisualId,
                    Effect = npcMonster.EffectIdConstantly,
                    EffectDelay = 4750,
                    IsMoving = npcMonster.CanWalk && walking.Contains((map, inPacket.VisualId)),
                    Direction = inPacket.Direction ?? 0,
                    Dialog = npcTalks.ContainsKey(npc.Dialog) ? npc.Dialog : null,
                    IsSitting = npc.IsSitting,
                    IsDisabled = false
                };

                if (npcs.Any(i => i.MapNpcId == npctest.MapNpcId))
                {
                    continue;
                }

                npcs.Add(npctest);
            }

            if (npcs.Count > 0)
            {
                var ids = npcs.Select(s => s.MapNpcId).ToHashSet();
                await DeleteCopiesAsync(stored.Keys.Where(id => !ids.Contains(id)).ToList());
            }

            var changed = npcs.Where(s => !stored.TryGetValue(s.MapNpcId, out var row) || !Fields(row).Equals(Fields(s))).ToList();
            // Another recording can give a merchant's id to a different NPC. Retire the old shop
            // before overwriting its owner, even when none of the new stock matches the catalog.
            var reassigned = changed.Where(s => stored.TryGetValue(s.MapNpcId, out var previous)
                && !SameMerchant(previous, s, stored.Values, npcs)).Select(s => s.MapNpcId).ToList();
            if (reassigned.Count > 0)
            {
                await CapturedRows.DeleteShopsAsync(shopDao, shopItemDao, shopSkillDao,
                    await shopDao.Where(s => reassigned.Contains(s.MapNpcId)).Select(s => s.ShopId).ToListAsync());
            }

            await mapNpcDao.TryInsertOrUpdateAsync(changed).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.NPCS_PARSED], changed.Count);
        }

        // An NPC whose type can walk may still keep to its spot, as stall keepers do: only the
        // ones the capture shows walking wander.
        private static HashSet<(short Map, long Id)> WalkingNpcs(IReadOnlyList<IPacket> packets)
        {
            var walking = new HashSet<(short, long)>();
            short map = 0;
            foreach (var packet in packets)
            {
                if (!ShownMaps.Follow(packet, ref map) && packet is MovePacket { VisualType: VisualType.Npc } move)
                {
                    walking.Add((map, move.VisualEntityId));
                }
            }

            return walking;
        }

        private static bool SameMerchant(MapNpcDto previous, MapNpcDto current,
            IEnumerable<MapNpcDto> stored, IEnumerable<MapNpcDto> captured)
        {
            static bool SameKind(MapNpcDto left, MapNpcDto right) =>
                (left.MapId, left.VNum, left.Dialog) == (right.MapId, right.VNum, right.Dialog);

            if (!SameKind(previous, current))
            {
                return false;
            }

            var distance = CaptureSessions.Distance(previous.MapX, previous.MapY, current.MapX, current.MapY);
            if (distance == 0)
            {
                return true;
            }

            // A walking NPC can move between recordings. Another NPC as close in either
            // recording makes the id alone insufficient to tell whose stock this was.
            bool Competes(MapNpcDto other, MapNpcDto target) => other.MapNpcId != target.MapNpcId
                && SameKind(other, target)
                && CaptureSessions.Distance(other.MapX, other.MapY, target.MapX, target.MapY) <= distance;

            return (previous.IsMoving || current.IsMoving) && distance <= CaptureSessions.WanderReach
                && !stored.Any(s => Competes(s, current)) && !captured.Any(s => Competes(s, previous));
        }

        private static object Fields(MapNpcDto npc) => (npc.MapId, npc.VNum, npc.MapX, npc.MapY, npc.Effect, npc.EffectDelay,
            npc.IsMoving, npc.Direction, npc.Dialog, npc.IsSitting, npc.IsDisabled);

        private async Task DeleteCopiesAsync(List<int> copies)
        {
            if (copies.Count == 0)
            {
                return;
            }

            await CapturedRows.DeleteShopsAsync(shopDao, shopItemDao, shopSkillDao,
                await shopDao.Where(s => copies.Contains(s.MapNpcId)).Select(s => s.ShopId).ToListAsync());
            await teleporterDao.TryDeleteAsync(await teleporterDao.Where(s => copies.Contains(s.MapNpcId)).Select(s => s.TeleporterId).ToListAsync()).OrThrowAsync();
            await CapturedRows.DeleteRecipesAsync(recipeDao, recipeItemDao,
                await recipeDao.Where(s => s.MapNpcId != null && copies.Contains(s.MapNpcId.Value)).Select(s => s.RecipeId).ToListAsync());
            await mapNpcDao.TryDeleteAsync(copies).OrThrowAsync();
        }
    }
}
