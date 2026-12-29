//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;

[MasterHub]
public interface IChannelHub
{
    [CallerChannel]
    [Contact]
    Task Bind(Channel data);

    [RetrySafe]
    Task<List<ChannelInfo>> GetCommunicationChannels();

    [CallerChannel]
    Task SetMaintenance(bool isGlobal, bool value);

    [HandWritten]
    Task<PingChannelReply> Ping();

    [HandWritten]
    Task<bool> IsRegisteredAsync();

    [CallerChannel]
    [RetrySafe]
    Task<bool> IsInMaintenanceAsync();
}
