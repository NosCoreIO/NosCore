//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    // Nothing in the client's data tells which NPCs come back anywhere on the map, such as Tart Hapendam's
    // quest Guard (2674): only a capture that saw one die and return twice does.
    public static class RoamingNpcs
    {
        // Two returns of an ordinary walker, each up to 5 cells from home on an axis, are at most 10 apart.
        private const int OrdinaryReturns = 10;

        public static HashSet<(short Map, string? VNum, long Id)> Find(IEnumerable<IPacket> packets)
        {
            var roaming = new HashSet<(short, string?, long)>();
            var returns = new Dictionary<(string? VNum, long Id), (short X, short Y)>();
            var dead = new HashSet<long>();
            short map = 0;
            foreach (var packet in packets)
            {
                if (ShownMaps.Follow(packet, ref map))
                {
                    dead.Clear();
                    returns.Clear();
                    continue;
                }

                switch (packet)
                {
                    case DiePacket { VisualType: VisualType.Npc } die:
                        dead.Add(die.VisualId);
                        break;
                    // One shown again without having died was only out of sight, and may have walked meanwhile.
                    // A pet revives beside its owner, wherever that is.
                    case InPacket { VisualType: VisualType.Npc, InNonPlayerSubPacket.Owner: null or <= 0 } back when dead.Remove(back.VisualId):
                        var key = (back.VNum, back.VisualId);
                        if (returns.TryGetValue(key, out var last)
                            && Math.Max(Math.Abs(last.X - back.PositionX), Math.Abs(last.Y - back.PositionY)) > OrdinaryReturns)
                        {
                            roaming.Add((map, back.VNum, back.VisualId));
                        }

                        returns[key] = (back.PositionX, back.PositionY);
                        break;
                }
            }

            return roaming;
        }
    }
}
