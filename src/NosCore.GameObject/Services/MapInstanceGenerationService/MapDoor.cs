//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapInstanceGenerationService
{
    // Whether players may still come in. Somebody on the way in is on no session list yet, so they hold the door
    // for as long as their arrival takes, and what is behind it is not torn down under them.
    public sealed class MapDoor
    {
        private readonly Lock _lock = new();
        private readonly TaskCompletionSource _lastArrivalIn = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arriving;
        private bool _closed;

        // Null once the door is closed, which is for good.
        public IDisposable? TryHold()
        {
            lock (_lock)
            {
                if (_closed)
                {
                    return null;
                }

                _arriving++;
                return new Hold(this);
            }
        }

        // True for exactly one caller: the one that found nobody inside and nobody on the way in.
        public bool TryClose(Func<bool> isEmpty)
        {
            lock (_lock)
            {
                if (_closed || _arriving > 0 || !isEmpty())
                {
                    return false;
                }

                _closed = true;
                return true;
            }
        }

        // Turns away everyone from now on, and gives those already on the way in the time to arrive.
        public async Task CloseAsync(TimeSpan patience, TimeProvider time)
        {
            lock (_lock)
            {
                _closed = true;
                if (_arriving == 0)
                {
                    return;
                }
            }

            try
            {
                await _lastArrivalIn.Task.WaitAsync(patience, time);
            }
            catch (TimeoutException)
            {
            }
        }

        private void Release()
        {
            lock (_lock)
            {
                if (--_arriving == 0 && _closed)
                {
                    _lastArrivalIn.TrySetResult();
                }
            }
        }

        private sealed class Hold(MapDoor door) : IDisposable
        {
            private int _released;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _released, 1) == 0)
                {
                    door.Release();
                }
            }
        }
    }
}
