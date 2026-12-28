//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Concurrency;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession
{
    // Serialises a session's packet handling with the work other flows do on its behalf. It is
    // taken before the player's map executor, never while waiting on one.
    public sealed class SessionPacketLock
    {
        private static readonly AsyncLocal<Hold?> HeldLocks = new();

        public static readonly TimeSpan DisconnectTimeout = TimeSpan.FromSeconds(10);

        private readonly AsyncLock _lock = new();
        private readonly Lock _wantedLock = new();
        private int _waiting;
        private TaskCompletionSource? _wanted;

        // Not async on purpose: the hold has to be recorded in the caller's flow, which an
        // async method's own changes to an AsyncLocal never reach.
        public ValueTask<Scope> AcquireAsync(CancellationToken ct = default) => WaitAsync(RecordHold(), ct);

        // A map must never wait for a packet that may itself need the map.
        internal Scope? TryAcquire() => _lock.TryAcquire() is { } releaser ? new Scope(releaser, RecordHold()) : null;

        private Hold RecordHold()
        {
            var parent = HeldLocks.Value;
            while (parent is { Released: true })
            {
                parent = parent.Parent;
            }

            var hold = new Hold(this, parent);
            HeldLocks.Value = hold;
            return hold;
        }

        // For work that runs both from this session's packet handlers and from elsewhere.
        public ValueTask<Scope> AcquireUnlessHeldAsync() =>
            IsHeld ? ValueTask.FromResult(default(Scope)) : AcquireAsync();

        // Whether the current flow is the one handling this session's packets.
        public bool IsHeld
        {
            get
            {
                for (var hold = HeldLocks.Value; hold != null; hold = hold.Parent)
                {
                    if (!hold.Released && ReferenceEquals(hold.Owner, this))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        // Completes once other work waits for a session whose packet the current flow is handling; null when it
        // handles none.
        public static Task? WantedByOthers()
        {
            List<Task>? wanted = null;
            for (var hold = HeldLocks.Value; hold != null; hold = hold.Parent)
            {
                if (!hold.Released)
                {
                    (wanted ??= []).Add(hold.Owner.WantedAsync());
                }
            }

            return wanted == null ? null : Task.WhenAny(wanted);
        }

        private Task WantedAsync()
        {
            lock (_wantedLock)
            {
                if (_waiting > 0)
                {
                    return Task.CompletedTask;
                }

                _wanted ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                return _wanted.Task;
            }
        }

        private async ValueTask<Scope> WaitAsync(Hold hold, CancellationToken ct)
        {
            lock (_wantedLock)
            {
                _waiting++;
                _wanted?.TrySetResult();
            }

            try
            {
                return new Scope(await _lock.AcquireAsync(ct), hold);
            }
            catch
            {
                hold.Released = true;
                throw;
            }
            finally
            {
                lock (_wantedLock)
                {
                    _waiting--;
                    _wanted = null;
                }
            }
        }

        internal sealed class Hold(SessionPacketLock owner, Hold? parent)
        {
            public SessionPacketLock Owner { get; } = owner;

            public Hold? Parent { get; } = parent;

            // Work started inside the handling inherits the hold; once the handling is over,
            // such work has to take the lock like anyone else.
            public volatile bool Released;
        }

        public readonly struct Scope : IDisposable
        {
            private readonly AsyncLock.Releaser _releaser;
            private readonly Hold? _hold;

            internal Scope(AsyncLock.Releaser releaser, Hold hold)
            {
                _releaser = releaser;
                _hold = hold;
            }

            public void Dispose()
            {
                if (_hold == null)
                {
                    return;
                }

                _hold.Released = true;
                _releaser.Dispose();
            }
        }
    }
}
