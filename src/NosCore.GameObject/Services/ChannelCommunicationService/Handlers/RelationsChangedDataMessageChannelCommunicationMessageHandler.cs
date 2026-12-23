//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FriendService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ChannelCommunicationService.Handlers
{
    public class RelationsChangedDataMessageChannelCommunicationMessageHandler(ISessionRegistry sessionRegistry, IFriendListService friendList)
        : ChannelCommunicationMessageHandler<RelationsChangedData>
    {
        public override async Task Handle(RelationsChangedData data)
        {
            if (sessionRegistry.GetSessionByCharacterId(data.CharacterId)?.Character is not { } character)
            {
                return;
            }

            await friendList.RefreshAsync(character);
        }
    }
}
