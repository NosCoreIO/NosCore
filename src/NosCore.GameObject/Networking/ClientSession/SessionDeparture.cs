//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Concurrency;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession
{
    // A held parcel can outlive its session. Keep just the write lock and its outcome.
    internal sealed class DepartureSave
    {
        internal AsyncLock Parcels { get; } = new();
        internal volatile bool Succeeded;
        internal volatile bool Ended;
    }

    // What a player is owed when their connection drops, such as a raid's reward, is given before they leave the world.
    public sealed class SessionDeparture
    {
        private readonly Lock _gate = new();
        private Task _owed = Task.CompletedTask;
        private Task<bool>? _handOver;
        private bool _started;

        internal Func<bool>? CountsAsSurrender { get; set; }

        // A parcel can come from another player's packet. Its save must finish before the move
        // or store just the parcel if the destination can already load the character.
        internal DepartureSave Save { get; } = new();

        public bool HasStarted
        {
            get
            {
                lock (_gate)
                {
                    return _started;
                }
            }
        }

        // False when the player is already leaving: the work can no longer count on them.
        public bool WaitFor(Task work)
        {
            lock (_gate)
            {
                if (_started)
                {
                    return false;
                }

                _owed = Task.WhenAll(_owed, work);
                return true;
            }
        }

        // False when the work took longer than the limit; the player leaves all the same.
        public async Task<bool> StartAsync(TimeSpan limit)
        {
            var deadline = Task.Delay(limit);
            while (Owed() is { } owed)
            {
                if (await Task.WhenAny(owed, deadline) == deadline)
                {
                    lock (_gate)
                    {
                        _started = true;
                    }

                    return false;
                }
            }

            return true;
        }

        // A disconnect can outwait the packet lock. Only a successful save lets it skip the early steps.
        internal TaskCompletionSource<bool>? BeginHandOver()
        {
            lock (_gate)
            {
                if (_handOver != null)
                {
                    return null;
                }

                var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _handOver = result.Task;
                return result;
            }
        }

        internal Task<bool> WaitForHandOverAsync()
        {
            lock (_gate)
            {
                return _handOver ??= Task.FromResult(false);
            }
        }

        // The move to another channel fell through: the player can be owed again.
        public void Stay()
        {
            lock (_gate)
            {
                CountsAsSurrender = null;
                _started = false;
                _handOver = null;
            }
        }

        private Task? Owed()
        {
            lock (_gate)
            {
                _started |= _owed.IsCompleted;
                return _started ? null : _owed;
            }
        }
    }
}
