//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.FriendService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class RelationListStep(IFriendListService friendList,
    IBlacklistCacheService blacklistCache, IFriendStatusService friendStatus) : IWorldEntryStep
{
    public int Order => 1700;

    public async Task SendAsync(ClientSession session)
    {
        await friendStatus.NotifyFriendsAsync(session.Character.CharacterId, session.Character.Name, true);
        await friendList.RefreshAsync(session.Character);
        await session.SendPacketAsync(BlacklistPackets.GenerateBlinit(await blacklistCache.RefreshAsync(session.Character)));
    }
}
