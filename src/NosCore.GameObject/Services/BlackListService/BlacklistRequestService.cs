//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.I18N;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BlackListService
{
    public interface IBlacklistRequestService
    {
        Task BlacklistAsync(ClientSession session, string characterName);

        Task BlacklistAsync(ClientSession session, BlInsPacket request);
    }

    public class BlacklistRequestService(IBlacklistHub blacklistHttpClient, IBlacklistCacheService blacklistCache,
            ISessionRegistry sessionRegistry, ILogger<BlacklistRequestService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : IBlacklistRequestService
    {
        public Task BlacklistAsync(ClientSession session, string characterName)
        {
            if (!sessionRegistry.TryGetCharacter(s => s.Name == characterName, out var target))
            {
                return session.SendPacketAsync(new InfoiPacket
                {
                    Message = Game18NConstString.UnknownCharacter
                });
            }

            return BlacklistAsync(session, new BlInsPacket { CharacterId = target.VisualId });
        }

        public async Task BlacklistAsync(ClientSession session, BlInsPacket request)
        {
            var result = await blacklistHttpClient.AddBlacklistAsync(new BlacklistRequest
            { CharacterId = session.Character.CharacterId, BlInsPacket = request });
            switch (result)
            {
                case LanguageKey.CANT_BLOCK_FRIEND:
                    await session.SendPacketAsync(new InfoiPacket
                    {
                        Message = Game18NConstString.CannotBlackListFriend
                    });
                    break;
                case LanguageKey.ALREADY_BLACKLISTED:
                    await session.SendPacketAsync(new InfoiPacket
                    {
                        Message = Game18NConstString.AlreadyBlacklisted
                    });
                    break;
                case LanguageKey.BLACKLIST_ADDED:
                    blacklistCache.Invalidate(session.Character.VisualId);
                    await session.SendPacketAsync(new InfoiPacket
                    {
                        Message = Game18NConstString.CharacterBlacklisted
                    });
                    await session.SendPacketAsync(await session.Character.GenerateBlinitAsync(blacklistHttpClient));
                    break;
                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.FRIEND_REQUEST_DISCONNECTED]);
                    break;
            }
        }
    }
}
