//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;
using NosCore.GameObject.Ecs;
using System;
using System.Threading;

namespace NosCore.GameObject.Networking.ClientSession
{
    // The session's handle on its player entity, which moves to a new world on every map change.
    public sealed class SessionPlayer
    {
        private Slot? _slot;
        private int _changingMap;

        // Still readable once a disconnect step has taken the entity down with its map.
        public long SelectedCharacterId { get; private set; }

        public bool IsAlive => Live() != null;

        public ref PlayerComponentBundle Bundle
        {
            get
            {
                var slot = Live();
                if (slot == null)
                {
                    throw Volatile.Read(ref _slot) == null
                        ? new InvalidOperationException("Character entity not initialized")
                        : new InvalidOperationException("Character entity handle is stale (destroyed or in a disposed world)");
                }

                return ref slot.Bundle;
            }
        }

        // Resolves the player once, so a disconnect between a check and a read cannot throw.
        public bool TryGet(out PlayerComponentBundle character)
        {
            var slot = Live();
            character = slot?.Bundle ?? default;
            return slot != null;
        }

        public PlayerComponentBundle Set(Entity entity, MapWorld world)
        {
            var slot = new Slot(new PlayerComponentBundle(entity, world));
            Volatile.Write(ref _slot, slot);
            SelectedCharacterId = slot.Bundle.CharacterId;
            return slot.Bundle;
        }

        public void Clear()
        {
            var slot = Interlocked.Exchange(ref _slot, null);
            if (slot?.Bundle.At is var (entity, world) && entity != default && world != null)
            {
                world.DestroyEntity(entity);
            }
        }

        // Only one map change at a time per session; the loser of a race simply does nothing.
        public bool TryBeginMapChange() => Interlocked.CompareExchange(ref _changingMap, 1, 0) == 0;

        public void EndMapChange() => Volatile.Write(ref _changingMap, 0);

        // A map change puts the new entity in place before it destroys the old one, both under
        // the worlds' locks. A dead entity in the slot just read therefore means either that the
        // slot has moved on, and is read again, or that the character really is gone.
        private Slot? Live()
        {
            while (true)
            {
                var slot = Volatile.Read(ref _slot);
                if (slot == null)
                {
                    return null;
                }

                if (slot.Bundle.At is var (entity, world) && world != null && world.IsAlive(entity))
                {
                    return slot;
                }

                if (ReferenceEquals(Volatile.Read(ref _slot), slot))
                {
                    return null;
                }
            }
        }

        private sealed class Slot(PlayerComponentBundle bundle)
        {
            public PlayerComponentBundle Bundle = bundle;
        }
    }
}
