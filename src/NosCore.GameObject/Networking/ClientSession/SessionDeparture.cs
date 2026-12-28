//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession
{
    // What a player is owed when their connection drops, such as a raid's reward, is given before they leave the world.
    public sealed class SessionDeparture
    {
        private readonly Lock _gate = new();
        private Task _owed = Task.CompletedTask;
        private Task<bool>? _handOver;
        private bool _started;

        internal event Action? HandOverCancelled;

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

        internal async Task<bool> WaitForHandOverAsync()
        {
            Task<bool> result;
            lock (_gate)
            {
                result = _handOver ??= Task.FromResult(false);
            }

            if (await result)
            {
                return true;
            }

            UndoHandOver();
            return false;
        }

        private void UndoHandOver()
        {
            lock (_gate)
            {
                // A disconnect must not count a real surrender until the cancelled one is gone.
                var cancelled = HandOverCancelled;
                HandOverCancelled = null;
                cancelled?.Invoke();
            }
        }

        // The move to another channel fell through: the player can be owed again.
        public void Stay()
        {
            UndoHandOver();
            lock (_gate)
            {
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
