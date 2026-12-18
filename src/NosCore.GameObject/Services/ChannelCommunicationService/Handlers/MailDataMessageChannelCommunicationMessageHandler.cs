//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using System;
using System.Linq;
using System.Threading.Tasks;
using MailData = NosCore.GameObject.InterChannelCommunication.Messages.MailData;

namespace NosCore.GameObject.Services.ChannelCommunicationService.Handlers
{
    public class MailDataMessageChannelCommunicationMessageHandler(ISessionRegistry sessionRegistry, IMailHub mailHub,
            IOptions<WorldConfiguration> worldConfiguration) : ChannelCommunicationMessageHandler<MailData>
    {
        // The full-box warning follows each new parcel once fewer places than this are left.
        private const int FreePlacesWarnedBelow = 10;

        public override async Task Handle(MailData data)
        {
            var owner = data.MailDto.IsSenderCopy ? data.SenderName : data.ReceiverName;
            var session = sessionRegistry.GetSession(s => s.Character.Name == owner);

            if (session == null)
            {
                return;
            }

            await session.GenerateMailAsync(new[] { data });
            if (data.ItemInstance != null && !data.MailDto.IsSenderCopy)
            {
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NewParcelArrived2));
                var parcels = (await mailHub.GetMails(-1, session.Character.CharacterId, false)).Count(m => m.ItemInstance != null);
                var free = Math.Max(0, worldConfiguration.Value.ParcelBoxSize - parcels);
                if (free < FreePlacesWarnedBelow)
                {
                    await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.ParcelIsFull, 4, (long)free));
                }
            }
        }
    }
}
