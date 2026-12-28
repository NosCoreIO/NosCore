//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.FriendService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CatchUpService;

// News that leaves a player holding old data when it is lost has its part here.
public sealed class CatchUpService(ISessionRegistry sessionRegistry, IPubSubHub pubSubHub, IPenaltyService penaltyService,
        IFamilyService familyService, IFamilyNewsService familyNews, IFriendListService friendList,
        IBlacklistCacheService blacklistCache, IMailHub mailHub, ILogger<CatchUpService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    : ICatchUpService
{
    // Everyone at once would swamp the master that has just come back, and one after another is slow on a full channel.
    private const int PlayersAtOnce = 10;

    public async Task CatchUpAsync(bool friendsOnly = false)
    {
        try
        {
            foreach (var group in sessionRegistry.GetAllSessions().Select(s => s.Sender).OfType<ClientSession>().Chunk(PlayersAtOnce))
            {
                await Task.WhenAll(group.Select(session => CatchUpAsync(session, friendsOnly)));
            }
        }
        catch (Exception ex) when (IsPassing(ex))
        {
            throw new CatchUpInterruptedException(ex);
        }
    }

    private async Task CatchUpAsync(ClientSession session, bool friendsOnly)
    {
        using var packetLock = await session.PacketLock.AcquireAsync();
        if (!session.HasAccount || session.IsClosing)
        {
            return;
        }

        try
        {
            if (friendsOnly)
            {
                if (session.HasPlayerEntity && session.IsInGame)
                {
                    await session.News.RefreshListsAsync(session, pubSubHub, () => friendList.RefreshAsync(session.Character));
                }

                return;
            }

            if (await penaltyService.IsBannedElsewhereAsync(session.Account.AccountId))
            {
                await session.DisconnectAsync();
                return;
            }

            if (!session.HasPlayerEntity)
            {
                return;
            }

            // Read for each player: the wait for their packets can be long, and marks told meanwhile are newer.
            await session.News.RefreshListsAsync(session, pubSubHub, async () =>
            {
                var online = await pubSubHub.GetOnlineCharacterIdsAsync();
                await RefreshFamilyAsync(session, online);
                if (session.IsInGame)
                {
                    await friendList.RefreshAsync(session.Character, online);
                }
            });

            if (!session.IsInGame)
            {
                // Entering the game reads the lists itself.
                return;
            }

            await session.SendPacketAsync(BlacklistPackets.GenerateBlinit(await blacklistCache.RefreshAsync(session.Character)));
            await RefreshMailAsync(session);
        }
        catch (InvalidOperationException) when (!session.HasPlayerEntity)
        {
        }
        catch (Exception ex) when (!IsPassing(ex))
        {
            logger.LogError(ex, logLanguage[LogLanguageKey.CATCH_UP_FAILED], session.SessionId);
        }
    }

    private static bool IsPassing(Exception exception) =>
        exception is MasterUnavailableException || TransientFailureRetryPolicy.IsTransient(exception);

    private async Task RefreshFamilyAsync(ClientSession session, IReadOnlySet<long> online)
    {
        var characterId = session.Character.CharacterId;
        var held = session.Character.Family;
        var stored = await familyService.GetFamilyAsync(characterId);
        if ((stored ?? held) is not { } family)
        {
            return;
        }

        var change = new FamilyChangedData { FamilyId = family.FamilyId };
        if (stored?.FamilyId != held?.FamilyId || stored?.AuthorityOf(characterId) != held?.AuthorityOf(characterId))
        {
            change.CharacterIds.Add(characterId);
        }
        else if (family.FamilyLevel > held?.FamilyLevel)
        {
            change.ReachedFamilyLevel = family.FamilyLevel;
        }

        await familyNews.TellAsync(session, change, new Lazy<Task<IReadOnlySet<long>>>(Task.FromResult(online)));
        if (stored != null && change.CharacterIds.Count == 0)
        {
            await session.SendPacketAsync(new FhisStcPacket());
        }
    }

    private async Task RefreshMailAsync(ClientSession session)
    {
        var mails = await mailHub.GetMails(-1, session.Character.CharacterId, false);
        if (await session.GenerateMailAsync(mails))
        {
            await session.TellUnreadMailAsync(mails);
        }
    }
}
