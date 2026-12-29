//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;

public sealed partial class ChannelHubClient
{
    private const int ReleasesPerHeartbeat = 256;

    public async Task<PingChannelReply> Ping()
    {
        // Only the binding loop sends heartbeats. An unregistered channel has to bind before the master can process its releases.
        var releases = master.PendingReleases.IsEmpty ? null : master.PendingReleases.Take(ReleasesPerHeartbeat).ToArray();
        var reply = await master.InvokeAsync<PingChannelReply>(new PingChannelRequest(node.QueueName, releases));
        if (reply.IsRegistered && releases != null)
        {
            for (var i = 0; i < releases.Length; i++)
            {
                master.PendingReleases.TryDequeue(out _);
            }
        }

        return reply;
    }

    public async Task<bool> IsRegisteredAsync() =>
        (await master.ProbeAsync<PingChannelReply>(new PingChannelRequest(node.QueueName)))?.IsRegistered == true;
}
