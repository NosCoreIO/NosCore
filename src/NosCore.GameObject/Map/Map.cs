//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MovementService;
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
                if (!WalkPath.Exists(x, y, cell.X, cell.Y, IsWalkable, detour: 0))
                {
                    continue;
                }

                x = cell.X;
                y = cell.Y;
                return true;
            }

            return false;
        }

        // A walker comes back on any open cell up to RespawnSpread cells from home on each axis, but never
        // on the far side of a wall: it would stay there, cut off from its home.
        private const int RespawnSpread = 5;
        private const int RespawnTries = 10;

        public (short X, short Y) RespawnCell(short homeX, short homeY, IRandomProvider random)
        {
            for (var i = 0; i < RespawnTries; i++)
            {
                var x = (short)(homeX + random.Next(-RespawnSpread, RespawnSpread + 1));
                var y = (short)(homeY + random.Next(-RespawnSpread, RespawnSpread + 1));
                if (IsWalkable(x, y) && WalkPath.Exists(homeX, homeY, x, y, IsWalkable))
                {
                    return (x, y);
                }
            }

            return (homeX, homeY);
        }

        // The open cell closest to the given one, rings outward up to reach cells away.
        public (short X, short Y)? NearestWalkableCell(short x, short y, int reach)
        {
            for (var ring = 0; ring <= reach; ring++)
            {
                for (var dy = -ring; dy <= ring; dy++)
                {
                    for (var dx = -ring; dx <= ring; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                        {
                            continue;
                        }

                        var cell = ((short)(x + dx), (short)(y + dy));
                        if (IsWalkable(cell.Item1, cell.Item2))
                        {
                            return cell;
                        }
                    }
                }
            }

            return null;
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

        // Some maps have open ground outside their walls that nobody can walk to.
        public (short X, short Y)? RandomReachableCell(IRandomProvider random, short fromX, short fromY, int attempts)
        {
            for (var i = 0; i < attempts; i++)
            {
                if (RandomWalkableCell(random, 1) is { } cell
                    && WalkPath.Exists(fromX, fromY, cell.X, cell.Y, IsWalkable, detour: Width * Height))
                {
                    return cell;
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

        public bool IsWalkable(short mapX, short mapY) => Contains(mapX, mapY) && (this[mapX, mapY] & ObstacleFlag) == 0;

        // The client walks a mate across an obstacle unless it is also a tall one.
        public bool IsWalkableForMate(short mapX, short mapY)
        {
            const byte tall = ObstacleFlag | TallObstacleFlag;
            return Contains(mapX, mapY) && (this[mapX, mapY] & tall) != tall;
        }

        // The client's line of sight: every cell of the line from one end to the other, both
        // included, stepped the way it steps it, must be in the grid and clear of the sight bit.
        public bool HasLineOfSight(short fromX, short fromY, short toX, short toY)
        {
            var dx = Math.Abs(toX - fromX);
            var dy = Math.Abs(toY - fromY);
            var stepX = Math.Sign(toX - fromX);
            var stepY = Math.Sign(toY - fromY);
            var xMajor = dx >= dy;
            var error = xMajor ? 2 * dy - dx : 2 * dx - dy;
            var (x, y) = (fromX, fromY);
            while (true)
            {
                if (!Contains(x, y) || (this[x, y] & SightBlockFlag) != 0)
                {
                    return false;
                }

                if (x == toX && y == toY)
                {
                    return true;
                }

                if (xMajor)
                {
                    x += (short)stepX;
                    if (error >= 0)
                    {
                        error -= 2 * dx;
                        y += (short)stepY;
                    }

                    error += 2 * dy;
                }
                else
                {
                    y += (short)stepY;
                    if (error >= 0)
                    {
                        error -= 2 * dy;
                        x += (short)stepX;
                    }

                    error += 2 * dx;
                }
            }
        }

        private bool Contains(short mapX, short mapY) => mapX >= 0 && mapX < Width && mapY >= 0 && mapY < Height;

        // Grid cell bits as the client reads them: players and monsters stop at an obstacle,
        // mates only at a tall one, and attacks need a line clear of the sight bit.
        private const byte ObstacleFlag = 1;
        private const byte SightBlockFlag = 2;
        private const byte TallObstacleFlag = 8;
    }
}
