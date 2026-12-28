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

        internal Func<bool>? CountsAsSurrender { get; set; }

        private Task<bool>? _handOverSave;

        // A refund on disconnect must save what was spent with the parcel unless the move already saved it.
        internal TaskCompletionSource<bool> BeginHandOverSave()
        {
            var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_gate)
            {
                _handOverSave = result.Task;
            }

            return result;
        }

        internal Task<bool> HandOverSavedAsync()
        {
            lock (_gate)
            {
                return _handOverSave ?? Task.FromResult(false);
            }
        }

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
                _handOverSave = null;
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
