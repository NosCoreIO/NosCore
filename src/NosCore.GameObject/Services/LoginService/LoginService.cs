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
            IPenaltyService penaltyService, IPasswordSignInService passwordSignIn, IDaoTransactionScope transactionScope, TimeProvider time)
        : ILoginService
    {
        private const int FullChannel = 20;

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

                var acc = useApiAuth
                    ? await accountDao.FirstOrDefaultAsync(s => s.Name == username)
                    : await passwordSignIn.SignInAsync(username, clientSession.Channel?.RemoteAddress,
                        account => account.MatchesPasswordHash(passwordToken));

                if (acc == null)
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
                        // With the code still to come, the world takes the account over once it was right.
                        var codeToCome = !useApiAuth && acc.HasMfa();
                        if (!codeToCome && connectedAccount.Any(x => x.Name == acc.Name))
                        {
                            connectedAccount = await TakeOverAsync(acc.Name);
                        }

                        if (!codeToCome && connectedAccount.Any(x => x.Name == acc.Name))
                        {
                            await clientSession.SendPacketAsync(new FailcPacket
                            {
                                Type = LoginFailType.AlreadyConnected
                            });
                            await clientSession.DisconnectAsync();
                            return;
                        }

                        if (!await accountDao.TrySaveLanguageAsync(transactionScope, acc.AccountId, language) || servers.Count <= 0)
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
                            var channelId = 0;
                            foreach (var server in world)
                            {
                                channelId++;
                                if (server.IsMaintenance && acc.Authority < AuthorityType.GameMaster)
                                {
                                    continue;
                                }

                                subpacket.Add(new NsTeStSubPacket
                                {
                                    Host = server.DisplayHost ?? server.Host,
                                    Port = server.DisplayPort ?? server.Port,
                                    Color = Crowdedness(connectedAccount.Count(x => x.ChannelId == server.Id), server.ConnectedAccountLimit),
                                    WorldCount = world.Key,
                                    WorldId = channelId,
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

                        if (!useApiAuth)
                        {
                            await authHttpClient.SetAwaitingWorldEntryAsync(acc.Name, clientSession.SessionId);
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

        // The client reads twentieths: a channel is shown as full from 20 on.
        private static int Crowdedness(int connected, int limit) =>
            Math.Min(connected * FullChannel / limit, FullChannel);

        // The session left behind by a client that was just closed is often still open; this login takes
        // the account over from it before answering.
        private async Task<List<Subscriber>> TakeOverAsync(string accountName)
        {
            var connected = new List<Subscriber>();
            await pubSubHub.TakeOverAccountAsync(accountName, async () =>
            {
                connected = await pubSubHub.GetSubscribersAsync();
                return connected.All(x => x.Name != accountName);
            }, time);
            return connected;
        }
    }
}
