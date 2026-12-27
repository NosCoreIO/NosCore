//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using NodaTime;
using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class BanPacketHandler(IPenaltyService penaltyService, IGameLanguageLocalizer gameLanguageLocalizer, IPubSubHub pubSubHub, IClock clock)
        : PenaltyCommandHandler<BanPacket>(penaltyService, gameLanguageLocalizer)
    {
        protected override async Task ApplyAsync(BanPacket banPacket, AccountDto account, ClientSession session)
        {
            var end = banPacket.Days == 0
                ? GameObject.Services.PenaltyService.PenaltyService.Forever
                : clock.GetCurrentInstant().Plus(Duration.FromDays(banPacket.Days));
            await PenaltyService.GiveAsync(account.AccountId, PenaltyType.Banned, end, banPacket.Reason ?? string.Empty,
                session.Character.Name);
            await pubSubHub.DisconnectAccountAsync(account.Name);
            await (banPacket.Days == 0
                ? session.ConfirmAsync(GameLanguageLocalizer, banPacket, banPacket.Name)
                : session.SendPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.HasBeenPunished,
                    3, banPacket.Name ?? string.Empty, (int)Duration.FromDays(banPacket.Days).TotalMinutes)));
        }
    }
}
