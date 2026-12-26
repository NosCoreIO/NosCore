//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ChannelCommunicationService.Handlers
{
    public class FamilyChangedDataMessageChannelCommunicationMessageHandler(ISessionRegistry sessionRegistry,
            IFamilyNewsService familyNews, IFamilyManagementService familyManagementService)
        : ChannelCommunicationMessageHandler<FamilyChangedData>
    {
        public override async Task Handle(FamilyChangedData data)
        {
            var sessions = sessionRegistry.GetSessions(s => s.HasSelectedCharacter).ToList();
            var online = new Lazy<Task<IReadOnlySet<long>>>(familyManagementService.GetOnlineAsync);
            foreach (var session in sessions)
            {
                // A member who logs out while their update is under way must not cost the others theirs.
                try
                {
                    await familyNews.TellAsync(session, data, online);
                }
                catch (InvalidOperationException) when (!session.HasPlayerEntity)
                {
                }
            }
        }
    }
}
