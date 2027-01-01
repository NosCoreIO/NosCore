//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.Parser.Parsers
{
    // packet.txt joins captures from several sessions, and the game numbers its NPCs and monsters
    // afresh in each, so one NPC shows up under a new id per session, and an id of one session can
    // belong to another NPC in the next. Ids of the same kind of NPC or monster first seen on the same
    // cell of the same map, or close by and never on screen together, are one entity.
    public static class CaptureSessions
    {
        private const long UnknownNpc = -1;
        private const int WanderReach = 8;

        private readonly record struct Sighting(VisualType Type, short Map, string? VNum, long Id);

        private sealed record KeptEntity(long Id, short X, short Y, HashSet<int> Visits);

        // The NPCs the capture shows, whose shops, teleports and recipes the capture owns.
        public static HashSet<int> NpcIds(IEnumerable<IPacket> packets) => packets.OfType<InPacket>()
            .Where(s => s.VisualType == VisualType.Npc).Select(s => (int)s.VisualId).ToHashSet();

        public static void MergeRepeatedEntities(List<IPacket> packets)
        {
            var sightings = new Dictionary<InPacket, Sighting>(ReferenceEqualityComparer.Instance);
            var firstCells = new Dictionary<Sighting, (short X, short Y)>();
            var visits = new Dictionary<Sighting, HashSet<int>>();
            var dialogSightings = new Dictionary<(short Map, long Dialog), List<Sighting>>();
            short map = 0;
            var visit = 0;
            foreach (var packet in packets)
            {
                if (ShownMaps.Follow(packet, ref map))
                {
                    visit += packet is AtPacket ? 1 : 0;
                    continue;
                }

                switch (packet)
                {
                    case InPacket { VisualType: VisualType.Npc or VisualType.Monster } entity:
                        var sighting = new Sighting(entity.VisualType, map, entity.VNum, entity.VisualId);
                        sightings[entity] = sighting;
                        firstCells.TryAdd(sighting, (entity.PositionX, entity.PositionY));
                        (visits.TryGetValue(sighting, out var seen) ? seen : visits[sighting] = []).Add(visit);
                        if (entity is { VisualType: VisualType.Npc, InNonPlayerSubPacket.Dialog: > 0 and var dialog })
                        {
                            (dialogSightings.TryGetValue((map, dialog), out var same) ? same : dialogSightings[(map, dialog)] = []).Add(sighting);
                        }

                        break;
                }
            }

            var roaming = RoamingNpcs.Find(packets);
            var roamingKinds = firstCells.Keys.Where(s => s.Type == VisualType.Npc && roaming.Contains((s.Map, s.VNum, s.Id)))
                .Select(s => (s.Type, s.Map, s.VNum)).ToHashSet();
            var entities = firstCells.GroupBy(c => (c.Key.Type, c.Key.Map, c.Key.VNum, c.Value.X, c.Value.Y), c => c.Key).ToList();
            var demand = entities.SelectMany(e => e.Select(s => (s.Type, s.Id))).CountBy(s => s).ToDictionary();
            var used = firstCells.Keys.Select(s => (s.Type, s.Id)).ToHashSet();
            var ids = new Dictionary<Sighting, long>();
            var taken = new HashSet<(VisualType Type, long Id)>();
            var keptByKind = new Dictionary<(VisualType Type, short Map, string? VNum), List<KeptEntity>>();
            long nextId = 1;
            foreach (var entity in entities)
            {
                var type = entity.Key.Type;
                foreach (var sighting in entity)
                {
                    demand[(type, sighting.Id)]--;
                }

                // One of its kind kept close by that is never on screen with it is the same NPC or monster,
                // met again in another session after it walked. One that comes back anywhere can be any distance away.
                var kind = (type, entity.Key.Map, entity.Key.VNum);
                var entityVisits = entity.SelectMany(s => visits[s]).ToHashSet();
                var same = keptByKind.TryGetValue(kind, out var near)
                    ? near.Where(k => (roamingKinds.Contains(kind) || Distance(k, entity.Key.X, entity.Key.Y) <= WanderReach) && !k.Visits.Overlaps(entityVisits))
                        .MinBy(k => Distance(k, entity.Key.X, entity.Key.Y))
                    : null;
                if (same == null)
                {
                    // An id another entity can still want goes to it; an entity left without a free id gets a new one.
                    var id = entity.Select(e => e.Id).Where(c => !taken.Contains((type, c)))
                        .OrderBy(c => demand[(type, c)]).Select(c => (long?)c).FirstOrDefault();
                    if (id == null)
                    {
                        while (used.Contains((type, nextId)))
                        {
                            nextId++;
                        }

                        id = nextId;
                        used.Add((type, nextId));
                    }

                    taken.Add((type, id.Value));
                    same = new KeptEntity(id.Value, entity.Key.X, entity.Key.Y, []);
                    (near ?? (keptByKind[kind] = [])).Add(same);
                }

                same.Visits.UnionWith(entityVisits);
                foreach (var sighting in entity)
                {
                    ids[sighting] = same.Id;
                }
            }

            // A packet about an NPC can come before the capture shows it, so it falls back to the first
            // entity seen under that id on the map.
            var currentIds = new Dictionary<(VisualType Type, short Map, long Id), long>();
            foreach (var sighting in firstCells.Keys.Reverse().Where(ids.ContainsKey))
            {
                currentIds[(sighting.Type, sighting.Map, sighting.Id)] = ids[sighting];
            }

            // An NPC talked to in a session that never showed it is the one on the map with the dialog it
            // opened, when that dialog belongs to one kind of NPC there.
            var npcsByDialog = dialogSightings
                .Where(d => d.Value.Select(s => s.VNum).Distinct().Count() == 1 && d.Value.Any(ids.ContainsKey))
                .ToDictionary(d => d.Key, d => d.Value.Where(ids.ContainsKey).Min(s => ids[s]));
            // A capture can name the wrong map for what follows, so failing that, the id and the dialog
            // together name the NPC when one NPC of the capture was shown under both.
            var npcsByIdAndDialog = dialogSightings
                .SelectMany(d => d.Value.Where(ids.ContainsKey).Select(s => (Key: (s.Id, d.Key.Dialog), Kept: ids[s])))
                .GroupBy(s => s.Key, s => s.Kept)
                .Where(g => g.Distinct().Count() == 1)
                .ToDictionary(g => g.Key, g => g.First());
            var dialogsByNpc = dialogSightings
                .SelectMany(d => d.Value.Where(ids.ContainsKey).Select(s => (Kept: ids[s], d.Key.Dialog)))
                .ToLookup(s => s.Kept, s => s.Dialog);
            // Only the dialog open right now counts: the capture was stitched together by hand in places,
            // and a talk can name an NPC other than the one whose dialog was opened before it.
            (long Npc, long Dialog)? opened = null;

            // The id can be the one another session gave to a different NPC, which the opened dialog tells.
            bool TalksAsAnother(VisualType type, long id, long merged) =>
                type == VisualType.Npc && opened is { } open && open.Npc == id && dialogsByNpc.Contains(merged)
                && !dialogsByNpc[merged].Contains(open.Dialog) && npcsByDialog.ContainsKey((map, open.Dialog));

            long Resolve(VisualType type, long id) =>
                currentIds.TryGetValue((type, map, id), out var merged) && !TalksAsAnother(type, id, merged) ? merged
                : type != VisualType.Npc ? id
                : opened is not { } open || open.Npc != id ? UnknownNpc
                : npcsByDialog.TryGetValue((map, open.Dialog), out var talked) ? talked
                : npcsByIdAndDialog.TryGetValue((id, open.Dialog), out var named) ? named
                : UnknownNpc;

            map = 0;
            foreach (var packet in packets)
            {
                if (ShownMaps.Follow(packet, ref map))
                {
                    opened = null;
                    continue;
                }

                switch (packet)
                {
                    case InPacket entity when sightings.TryGetValue(entity, out var sighting) && ids.TryGetValue(sighting, out var kept):
                        currentIds[(entity.VisualType, map, entity.VisualId)] = kept;
                        entity.VisualId = kept;
                        break;
                    case NpcReqPacket { Type: VisualType.Npc } request:
                        opened = request.Data is { } dialog ? (request.TargetId, dialog) : opened?.Npc == request.TargetId ? opened : null;
                        break;
                    case EffectPacket effect:
                        effect.VisualEntityId = Resolve(effect.EffectType, effect.VisualEntityId);
                        break;
                    case ShopPacket shop:
                        shop.VisualId = Resolve(shop.VisualType, shop.VisualId);
                        break;
                    case ShoppingPacket shopping:
                        shopping.VisualId = Resolve(shopping.VisualType, shopping.VisualId);
                        break;
                    case NInvPacket inventory:
                        inventory.VisualId = Resolve(inventory.VisualType, inventory.VisualId);
                        break;
                    case NrunPacket { VisualType: { } type, VisualId: { } id } run:
                        run.VisualId = Resolve(type, id);
                        break;
                    // Stones of one kind share their dialog, so only a stone the session showed names its bar.
                    case DelayPacket { Packet: GuriMapTeleporterPacket stone }:
                        stone.NpcId = currentIds.TryGetValue((VisualType.Npc, map, stone.NpcId), out var shown) ? shown : UnknownNpc;
                        break;
                    case MovePacket { VisualType: VisualType.Npc } move
                        when currentIds.TryGetValue((VisualType.Npc, map, move.VisualEntityId), out var walker):
                        move.VisualEntityId = walker;
                        break;
                    case DiePacket { VisualType: VisualType.Npc } die
                        when currentIds.TryGetValue((VisualType.Npc, map, die.VisualId), out var dead):
                        die.VisualId = dead;
                        break;
                }
            }

        }

        private static int Distance(KeptEntity kept, short x, short y) => Math.Abs(kept.X - x) + Math.Abs(kept.Y - y);
    }
}
