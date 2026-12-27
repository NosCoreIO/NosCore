//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.RemoteCharacterService;
using NosCore.Packets.Enumerations;
using NosCore.Core.I18N;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class KickPacketHandler(IRemoteCharacterService remoteCharacterService, IPenaltyService penaltyService,
            IGameLanguageLocalizer gameLanguageLocalizer)
        : PenaltyCommandHandler<KickPacket>(penaltyService, gameLanguageLocalizer)
    {
        protected override async Task ApplyAsync(KickPacket kickPacket, AccountDto account, ClientSession session)
        {
            if (!await remoteCharacterService.KickAccountAsync(account.Name))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerIsNotLoggedIn));
                return;
            }

            await session.ConfirmAsync(GameLanguageLocalizer, kickPacket, kickPacket.Name);
        }
    }
}
