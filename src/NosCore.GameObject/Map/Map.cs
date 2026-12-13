//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.PathFinder.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Map
{
    public class Map : MapDto, IMapGrid
    {
        private short _width;

        private short _height;

        public short Width
        {
            get
            {
                if (_width == 0)
                {
                    _width = BitConverter.ToInt16(Data.AsSpan().Slice(0, 2).ToArray(), 0);
                }

                return _width;
            }
        }

        public short Height
        {
            get
            {
                if (_height == 0)
                {
                    _height = BitConverter.ToInt16(Data.AsSpan().Slice(2, 2).ToArray(), 0);
                }

                return _height;
            }
        }

        public byte this[short x, short y] => Data.AsSpan().Slice(4 + y * Width + x, 1)[0];

        // An idle step is one or two cells from where the walker stands. Once it is WanderReach
        // cells or more from home it only steps closer, so it drifts around home without leaving.
        private const int WanderStep = 2;
        private const int WanderReach = 3;

        // The furthest an idle walker gets from home: one full step past WanderReach.
        public const int WanderLimit = WanderReach + WanderStep - 1;

        public bool TryWanderStep(ref short x, ref short y, short homeX, short homeY, IRandomProvider random)
        {
            var fromHome = Math.Max(Math.Abs(x - homeX), Math.Abs(y - homeY));
            var cells = new List<(short X, short Y)>();
            for (var dy = -WanderStep; dy <= WanderStep; dy++)
            {
                for (var dx = -WanderStep; dx <= WanderStep; dx++)
                {
                    var cell = ((short)(x + dx), (short)(y + dy));
                    if ((dx == 0 && dy == 0)
                        || fromHome >= WanderReach && Math.Max(Math.Abs(cell.Item1 - homeX), Math.Abs(cell.Item2 - homeY)) >= fromHome)
                    {
                        continue;
                    }

                    cells.Add(cell);
                }
            }

            foreach (var cell in cells.OrderBy(_ => random.Next(0, int.MaxValue)))
            {
                if (!IsWalkable(cell.X, cell.Y) || IsBlockedZone(x, y, cell.X, cell.Y))
                {
                    continue;
                }

                x = cell.X;
                y = cell.Y;
                return true;
            }

            return false;
        }

        public bool IsBlockedZone(short firstX, short firstY, short mapX, short mapY)
        {
            var posX = (short)Math.Abs(mapX - firstX);
            var posY = (short)Math.Abs(mapY - firstY);

            var positiveX = mapX > firstX;
            var positiveY = mapY > firstY;

            for (var i = 0; i <= posX; i++)
            {
                if (!IsWalkable((short)((positiveX ? i : -i) + firstX), firstY))
                {
                    return true;
                }
            }

            for (var i = 0; i <= posY; i++)
            {
                if (!IsWalkable(firstX, (short)((positiveY ? i : -i) + firstY)))
                {
                    return true;
                }
            }

            return false;
        }

        public (short X, short Y)? RandomWalkableCell(IRandomProvider random, int attempts)
        {
            for (var i = 0; i < attempts; i++)
            {
                var x = (short)random.Next(0, Width);
                var y = (short)random.Next(0, Height);
                if (IsWalkable(x, y))
                {
                    return (x, y);
                }
            }

            return null;
        }

        // Every walkable cell of the rectangle is as likely to be picked.
        public (short X, short Y)? RandomWalkableCell(IRandomProvider random, short x, short y, short width, short height)
        {
            var cells = new List<(short X, short Y)>();
            for (var cellX = x; cellX < x + width; cellX++)
            {
                for (var cellY = y; cellY < y + height; cellY++)
                {
                    if (IsWalkable(cellX, cellY))
                    {
                        cells.Add((cellX, cellY));
                    }
                }
            }

            return cells.Count == 0 ? null : cells[random.Next(0, cells.Count)];
        }

        public bool IsWalkable(short mapX, short mapY)
        {
            if ((mapX >= Width) || (mapX < 0) || (mapY >= Height) || (mapY < 0))
            {
                return false;
            }

            return IsWalkable(this[mapX, mapY]);
        }

        // The client blocks players and monsters on cells with the obstacle bit; the other bits
        // (line of sight, arena areas, flying obstacles) do not stop a walker.
        private const byte ObstacleFlag = 1;

        private static bool IsWalkable(byte value) => (value & ObstacleFlag) == 0;
    }
}
