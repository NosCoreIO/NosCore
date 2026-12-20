//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using Arch.Core;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Events
{
    public sealed record EntityDiedEvent(
        IAliveEntity Victim,
        IAliveEntity? Killer,
        IReadOnlyDictionary<Entity, int> HitSnapshot) : IGameEvent
    {
        public IAliveEntity? Subject => Victim;

        public EntityDiedEvent(IAliveEntity victim, IAliveEntity? killer)
            : this(victim, killer, SnapshotHits(victim)) { }

        // Read when handled, possibly after a map change replaced a player's entity.
        public IAliveEntity Victim { get; init; } = Victim;

        public IAliveEntity? Killer { get; init; } = Killer;

        public long? FirstHitCharacterId { get; init; } = Victim.FirstHitCharacterId;

        // Taken at the kill, before a reward for it can level the killer up.
        public byte? KillerLevel { get; init; } = Killer?.Level;

        // The players in the hit snapshot who are still on the victim's map.
        public List<PlayerComponentBundle> Attackers()
        {
            var attackers = new List<PlayerComponentBundle>();
            if (Victim.MapInstance is not { } map)
            {
                return attackers;
            }

            var world = map.EcsWorld;
            foreach (var handle in HitSnapshot.Keys)
            {
                if (world.IsAlive(handle) && world.TryGetComponent<EntityIdentityComponent>(handle) is { VisualType: VisualType.Player })
                {
                    attackers.Add(new PlayerComponentBundle(handle, world));
                }
            }

            return attackers;
        }

        private static IReadOnlyDictionary<Entity, int> SnapshotHits(IAliveEntity victim)
            => victim.HitList is { } list
                ? list.ToArray().ToDictionary(kv => kv.Key, kv => kv.Value)
                : new Dictionary<Entity, int>();
    }
}
