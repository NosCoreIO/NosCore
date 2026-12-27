//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.Enumerations;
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
        private const byte FamilyThenItem = 5;

        public override async Task Handle(FamilyChangedData data)
        {
            var sessions = sessionRegistry.GetSessions(s => s.HasSelectedCharacter).ToList();
            var online = new Lazy<Task<IReadOnlySet<long>>>(familyManagementService.GetOnlineAsync);
            try
            {
                await sessions.ForEachPlayerAsync((session, _) => familyNews.TellAsync(session, data, online));
            }
            finally
            {
                foreach (var achievement in data.UnlockedAchievements)
                {
                    var unlocked = I18NPackets.Msgi2(MessageType.Default, Game18NConstString.FamilyUnlockAchievement, FamilyThenItem,
                        data.FamilyName ?? string.Empty, achievement);
                    await sessions.ForEachPlayerAsync((session, _) => session.SendPacketAsync(unlocked));
                }
            }
        }
    }
}
