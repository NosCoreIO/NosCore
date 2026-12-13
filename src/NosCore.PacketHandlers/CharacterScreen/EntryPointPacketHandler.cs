//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.AuthService;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Shared.Authentication;
using NosCore.Dao.Interfaces;
using NosCore.Data.CommandPackets;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking;
using NosCore.Networking.SessionRef;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using NosCore.GameObject.Services.PenaltyService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.CharacterScreen
{
    public class EntryPointPacketHandler(IDao<AccountDto, long> accountDao,
            ILogger<EntryPointPacketHandler> logger, IAuthHub authHttpClient,
            IChannelHub channelHub, IPenaltyService penaltyService,
            ISessionRefHolder sessionRefHolder, ILogLanguageLocalizer<LogLanguageKey> logLanguage, IHasher hasher,
            ICharacterListService characterList)
        : PacketHandler<EntryPointPacket>, IWorldPacketHandler
    {
        public static async Task VerifyConnectionAsync(ClientSession clientSession, ILogger _logger, IAuthHub authHttpClient,
            IDao<AccountDto, long> accountDao, IChannelHub channelHub, IPenaltyService penaltyService, string accountName, Func<AccountDto, Task<bool>> authorize, ISessionRefHolder sessionRefHolder, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        {
            var account = await accountDao.FirstOrDefaultAsync(s => s.Name == accountName);

            if (account == null)
            {
                _logger.LogError(logLanguage[LogLanguageKey.INVALID_ACCOUNT], new
                {
                    accountName
                });
                await clientSession.DisconnectAsync();
                return;
            }

            if (!await authorize(account))
            {
                _logger.LogError(logLanguage[LogLanguageKey.INVALID_PASSWORD], new
                {
                    accountName
                });
                await clientSession.DisconnectAsync();
                return;
            }

            if (account.Authority < AuthorityType.User)
            {
                _logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_AUTHORITY], accountName, account.Authority);
                await clientSession.DisconnectAsync();
                return;
            }

            if (await penaltyService.IsBannedAsync(account.AccountId))
            {
                _logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_BANNED], accountName);
                await clientSession.DisconnectAsync();
                return;
            }

            if (account.Authority < AuthorityType.GameMaster && await channelHub.IsInMaintenanceAsync())
            {
                _logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_MAINTENANCE], accountName);
                await clientSession.DisconnectAsync();
                return;
            }

            if (!await clientSession.ClaimAccountAsync(account))
            {
                _logger.LogError(logLanguage[LogLanguageKey.ALREADY_CONNECTED], new
                {
                    accountName
                });
                await clientSession.DisconnectAsync();
                return;
            }

            var sessionMapping = sessionRefHolder
                .FirstOrDefault(s => s.Value.SessionId == clientSession.SessionId);
            if (!sessionMapping.Equals(default(KeyValuePair<string, RegionTypeMapping>)))
            {
                sessionMapping.Value.RegionType = account.Language;
            }
            clientSession.InitializeAccount(account);
        }

        public override async Task ExecuteAsync(EntryPointPacket packet, ClientSession clientSession)
        {
            if (!clientSession.HasAccount) // we bypass this when Create new char
            {
                var password = packet.Password ?? throw new InvalidOperationException();
                await VerifyConnectionAsync(clientSession, logger, authHttpClient,
                    accountDao, channelHub, penaltyService, packet.Name, password == "thisisgfmode"
                        ? async _ =>
                        {
                            var grant = await authHttpClient.RedeemWorldEntryAsync(packet.Name, clientSession.SessionId);
                            clientSession.MfaValidated = grant?.MfaValidated ?? false;
                            return grant != null;
                        }
                        : account => Task.FromResult(account.MatchesPassword(hasher, password)),
                    sessionRefHolder, logLanguage);
                if (!clientSession.HasAccount)
                {
                    return;
                }

                logger.LogInformation(logLanguage[LogLanguageKey.ACCOUNT_ARRIVED],
                    clientSession.Account.Name);
                if (!clientSession.MfaValidated && clientSession.Account.MfaSecret != null)
                {
                    await clientSession.SendPacketAsync(new GuriPacket
                    {
                        Type = GuriPacketType.TextInput,
                        Argument = 3,
                        EntityId = 0
                    });
                    return;
                }
            }

            await characterList.SendAsync(clientSession);
        }
    }
}
