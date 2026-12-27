//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Observability;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Wolverine;

namespace NosCore.GameObject.InterChannelCommunication;

public sealed class MasterBus(IMessageBus bus, MasterLink link)
{
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public async Task<T> RequestAsync<T>(IMasterRequest request) => (await InvokeAsync<Reply<T>>(request)).Value;

    public Task<TReply> InvokeAsync<TReply>(IMasterRequest request) =>
        AskAsync(request, () => bus.InvokeAsync<TReply>(request, timeout: Timeout));

    public Task SendAsync(IMasterRequest request) =>
        AskAsync(request, async () =>
        {
            await bus.InvokeAsync(request, timeout: Timeout);
            return true;
        });

    public Task ReportAsync(IMasterReport report) =>
        MapExecutor.StepAwayAsync(async () =>
        {
            await bus.SendAsync(report);
            return true;
        });

    // A packet handler gives its map back while it waits on the master.
    private async Task<T> AskAsync<T>(IMasterRequest request, Func<Task<T>> invoke)
    {
        if (link.IsLost && request is not IContactRequest)
        {
            throw new MasterUnavailableException(request.GetType().Name);
        }

        return await MapExecutor.StepAwayAsync(() => MeasuredAsync(request, invoke));
    }

    private async Task<T> MeasuredAsync<T>(IMasterRequest request, Func<Task<T>> invoke)
    {
        MapExecutor.GuardNoneHeld();
        var type = new KeyValuePair<string, object?>("message.type", request.GetType().Name);
        var started = Stopwatch.GetTimestamp();
        try
        {
            var reply = await invoke();
            if (request is IContactRequest)
            {
                link.IsLost = false;
            }

            return reply;
        }
        catch (TimeoutException ex)
        {
            if (request is IContactRequest)
            {
                link.IsLost = true;
            }

            NosCoreMetrics.MasterRequestTimeouts.Add(1, type);
            throw new MasterUnavailableException(request.GetType().Name, ex);
        }
        finally
        {
            NosCoreMetrics.MasterRequestDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, type);
        }
    }
}
