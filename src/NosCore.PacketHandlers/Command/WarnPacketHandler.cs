//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class WarnPacketHandler(IPenaltyService penaltyService, IGameLanguageLocalizer gameLanguageLocalizer, IClock clock)
        : PenaltyCommandHandler<WarnPacket>(penaltyService, gameLanguageLocalizer)
    {
        protected override async Task ApplyAsync(WarnPacket warnPacket, AccountDto account, ClientSession session)
        {
            await PenaltyService.GiveAsync(account.AccountId, PenaltyType.Warning, clock.GetCurrentInstant(),
                warnPacket.Reason ?? string.Empty, session.Character.Name);
            await session.SendPacketAsync(session.Character.GenerateSay(
                GameLanguageLocalizer[LanguageKey.WARNING_GIVEN, session.Account.Language,
                    warnPacket.Name ?? string.Empty, await PenaltyService.CountAsync(account.AccountId, PenaltyType.Warning)],
                SayColorType.Yellow));
        }
    }
}
