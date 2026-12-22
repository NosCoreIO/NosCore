//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.Instances.Abstractions
{
    public interface ISquad;

    // Made by a step of one run, so the count of those still standing belongs to that run alone.
    internal sealed class SquadHandle(RoomHandle room, IReadOnlyList<MonsterSpec> monsters) : ISquad
    {
        private int _standing;

        internal static SquadHandle Of(ISquad squad) =>
            squad as SquadHandle ?? throw new ArgumentException($"{squad} is not a squad of this script.", nameof(squad));

        internal void Call(IInstanceRun run)
        {
            if (_standing > 0)
            {
                return;
            }

            var spawns = monsters.Select(monster => (MonsterSpec)monster.OnDeath(_ => _standing--))
                .SelectMany(monster => monster.Spawns(run, room))
                .ToArray();
            _standing = spawns.Length;
            run.Summon(room.Key, spawns);
        }
    }
}
