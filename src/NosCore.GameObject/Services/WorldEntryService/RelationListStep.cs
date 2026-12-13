//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets.Interfaces;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class RelationListStep(IFriendHub friendHub, IChannelHub channelHub, IPubSubHub pubSubHub,
    IBlacklistHub blacklistHub, ISerializer packetSerializer) : IWorldEntryStep
{
    public int Order => 1700;

    public async Task SendAsync(ClientSession session)
    {
        await session.Character.SendFinfoAsync(friendHub, pubSubHub, packetSerializer, true);
        await session.SendPacketAsync(await session.Character.GenerateFinitAsync(friendHub, channelHub, pubSubHub));
        await session.SendPacketAsync(await session.Character.GenerateBlinitAsync(blacklistHub));
    }
}
