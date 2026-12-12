//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;

public sealed partial class ChannelHubClient
{
    public async Task<bool> Ping() =>
        (await bus.InvokeMasterAsync<PingChannelReply>(new PingChannelRequest(node.QueueName))).IsRegistered;
}
