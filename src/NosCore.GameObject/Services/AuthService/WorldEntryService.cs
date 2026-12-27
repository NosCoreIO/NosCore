//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.PenaltyService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AuthService
{
    public class WorldEntryService(IDao<AccountDto, long> accountDao, IDaoTransactionScope daoTransactionScope, ILogger<WorldEntryService> logger, IAuthHub authHub,
            IChannelHub channelHub, IPenaltyService penaltyService, ISessionRefHolder sessionRefHolder,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, ICharacterListService characterList,
            ICharacterSelectionService characterSelection, ISessionRegistry sessionRegistry,
            IOptions<WorldConfiguration> worldConfiguration, IPubSubHub pubSubHub, TimeProvider time)
        : IWorldEntryService
    {
        private static readonly TimeSpan HandOverWait = TimeSpan.FromSeconds(10);

        private static readonly TimeSpan ReadingTime = TimeSpan.FromSeconds(10);

        public async Task EnterAsync(ClientSession clientSession, string accountName)
        {
            if (!clientSession.HasAccount) // we bypass this when Create new char
            {
                // Only a session the login server has just accepted gets in, whichever way it logged in. The
                // password was checked there and is not checked again.
                await VerifyConnectionAsync(clientSession, accountName, async () =>
                {
                    var grant = await authHub.RedeemWorldEntryAsync(accountName, clientSession.SessionId);
                    clientSession.Auth.MfaValidated = grant?.MfaValidated ?? false;
                    return grant != null;
                }, false);
                if (!clientSession.HasAccount || clientSession.AwaitsCode)
                {
                    return;
                }

                logger.LogInformation(logLanguage[LogLanguageKey.ACCOUNT_ARRIVED],
                    clientSession.Account.Name);
            }

            await characterList.SendAsync(clientSession);
        }

        public async Task EnterWithCodeAsync(ClientSession clientSession)
        {
            clientSession.Auth.MfaValidated = true;
            var account = clientSession.Account;
            if (!await SignInAsync(clientSession, account))
            {
                return;
            }

            logger.LogInformation(logLanguage[LogLanguageKey.ACCOUNT_ARRIVED], account.Name);
            await characterList.SendAsync(clientSession);
        }

        public async Task ChangeChannelAsync(ClientSession clientSession, string accountName, byte slot)
        {
            await VerifyConnectionAsync(clientSession, accountName, async () =>
            {
                var grant = await authHub.RedeemChannelChangeAsync(accountName, clientSession.SessionId);
                clientSession.Auth.MfaValidated = grant?.MfaValidated ?? false;
                if (grant == null)
                {
                    return false;
                }

                await LetPreviousSessionFinishAsync(accountName);
                return true;
            }, true);
            if (!clientSession.HasAccount || clientSession.AwaitsCode)
            {
                return;
            }

            await characterSelection.SelectAsync(clientSession, slot);

            logger.LogInformation(logLanguage[LogLanguageKey.ACCOUNT_ARRIVED],
                clientSession.Account.Name);
        }

        // A player handed over to the channel they were already on can arrive while their previous session is
        // still leaving, and its last steps would take the new session's Miniland with them.
        private async Task LetPreviousSessionFinishAsync(string accountName)
        {
            var leaving = sessionRegistry.GetAllSessions()
                .Where(s => s.AccountName == accountName)
                .Select(s => s.Sender)
                .OfType<ClientSession>()
                .Where(s => s.IsHandedOver)
                .Select(s => s.Disconnected)
                .ToList();
            try
            {
                await Task.WhenAll(leaving).WaitAsync(HandOverWait, time);
            }
            catch (TimeoutException)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.HANDED_OVER_SESSION_STILL_LEAVING], accountName);
            }
        }

        private async Task VerifyConnectionAsync(ClientSession clientSession, string accountName, Func<Task<bool>> authorize,
            bool placeReserved)
        {
            var account = await accountDao.FirstOrDefaultAsync(s => s.Name == accountName);

            if (account == null)
            {
                logger.LogError(logLanguage[LogLanguageKey.INVALID_ACCOUNT], accountName);
                await RefuseAsync(clientSession, Game18NConstString.PleaseLogAgain);
                return;
            }

            if (!await authorize())
            {
                logger.LogError(logLanguage[LogLanguageKey.INVALID_PASSWORD], accountName);
                await RefuseAsync(clientSession, Game18NConstString.PleaseLogAgain);
                return;
            }

            if (account.Authority < AuthorityType.User)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_AUTHORITY], accountName, account.Authority);
                await RefuseAsync(clientSession, Game18NConstString.PlayingNotAllowed);
                return;
            }

            if (await penaltyService.IsBannedAsync(account.AccountId))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_BANNED], accountName);
                await RefuseAsync(clientSession, Game18NConstString.PlayingNotAllowed);
                return;
            }

            if (account.Authority < AuthorityType.GameMaster && await channelHub.IsInMaintenanceAsync())
            {
                logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_MAINTENANCE], accountName);
                await RefuseAsync(clientSession, Game18NConstString.ServerMaintenance);
                return;
            }

            if (account.Authority < AuthorityType.Moderator && clientSession.Channel is { } channel
                // A channel change reserved its place on the master before the source let the player go.
                && !sessionRegistry.TryAdmit(channel.Id, placeReserved ? int.MaxValue : worldConfiguration.Value.ConnectedAccountLimit))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_FULL], accountName);
                await RefuseAsync(clientSession, Game18NConstString.ServerClosed);
                return;
            }

            // Someone who only knows the password must not end the owner's session, so nothing is claimed yet.
            if (account.HasMfa() && !clientSession.Auth.MfaValidated)
            {
                clientSession.AwaitCode(account);
                await clientSession.SendPacketAsync(new GuriPacket
                {
                    Type = GuriPacketType.TextInput,
                    Argument = 3,
                    EntityId = 0
                });
                return;
            }

            await SignInAsync(clientSession, account);
        }

        private async Task<bool> SignInAsync(ClientSession clientSession, AccountDto account)
        {
            if (!await ClaimAsync(clientSession, account))
            {
                logger.LogError(logLanguage[LogLanguageKey.ALREADY_CONNECTED], account.Name);
                clientSession.Account = null;
                await RefuseAsync(clientSession, Game18NConstString.AccountIsInUse);
                return false;
            }

            var sessionMapping = sessionRefHolder
                .FirstOrDefault(s => s.Value.SessionId == clientSession.SessionId);
            if (!sessionMapping.Equals(default(KeyValuePair<string, RegionTypeMapping>)))
            {
                sessionMapping.Value.RegionType = account.Language;
            }
            if (!clientSession.InitializeAccount(await TakeOverAsync(account.AccountId)))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_STOPPING], account.Name);
                await RefuseAsync(clientSession, Game18NConstString.ServerClosed);
                return false;
            }

            return true;
        }

        // The client puts its own "connection lost" over the reason as soon as the connection ends, so it stays
        // open until the player has read why.
        private async Task RefuseAsync(ClientSession clientSession, Game18NConstString reason)
        {
            await clientSession.SendPacketAsync(new InfoiPacket { Message = reason });
            _ = CloseOnceReadAsync(clientSession);
        }

        private async Task CloseOnceReadAsync(ClientSession clientSession)
        {
            try
            {
                await clientSession.Disconnected.WaitAsync(ReadingTime, time);
            }
            catch (TimeoutException)
            {
                await clientSession.DisconnectAsync();
            }
        }

        // From here on a session left behind on another channel can no longer save, so what is read afterwards,
        // the bank and the characters, stays true.
        private async Task<AccountDto> TakeOverAsync(long accountId)
        {
            var playSessionId = Guid.NewGuid();
            await using (var transaction = daoTransactionScope.Begin())
            {
                var stored = await ReadAsync(accountId);
                stored.PlaySessionId = playSessionId;
                await accountDao.TryInsertOrUpdateAsync(stored).OrFailAsync("Account take-over");
                await transaction.CommitAsync();
            }

            var account = await ReadAsync(accountId);
            account.PlaySessionId = playSessionId;
            return account;
        }

        private async Task<AccountDto> ReadAsync(long accountId) =>
            await accountDao.FirstOrDefaultAsync(a => a.AccountId == accountId)
            ?? throw new InvalidOperationException($"Account {accountId} is gone.");

        // The login server closes the account's other session before it lets the player through, but a
        // channel that outlived a master restart can claim that session again just after the check. The
        // player who signed in last is the one kept, so that session is closed here instead.
        private async Task<bool> ClaimAsync(ClientSession clientSession, AccountDto account)
        {
            if (await clientSession.Auth.ClaimAsync(clientSession.SessionId, account))
            {
                return true;
            }

            return await pubSubHub.TakeOverAccountAsync(account.Name,
                () => clientSession.Auth.ClaimAsync(clientSession.SessionId, account), time);
        }
    }
}
