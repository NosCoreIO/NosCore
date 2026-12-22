//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Shared.Authentication;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Networking;
using NosCore.Networking.SessionRef;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.PenaltyService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AuthService
{
    public class WorldEntryService(IDao<AccountDto, long> accountDao, ILogger<WorldEntryService> logger, IAuthHub authHub,
            IChannelHub channelHub, IPenaltyService penaltyService, ISessionRefHolder sessionRefHolder,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IHasher hasher, ICharacterListService characterList,
            ICharacterSelectionService characterSelection, ISessionRegistry sessionRegistry,
            IOptions<WorldConfiguration> worldConfiguration, IPubSubHub pubSubHub, TimeProvider time)
        : IWorldEntryService
    {
        private static readonly TimeSpan TakeOverTimeout = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan TakeOverPoll = TimeSpan.FromMilliseconds(200);

        public async Task EnterAsync(ClientSession clientSession, string accountName, string? password)
        {
            if (!clientSession.HasAccount) // we bypass this when Create new char
            {
                var secret = password ?? throw new InvalidOperationException();
                await VerifyConnectionAsync(clientSession, accountName, secret == "thisisgfmode"
                        ? async _ =>
                        {
                            var grant = await authHub.RedeemWorldEntryAsync(accountName, clientSession.SessionId);
                            clientSession.Auth.MfaValidated = grant?.MfaValidated ?? false;
                            return grant != null;
                        }
                        : account => Task.FromResult(account.MatchesPassword(hasher, secret)), false);
                if (!clientSession.HasAccount)
                {
                    return;
                }

                logger.LogInformation(logLanguage[LogLanguageKey.ACCOUNT_ARRIVED],
                    clientSession.Account.Name);
                if (!clientSession.Auth.MfaValidated && clientSession.Account.MfaSecret != null)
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

        public async Task ChangeChannelAsync(ClientSession clientSession, string accountName, byte slot)
        {
            await VerifyConnectionAsync(clientSession, accountName, async _ =>
            {
                var grant = await authHub.RedeemChannelChangeAsync(accountName);
                clientSession.Auth.MfaValidated = grant?.MfaValidated ?? false;
                return grant != null;
            }, true);
            if (!clientSession.HasAccount)
            {
                return;
            }

            await characterSelection.SelectAsync(clientSession, slot);

            logger.LogInformation(logLanguage[LogLanguageKey.ACCOUNT_ARRIVED],
                clientSession.Account.Name);
        }

        private async Task VerifyConnectionAsync(ClientSession clientSession, string accountName, Func<AccountDto, Task<bool>> authorize,
            bool placeReserved)
        {
            var account = await accountDao.FirstOrDefaultAsync(s => s.Name == accountName);

            if (account == null)
            {
                logger.LogError(logLanguage[LogLanguageKey.INVALID_ACCOUNT], accountName);
                await clientSession.DisconnectAsync();
                return;
            }

            if (!await authorize(account))
            {
                logger.LogError(logLanguage[LogLanguageKey.INVALID_PASSWORD], accountName);
                await clientSession.DisconnectAsync();
                return;
            }

            if (account.Authority < AuthorityType.User)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_AUTHORITY], accountName, account.Authority);
                await clientSession.DisconnectAsync();
                return;
            }

            if (await penaltyService.IsBannedAsync(account.AccountId))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_BANNED], accountName);
                await clientSession.DisconnectAsync();
                return;
            }

            if (account.Authority < AuthorityType.GameMaster && await channelHub.IsInMaintenanceAsync())
            {
                logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_MAINTENANCE], accountName);
                await clientSession.DisconnectAsync();
                return;
            }

            if (account.Authority < AuthorityType.Moderator && clientSession.Channel is { } channel
                // A channel change reserved its place on the master before the source let the player go.
                && !sessionRegistry.TryAdmit(channel.Id, placeReserved ? int.MaxValue : worldConfiguration.Value.ConnectedAccountLimit))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_FULL], accountName);
                await clientSession.DisconnectAsync();
                return;
            }

            if (!await ClaimAsync(clientSession, account))
            {
                logger.LogError(logLanguage[LogLanguageKey.ALREADY_CONNECTED], accountName);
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

        // The login server closes the account's other session before it lets the player through, but a
        // channel that outlived a master restart can claim that session again just after the check. The
        // player who signed in last is the one kept, so that session is closed here instead.
        private async Task<bool> ClaimAsync(ClientSession clientSession, AccountDto account)
        {
            if (await clientSession.Auth.ClaimAsync(clientSession.SessionId, account))
            {
                return true;
            }

            if (!await pubSubHub.DisconnectAccountAsync(account.Name))
            {
                return await clientSession.Auth.ClaimAsync(clientSession.SessionId, account);
            }

            var started = time.GetTimestamp();
            while (time.GetElapsedTime(started) < TakeOverTimeout)
            {
                await Task.Delay(TakeOverPoll, time);
                if (await clientSession.Auth.ClaimAsync(clientSession.SessionId, account))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
