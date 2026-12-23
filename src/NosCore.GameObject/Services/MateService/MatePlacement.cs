//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Map;
using System.Collections.Generic;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.MateService
{
    public static class MatePlacement
    {
        // Tried in order: the first walkable square wins.
        private static readonly (short X, short Y)[] Offsets =
            [(1, 1), (-1, 1), (1, -1), (-1, -1), (1, 0), (-1, 0), (0, 1), (0, -1)];

        public static List<(Mate Mate, short X, short Y)> Arrange(short ownerX, short ownerY, Map.Map map,
            IEnumerable<Mate> mates)
        {
            var taken = new HashSet<(short, short)>();
            var placed = new List<(Mate, short, short)>();
            foreach (var mate in mates)
            {
                var spot = Free(ownerX, ownerY, map, taken);
                placed.Add((mate, spot.X, spot.Y));
                taken.Add(spot);
            }

            return placed;
        }

        // A mate coming out on its own keeps clear of the squares its teammates already stand on.
        public static (short X, short Y) Beside(PlayerComponentBundle owner, Map.Map map, Mate? mate = null)
        {
            var taken = new HashSet<(short, short)>();
            foreach (var other in owner.Mates.Values)
            {
                if (other != mate && other.Entity is { } entity)
                {
                    taken.Add((entity.PositionX, entity.PositionY));
                }
            }

            return Free(owner.PositionX, owner.PositionY, map, taken);
        }

        // A mate that never stood in the Miniland gets a spot in its open middle.
        public static (short X, short Y) MinilandSpot(Mate mate, Map.Map map, IRandomProvider random)
        {
            if ((mate.MapX != 0 || mate.MapY != 0) && map.IsWalkable(mate.MapX, mate.MapY))
            {
                return (mate.MapX, mate.MapY);
            }

            if (map.RandomWalkableCell(random, 5, 3, 11, 11) is { } cell)
            {
                (mate.MapX, mate.MapY) = cell;
                return cell;
            }

            return (mate.MapX, mate.MapY);
        }

        private static (short X, short Y) Free(short ownerX, short ownerY, Map.Map map,
            HashSet<(short, short)> taken)
        {
            foreach (var offset in Offsets)
            {
                var x = (short)(ownerX + offset.X);
                var y = (short)(ownerY + offset.Y);
                if (!taken.Contains((x, y)) && map.IsWalkable(x, y))
                {
                    return (x, y);
                }
            }

            return (ownerX, ownerY);
        }
    }
}
