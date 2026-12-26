//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;

public static class PubSubHubExtensions
{
    // Outlasts the time a master that restarted gives its channels to come back.
    private static readonly TimeSpan TakeOverTimeout = ChannelHub.ChannelHub.ReturnWindow.ToTimeSpan() + TimeSpan.FromSeconds(2);
    private static readonly TimeSpan TakeOverPoll = TimeSpan.FromMilliseconds(200);

    // Closes the account's other session and waits until it has let go, saved character and all, or
    // until the wait runs out. Whether it has let go is the caller's to say. The session may turn up only
    // during the wait, when its channel finds a master that restarted.
    public static async Task<bool> TakeOverAccountAsync(this IPubSubHub pubSubHub, string accountName,
        Func<Task<bool>> released, TimeProvider time)
    {
        var asked = false;
        var started = time.GetTimestamp();
        do
        {
            asked = asked || await pubSubHub.DisconnectAccountAsync(accountName);
            await Task.Delay(TakeOverPoll, time);
            if (await released())
            {
                return true;
            }
        } while (time.GetElapsedTime(started) < TakeOverTimeout);

        return false;
    }

    // Subscribers playing on a world server; the login and master channels subscribe too.
    public static async Task<List<Subscriber>> GetWorldSubscribersAsync(this IPubSubHub pubSubHub,
        IChannelHub channelHub)
    {
        var worldServerIds = (await channelHub.GetCommunicationChannels())
            .Where(c => c.Type == ServerType.WorldServer)
            .Select(c => c.Id)
            .ToHashSet();
        return (await pubSubHub.GetSubscribersAsync())
            .Where(s => worldServerIds.Contains(s.ChannelId))
            .ToList();
    }

    public static async Task<IReadOnlySet<long>> GetOnlineCharacterIdsAsync(this IPubSubHub pubSubHub) =>
        (await pubSubHub.GetSubscribersAsync())
        .Select(s => s.ConnectedCharacter?.Id)
        .OfType<long>()
        .ToHashSet();

    public static async Task<Subscriber?> GetWorldSubscriberAsync(this IPubSubHub pubSubHub, IChannelHub channelHub,
        long characterId) =>
        (await pubSubHub.GetWorldSubscribersAsync(channelHub))
        .FirstOrDefault(s => s.ConnectedCharacter?.Id == characterId);

    public static async Task<List<CharacterRelationStatus>> GetRelationStatusesAsync(this IPubSubHub pubSubHub,
        IChannelHub channelHub, IDao<CharacterDto, long> characterDao, List<CharacterRelationDto>? relations)
    {
        if (relations == null || relations.Count == 0)
        {
            return new List<CharacterRelationStatus>();
        }

        var online = (await pubSubHub.GetWorldSubscribersAsync(channelHub))
            .Select(s => s.ConnectedCharacter?.Id)
            .OfType<long>()
            .ToHashSet();
        var relatedIds = relations.Select(s => s.RelatedCharacterId).Distinct().ToList();
        var names = (await characterDao.Where(s => relatedIds.Contains(s.CharacterId)).ToListAsync())
            .ToDictionary(s => s.CharacterId, s => (string?)s.Name) ?? new Dictionary<long, string?>();

        return relations.Select(rel => new CharacterRelationStatus
        {
            CharacterName = names.GetValueOrDefault(rel.RelatedCharacterId),
            CharacterId = rel.RelatedCharacterId,
            IsConnected = online.Contains(rel.RelatedCharacterId),
            RelationType = rel.RelationType,
            CharacterRelationId = rel.CharacterRelationId
        }).ToList();
    }

    // For telling others about something already done: a master that does not answer is counted by the
    // metrics, and does not fail what was done.
    public static async Task AnnounceAsync(this IPubSubHub pubSubHub, List<IMessage> messages)
    {
        try
        {
            await pubSubHub.SendMessagesAsync(messages);
        }
        catch (MasterUnavailableException)
        {
        }
    }

    public static async Task AnnounceAsync(this IPubSubHub pubSubHub, IMessage message)
    {
        try
        {
            await pubSubHub.SendMessageAsync(message);
        }
        catch (MasterUnavailableException)
        {
        }
    }
}
