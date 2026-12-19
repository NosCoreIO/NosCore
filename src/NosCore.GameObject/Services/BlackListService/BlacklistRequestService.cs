//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.Group;
using NosCore.Shared.Enumerations;
using System;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;
using NosCore.Core.I18N;
using NosCore.Packets.ServerPackets.UI;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.BlackListService
{
    public interface IBlacklistRequestService
    {
        Task BlacklistAsync(ClientSession session, string characterName);

        Task BlacklistAsync(ClientSession session, BlInsPacket request);

        Task UnblacklistAsync(ClientSession session, long characterId);
    }

    public class BlacklistRequestService(IBlacklistHub blacklistHttpClient, IBlacklistCacheService blacklistCache,
            ISessionRegistry sessionRegistry, ILogger<BlacklistRequestService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IGameLanguageLocalizer gameLanguageLocalizer)
        : IBlacklistRequestService
    {
        public async Task UnblacklistAsync(ClientSession session, long characterId)
        {
            var list = await blacklistHttpClient.GetBlacklistedAsync(session.Character.VisualId);
            var relation = list.FirstOrDefault(s => s.CharacterId == characterId);
            if (relation == null)
            {
                await session.SendPacketAsync(new InfoPacket
                {
                    Message = gameLanguageLocalizer[LanguageKey.NOT_IN_BLACKLIST, session.Account.Language]
                });
                return;
            }

            await blacklistHttpClient.DeleteAsync(relation.CharacterRelationId);
            blacklistCache.Invalidate(session.Character.VisualId);
            await session.SendPacketAsync(await session.Character.GenerateBlinitAsync(blacklistHttpClient));
        }

        public Task BlacklistAsync(ClientSession session, string characterName)
        {
            if (!sessionRegistry.TryGetCharacter(s => s.Name == characterName, out var target))
            {
                return session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.UnknownCharacter));
            }

            return BlacklistAsync(session, new BlInsPacket { CharacterId = target.VisualId });
        }

        public async Task BlacklistAsync(ClientSession session, BlInsPacket request)
        {
            var group = session.Character.Group;
            if (group.Count > 1 && group.ContainsKey(Tuple.Create(VisualType.Player, request.CharacterId)))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(group.Type == GroupType.Group
                    ? Game18NConstString.CannotBlackListGroup
                    : Game18NConstString.CannotBlackListTeam));
                return;
            }

            var result = await blacklistHttpClient.AddBlacklistAsync(new BlacklistRequest
            { CharacterId = session.Character.CharacterId, BlInsPacket = request });
            switch (result)
            {
                case LanguageKey.CANT_BLOCK_FRIEND:
                    await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CannotBlackListFriend));
                    break;
                case LanguageKey.CANT_BLOCK_FAMILY_MEMBER:
                    await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CannotBlackListFamily));
                    break;
                case LanguageKey.BLACKLIST_FULL:
                    await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.MaximumBlacklistReached));
                    break;
                case LanguageKey.ALREADY_BLACKLISTED:
                    await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CharacterAlreadyBlacklisted));
                    break;
                case LanguageKey.BLACKLIST_ADDED:
                    blacklistCache.Invalidate(session.Character.VisualId);
                    await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CharacterBlacklisted));
                    await session.SendPacketAsync(await session.Character.GenerateBlinitAsync(blacklistHttpClient));
                    break;
                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.FRIEND_REQUEST_DISCONNECTED]);
                    break;
            }
        }
    }
}
