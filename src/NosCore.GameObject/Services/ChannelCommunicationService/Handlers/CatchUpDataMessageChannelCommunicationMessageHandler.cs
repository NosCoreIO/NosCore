//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.CatchUpService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ChannelCommunicationService.Handlers
{
    public class CatchUpDataMessageChannelCommunicationMessageHandler(ICatchUpService catchUpService)
        : ChannelCommunicationMessageHandler<CatchUpData>
    {
        public override Task Handle(CatchUpData data) => catchUpService.CatchUpAsync(data.FriendsOnly);
    }
}
