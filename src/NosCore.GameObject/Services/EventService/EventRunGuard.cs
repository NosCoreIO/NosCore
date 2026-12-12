//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Observability;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.EventService
{
    // Lets one run of an event go at a time and keeps a failed run from taking the server down.
    public sealed class EventRunGuard
    {
        private int _running;

        public bool IsRunning => Volatile.Read(ref _running) == 1;

        public bool TryEnter() => Interlocked.CompareExchange(ref _running, 1, 0) == 0;

        // Only after TryEnter succeeded. The guard is released once ended has run.
        public void Run(Func<Task> run, Action<Exception> failed, Action ended)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await run();
                }
                catch (Exception e)
                {
                    failed(e);
                    NosCoreMetrics.Failures.Add(1, new KeyValuePair<string, object?>("boundary", "event_run"));
                }
                finally
                {
                    ended();
                    Volatile.Write(ref _running, 0);
                }
            });
        }

        public bool TryStart(Func<Task> run, Action<Exception> failed, Action ended)
        {
            if (!TryEnter())
            {
                return false;
            }

            Run(run, failed, ended);
            return true;
        }
    }
}
