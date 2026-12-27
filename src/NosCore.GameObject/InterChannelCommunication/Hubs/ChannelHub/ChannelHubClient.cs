//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;

public sealed partial class ChannelHubClient
{
    public Task<PingChannelReply> Ping() =>
        master.InvokeAsync<PingChannelReply>(new PingChannelRequest(node.QueueName));

    public async Task<bool> IsRegisteredAsync() =>
        (await master.ProbeAsync<PingChannelReply>(new PingChannelRequest(node.QueueName)))?.IsRegistered == true;
}
