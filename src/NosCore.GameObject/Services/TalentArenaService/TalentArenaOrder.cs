//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.GameObject.Services.BattleService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Map;

namespace NosCore.GameObject.Services.TalentArenaService;

// Before the first bout a fighter stands on one of their team's tiles to fight first, second or third, and gives
// the place up by stepping off. Whoever has none when the first bout starts is drawn one.
public sealed class TalentArenaOrder(IReadOnlyList<TalentArenaFighter> fighters, Func<ArenaTeamType, BoutSide> side)
{
    // The numbered tiles I, II and III are three effects in a row.
    private const ushort FirstTileEffect = 4433;
    private const ushort TakenTileEffect = 4436;

    private readonly List<Tile> _tiles = new[] { ArenaTeamType.Zenas, ArenaTeamType.Erenia }
        .SelectMany(team => side(team).OrderTiles.Select((spot, i) => new Tile(team, (byte)i, spot))).ToList();

    public bool IsSettled { get; private set; }

    public IReadOnlyList<GroundEffectPacket> Tiles() => IsSettled ? [] : _tiles.Select(t => Draw(t)).ToList();

    // Returns the tiles that were taken or given up.
    public IReadOnlyList<GroundEffectPacket> Update(Func<TalentArenaFighter, (short X, short Y)?> positionOf)
    {
        var before = _tiles.ToDictionary(t => t, Holder);
        var standing = _tiles.ToDictionary(t => t, t => fighters.Where(f => f.Team == t.Team && positionOf(f) == (t.Spot.X, t.Spot.Y)).ToList());
        foreach (var (tile, holder) in before)
        {
            if (holder != null && !standing[tile].Contains(holder))
            {
                holder.Order = null;
            }
        }

        foreach (var tile in _tiles.Where(t => Holder(t) == null))
        {
            if (standing[tile].FirstOrDefault() is { } next)
            {
                next.Order = tile.Order;
            }
        }

        return _tiles.Where(t => Holder(t) != before[t]).Select(t => Draw(t)).ToList();
    }

    // Returns the tiles to take off the floor.
    public IReadOnlyList<GroundEffectPacket> Settle(IRandomProvider random)
    {
        var tiles = _tiles.Select(t => Draw(t, isRemoval: true)).ToList();
        foreach (var team in fighters.GroupBy(f => f.Team))
        {
            var free = Enumerable.Range(0, team.Count()).Select(i => (byte)i).Except(team.Select(f => f.Order).OfType<byte>()).ToList();
            foreach (var fighter in team.Where(f => f.Order == null))
            {
                var drawn = random.Next(0, free.Count);
                fighter.Order = free[drawn];
                free.RemoveAt(drawn);
            }
        }

        IsSettled = true;
        return tiles;
    }

    private TalentArenaFighter? Holder(Tile tile) => fighters.FirstOrDefault(f => f.Team == tile.Team && f.Order == tile.Order);

    private GroundEffectPacket Draw(Tile tile, bool isRemoval = false) => new()
    {
        Effect = Holder(tile) == null ? (ushort)(FirstTileEffect + tile.Order) : TakenTileEffect,
        XYCoordinates = $"{tile.Spot.X}{tile.Spot.Y:00}",
        MapX = (ushort)tile.Spot.X,
        MapY = (ushort)tile.Spot.Y,
        IsRemoval = isRemoval,
    };

    private sealed record Tile(ArenaTeamType Team, byte Order, Spot Spot);
}
