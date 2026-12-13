//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Networking.SessionRef;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.ClientPackets.Infrastructure;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using NosCore.GameObject.Services.PenaltyService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.CharacterScreen
{
    public class DacPacketHandler(IDao<AccountDto, long> accountDao,
            ILogger<DacPacketHandler> logger, IAuthHub authHttpClient,
            IChannelHub channelHub, IPenaltyService penaltyService, ISessionRefHolder sessionRefHolder,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, ICharacterSelectionService characterSelection)
        : PacketHandler<DacPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(DacPacket packet, ClientSession clientSession)
        {
            await EntryPointPacketHandler.VerifyConnectionAsync(clientSession, logger, authHttpClient,
                accountDao, channelHub, penaltyService, packet.AccountName, async _ =>
                {
                    var grant = await authHttpClient.RedeemChannelChangeAsync(packet.AccountName);
                    clientSession.MfaValidated = grant?.MfaValidated ?? false;
                    return grant != null;
                }, sessionRefHolder, logLanguage);
            if (!clientSession.HasAccount)
            {
                return;
            }
            await characterSelection.SelectAsync(clientSession, packet.Slot);

            logger.LogInformation(logLanguage[LogLanguageKey.ACCOUNT_ARRIVED],
                clientSession.Account.Name);
        }
    }
}
