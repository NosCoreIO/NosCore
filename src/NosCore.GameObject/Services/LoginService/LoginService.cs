//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Services.AuthService;
using Microsoft.Extensions.Options;
using NosCore.Core;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.WebApi;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Networking.SessionRef;
using NosCore.Packets.ClientPackets.Login;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;


namespace NosCore.GameObject.Services.LoginService
{
    public class LoginService(IOptions<LoginConfiguration> loginConfiguration, IDao<AccountDto, long> accountDao,
            IAuthHub authHttpClient,
            IPubSubHub pubSubHub, IChannelHub channelHub,
            IDao<CharacterDto, long> characterDao, ISessionRefHolder sessionRefHolder,
            IPenaltyService penaltyService, TimeProvider time)
        : ILoginService
    {
        // The session left behind by a client that was just closed is often still open; this
        // login takes the account over from it, saved character and all, before answering.
        private static readonly TimeSpan TakeOverTimeout = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan TakeOverPoll = TimeSpan.FromMilliseconds(200);

        public async Task LoginAsync(string? username, string? md5String, ClientVersionSubPacket? clientVersion,
            Networking.ClientSession.ClientSession clientSession, string passwordToken, bool useApiAuth, RegionType language)
        {
            try
            {
                clientSession.SessionId = clientSession.Channel?.Id != null
                    ? sessionRefHolder[clientSession.Channel.Id].SessionId : 0;


                if (((loginConfiguration.Value.ClientVersion != null) &&
                        (clientVersion != loginConfiguration.Value.ClientVersion))
                    || ((loginConfiguration.Value.Md5String != null) && (md5String != loginConfiguration.Value.Md5String)))
                {
                    await clientSession.SendPacketAsync(new FailcPacket
                    {
                        Type = LoginFailType.OldClient
                    });
                    await clientSession.DisconnectAsync();
                    return;
                }

                if (useApiAuth)
                {
                    username = await authHttpClient.GetAwaitingConnectionAsync(null, passwordToken, clientSession.SessionId);
                }

                var acc = await accountDao.FirstOrDefaultAsync(s => s.Name == username);

                if ((acc == null)
                    || (!useApiAuth && !acc.MatchesPasswordHash(passwordToken)))
                {
                    await clientSession.SendPacketAsync(new FailcPacket
                    {
                        Type = LoginFailType.AccountOrPasswordWrong
                    });
                    await clientSession.DisconnectAsync();
                    return;
                }

                var authority = await penaltyService.IsBannedAsync(acc.AccountId) ? AuthorityType.Banned : acc.Authority;
                switch (authority)
                {
                    case AuthorityType.Banned:
                        await clientSession.SendPacketAsync(new FailcPacket
                        {
                            Type = LoginFailType.Banned
                        });
                        break;
                    case AuthorityType.Closed:
                    case AuthorityType.Unconfirmed:
                        await clientSession.SendPacketAsync(new FailcPacket
                        {
                            Type = LoginFailType.CantConnect
                        });
                        break;
                    default:
                        var connectedAccount = await pubSubHub.GetSubscribersAsync();
                        var comChannels = await channelHub.GetCommunicationChannels();
                        var servers = comChannels.Where(x => x.IsListed()).OrderBy(x => x.ServerId).ThenBy(x => x.Id).ToList();
                        if (connectedAccount.Any(x => x.Name == acc.Name))
                        {
                            connectedAccount = await TakeOverAsync(acc.Name);
                            // The closed session saved the account on its way out; writing back the copy
                            // read before it would undo that save.
                            var accountId = acc.AccountId;
                            acc = await accountDao.FirstOrDefaultAsync(s => s.AccountId == accountId) ?? acc;
                        }

                        if (connectedAccount.Any(x => x.Name == acc.Name))
                        {
                            await clientSession.SendPacketAsync(new FailcPacket
                            {
                                Type = LoginFailType.AlreadyConnected
                            });
                            await clientSession.DisconnectAsync();
                            return;
                        }

                        acc.Language = language;

                        var savedAccount = await accountDao.TryInsertOrUpdateAsync(acc);
                        if (savedAccount == null || servers.Count <= 0)
                        {
                            await clientSession.SendPacketAsync(new FailcPacket
                            {
                                Type = LoginFailType.CantConnect
                            });
                            await clientSession.DisconnectAsync();
                            return;
                        }

                        if (servers.Count(s => !s.IsMaintenance) == 0 && acc.Authority < AuthorityType.GameMaster)
                        {
                            await clientSession.SendPacketAsync(new FailcPacket
                            {
                                Type = LoginFailType.Maintenance
                            });
                            await clientSession.DisconnectAsync();
                            return;
                        }

                        var subpacket = new List<NsTeStSubPacket?>();
                        var nstest = new NsTestPacket
                        {
                            AccountName = username,
                            SubPacket = subpacket,
                            SessionId = clientSession.SessionId,
                            Unknown = useApiAuth ? 2 : (int?)null,
                            RegionType = language
                        };
                        foreach (var world in servers.GroupBy(s => s.ServerId))
                        {
                            var channelId = 1;
                            foreach (var server in world)
                            {
                                subpacket.Add(new NsTeStSubPacket
                                {
                                    Host = server.DisplayHost ?? server.Host,
                                    Port = server.DisplayPort ?? server.Port,
                                    Color = connectedAccount.Count(x => x.ChannelId == server.Id) * 20 / (server.ConnectedAccountLimit + 1),
                                    WorldCount = world.Key,
                                    WorldId = channelId++,
                                    Name = server.Name,
                                });
                            }
                        }

                        var characterCounts = (await characterDao.Where(o => o.AccountId == acc.AccountId && o.State == CharacterState.Active).ToListAsync())
                            .GroupBy(o => o.ServerId)
                            .ToDictionary(g => g.Key, g => g.Count());
                        var listed = servers.Select(s => s.ServerId).Distinct()
                            .Where(characterCounts.ContainsKey)
                            .Take(nstest.ServerCharacters.Count)
                            .Select((serverId, index) => (serverId, index));
                        foreach (var (serverId, index) in listed)
                        {
                            nstest.ServerCharacters[index].WorldId = serverId;
                            nstest.ServerCharacters[index].CharacterCount = (byte)characterCounts[serverId];
                        }

                        await clientSession.SendPacketAsync(nstest);
                        return;
                }

                await clientSession.DisconnectAsync();
            }
            catch
            {
                await clientSession.SendPacketAsync(new FailcPacket
                {
                    Type = LoginFailType.UnhandledError
                });
                throw;
            }
        }

        // The accounts connected once the account's session is gone, or as they stand when it
        // outlasts the wait.
        private async Task<List<Subscriber>> TakeOverAsync(string accountName)
        {
            await pubSubHub.DisconnectAccountAsync(accountName);
            var started = time.GetTimestamp();
            while (true)
            {
                await Task.Delay(TakeOverPoll, time);
                var connected = await pubSubHub.GetSubscribersAsync();
                if (connected.All(x => x.Name != accountName) || time.GetElapsedTime(started) >= TakeOverTimeout)
                {
                    return connected;
                }
            }
        }
    }
}
