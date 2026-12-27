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
        private Lazy<Task<bool>>? _beforeSave;
        private bool _started;

        internal event Action? Staying;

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

        // The disconnect can outwait the packet lock and meet a hand-over still doing these steps.
        // A disconnect that gets there first leaves all the steps to the normal disconnect order.
        internal Task<bool> PrepareHandOverAsync(Func<Task>? prepare = null)
        {
            Lazy<Task<bool>> steps;
            lock (_gate)
            {
                steps = _beforeSave ??= new(async () =>
                {
                    if (prepare == null)
                    {
                        return false;
                    }

                    await prepare();
                    return true;
                });
            }

            return steps.Value;
        }

        // The move to another channel fell through: the player can be owed again.
        public void Stay()
        {
            Action? staying;
            lock (_gate)
            {
                _started = false;
                _beforeSave = null;
                staying = Staying;
                Staying = null;
            }

            staying?.Invoke();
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
