//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Ecs;
using System.Collections.Generic;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.ArenaService
{
    public static class Arena
    {
        // The n_run type picks the arena: 0 is the individual arena, 1 the Family Arena.
        public static ArenaType? ArenaForType(short type) => type switch
        {
            0 => ArenaType.Individual,
            1 => ArenaType.Family,
            _ => null,
        };

        public static (short X, short Y)? RandomFightingCell(Map.Map map, IRandomProvider random)
        {
            var cells = new List<(short X, short Y)>();
            for (short y = 0; y < map.Height; y++)
            {
                for (short x = 0; x < map.Width; x++)
                {
                    if (IsFightingCell(map, x, y))
                    {
                        cells.Add((x, y));
                    }
                }
            }

            return cells.Count == 0 ? null : cells[random.Next(0, cells.Count)];
        }

        // Players only ever fight each other inside an arena, and never a member of their own group or, in the
        // Family Arena, of their own family.
        public static bool AreOpponents(PlayerComponentBundle attacker, PlayerComponentBundle defender)
        {
            if (attacker.CharacterId == defender.CharacterId) return false;
            var mapInstance = attacker.MapInstance;
            if (mapInstance == null || mapInstance.MapInstanceType != MapInstanceType.ArenaInstance) return false;
            if (defender.MapInstance?.MapInstanceId != mapInstance.MapInstanceId) return false;
            if (attacker.Group.Count > 1
                && attacker.Group.ContainsKey(new Tuple<VisualType, long>(VisualType.Player, defender.VisualId)))
            {
                return false;
            }

            if (mapInstance.Map.Arena == ArenaType.Family && attacker.Family is { } family
                && defender.Family?.FamilyId == family.FamilyId)
            {
                return false;
            }

            return IsFightingCell(mapInstance.Map, attacker.PositionX, attacker.PositionY)
                && IsFightingCell(mapInstance.Map, defender.PositionX, defender.PositionY);
        }

        // A NosMate can stand on the platform while its owner is down on the fighting floor.
        public static bool IsOnFightingGround(IAliveEntity entity) =>
            entity.MapInstance is not { MapInstanceType: MapInstanceType.ArenaInstance } arena
            || IsFightingCell(arena.Map, entity.PositionX, entity.PositionY);

        // The raised platform where the arena merchants stand is marked in the map grid; nobody can
        // hit or be hit there.
        public static bool IsFightingCell(Map.Map map, short x, short y) =>
            map.IsWalkable(x, y) && map[x, y] == 0;
    }
}
