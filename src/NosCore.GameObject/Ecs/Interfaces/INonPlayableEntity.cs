//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.Packets.Enumerations;
using System;

namespace NosCore.GameObject.Ecs.Interfaces
{
    public interface INonPlayableEntity : IAliveEntity
    {
        bool IsMoving { get; }

        short FirstX { get; }

        short FirstY { get; }

        short Effect { get; }

        short EffectDelay { get; }

        bool IsDisabled { get; }

        bool IsHostile { get; }

        FactionType Faction { get; }

        NpcMonsterDto NpcMonster { get; set; }

        Instant LastMove { get; set; }

        CachedPath? ChasePath { get; set; }

        Instant CastingUntil { get; set; }

        new bool IsAlive { get; set; }

        new byte Speed { get; set; }
    }
}
