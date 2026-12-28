//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Wolverine;
using Wolverine.Runtime;
using IMessage = NosCore.GameObject.InterChannelCommunication.Messages.IMessage;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.PubSub
{
    public class PubSubHub(MasterClientList masterClientList, IMessageBus bus, MessagingConfiguration messaging, IClock clock)
        : IPubSubHub
    {
        // A handler's own bus sends once the handler is over, side by side with its answer: whoever got the answer
        // could publish again and have that arrive first.
        private readonly IMessageBus _bus = bus is MessageContext handler ? new MessageBus(handler.Runtime) : bus;

        public Task<bool> SendMessageAsync(IMessage message) => SendMessagesAsync([message]);

        public Task<bool> SendMessagesAsync(List<IMessage> messages) => BroadcastAsync(messages);

        public Task<List<Subscriber>> GetSubscribersAsync()
        {
            // A sign-in's registration stays with the master and the world that holds it.
            return Task.FromResult(masterClientList.ConnectedAccounts.SelectMany(x => x.Value.Values)
                .Select(s => new Subscriber
                {
                    Id = s.Id,
                    Name = s.Name,
                    Language = s.Language,
                    ChannelId = s.ChannelId,
                    ConnectedCharacter = s.ConnectedCharacter
                }).ToList());
        }

        public Task<IReadOnlySet<long>> GetOnlineCharacterIdsAsync() =>
            Task.FromResult<IReadOnlySet<long>>(OnlineCharacterIds());

        private HashSet<long> OnlineCharacterIds()
        {
            var online = new HashSet<long>();
            lock (masterClientList.AccountChanges)
            {
                bool Leaving(long id, Guid registration) =>
                    masterClientList.Departures.TryGetValue(id, out var departure) && departure.Registration == registration;

                foreach (var accounts in masterClientList.ConnectedAccounts.Values)
                {
                    foreach (var player in accounts.Values)
                    {
                        if (player.ConnectedCharacter is { } character && !Leaving(character.Id, player.Registration))
                        {
                            online.Add(character.Id);
                        }
                    }
                }

                // Nobody holds the account between the source's release and the destination's sign-in.
                var now = clock.GetCurrentInstant();
                foreach (var wait in masterClientList.Expected.Values)
                {
                    if (wait.DestinationId != null && wait.Until > now && !Leaving(wait.Character.Id, wait.SourceRegistration))
                    {
                        online.Add(wait.Character.Id);
                    }
                }
            }

            return online;
        }

        public Task<bool> SubscribeAsync(Subscriber subscriber, string? address = null) =>
            throw new InvalidOperationException("The master server is not a channel");

        public Task<bool?> ReclaimAsync(Subscriber subscriber, string? address = null) =>
            throw new InvalidOperationException("The master server is not a channel");

        public Task<bool> UnsubscribeAsync(long id, Guid registration) =>
            throw new InvalidOperationException("The master server is not a channel");

        public async Task<bool> DisconnectAccountAsync(string accountName)
        {
            if (!masterClientList.AccountClaims.TryGetValue(accountName, out var claim))
            {
                return false;
            }

            await _bus.EndpointFor(messaging.NewsQueueUri(claim.ChannelKey)).SendAsync(new ChannelMessage(new DisconnectSessionData
            {
                SessionId = claim.SessionId,
                AccountName = accountName,
            }));
            return true;
        }

        public bool Subscribe(string channelKey, Subscriber subscriber, Instant? reclaimedAt = null, string? address = null) =>
            SubscribeAccount(channelKey, subscriber, reclaimedAt, address) == true;

        private bool? SubscribeAccount(string channelKey, Subscriber subscriber, Instant? reclaimedAt, string? address)
        {
            lock (masterClientList.AccountChanges)
            {
                return TrySubscribe(channelKey, subscriber, reclaimedAt, address);
            }
        }

        private bool? TrySubscribe(string channelKey, Subscriber subscriber, Instant? reclaimedAt, string? address)
        {
            if (subscriber.Name == null
                || !masterClientList.ConnectedAccounts.TryGetValue(channelKey, out var accounts)
                || !masterClientList.Channels.TryGetValue(channelKey, out var channel))
            {
                return false;
            }

            if (reclaimedAt is { } sent)
            {
                var age = clock.GetCurrentInstant() - sent;
                if (age > MasterClientList.ReclaimWindow || age < -MasterClientList.ReclaimWindow)
                {
                    return null;
                }
            }

            // A delayed character update cannot start a session. Only a live world can reclaim a missing one.
            if (reclaimedAt == null && !masterClientList.AccountClaims.ContainsKey(subscriber.Name)
                && (subscriber.ConnectedCharacter != null || ChannelsAreReturning()))
            {
                return false;
            }

            var claim = new AccountClaim(channelKey, subscriber.Id, subscriber.Registration);
            if (masterClientList.WasReleased(claim))
            {
                return false;
            }

            var claimed = masterClientList.AccountClaims.GetOrAdd(subscriber.Name, claim);
            if (claimed != claim)
            {
                return false;
            }

            subscriber.ChannelId = channel.Id;
            var current = accounts.GetOrAdd(subscriber.Id, subscriber);
            if (current != subscriber)
            {
                if (current.Name != subscriber.Name || current.Registration != subscriber.Registration)
                {
                    masterClientList.AccountClaims.TryRemove(new KeyValuePair<string, AccountClaim>(subscriber.Name, claim));
                    return false;
                }

                // What a channel says of a sign-in it still holds can be older than the choice of the character.
                subscriber.ConnectedCharacter ??= current.ConnectedCharacter;
                accounts[subscriber.Id] = subscriber;
            }

            if (address != null)
            {
                masterClientList.RegisterAddress(subscriber.Name, subscriber.Registration, address);
            }

            if (subscriber.ConnectedCharacter is { } character)
            {
                // A late return corrects a missed heartbeat. It cannot undo that sign-in's explicit sign-out.
                if (masterClientList.Departures.TryGetValue(character.Id, out var departure)
                    && (!departure.Reported || departure.Registration != subscriber.Registration))
                {
                    masterClientList.Departures.Remove(character.Id);
                }

                // The source can report the same sign-in again while it is handing the player over.
                if (masterClientList.Expected.TryGetValue(character.Id, out var expected) && !expected.StillTravelling(subscriber))
                {
                    masterClientList.Expected.TryRemove(new KeyValuePair<long, ExpectedCharacter>(character.Id, expected));
                }
            }

            if (reclaimedAt != null)
            {
                masterClientList.PlayersReturned(clock.GetCurrentInstant());
            }

            return true;
        }

        private bool ChannelsAreReturning() => masterClientList.ReturnTimeLeft(clock.GetCurrentInstant()) > Duration.Zero;

        public bool Unsubscribe(string channelKey, long id, Guid registration) =>
            masterClientList.Release(channelKey, id, registration, clock.GetCurrentInstant());

        public static async Task<Reply<bool>> Handle(PublishMessagesRequest request, PubSubHub hub) =>
            new(await hub.BroadcastAsync(request.Messages));

        public static async Task<Reply<List<Subscriber>>> Handle(GetSubscribersRequest _, PubSubHub hub) =>
            new(await hub.GetSubscribersAsync());

        public static Reply<HashSet<long>> Handle(GetOnlineCharacterIdsRequest _, PubSubHub hub) =>
            new(hub.OnlineCharacterIds());

        public static async Task<Reply<bool>> Handle(DisconnectAccountRequest request, PubSubHub hub) =>
            new(await hub.DisconnectAccountAsync(request.AccountName));

        public static Reply<bool?> Handle(SubscribeRequest request, PubSubHub hub) =>
            new(hub.SubscribeAccount(request.ChannelKey, request.Subscriber, request.ReclaimedAt, request.Address));

        public static Reply<bool> Handle(UnsubscribeRequest request, PubSubHub hub) =>
            new(hub.Unsubscribe(request.ChannelKey, request.Id, request.Registration));

        // The sending channel is a recipient too: a whisper, shout or GM command aimed at someone
        // on the sender's own channel is only delivered through this round trip.
        private async Task<bool> BroadcastAsync(List<IMessage> messages)
        {
            var recipients = masterClientList.Channels
                .Where(c => c.Value.Type == ServerType.WorldServer)
                .Select(c => c.Key);
            foreach (var channelKey in recipients)
            {
                var endpoint = _bus.EndpointFor(messaging.NewsQueueUri(channelKey));
                foreach (var message in messages)
                {
                    await (message is IOrderedMessage ordered
                        ? endpoint.SendAsync(new OrderedChannelMessage(ordered, ordered.Subject))
                        : endpoint.SendAsync(new ChannelMessage(message)));
                }
            }

            return true;
        }
    }
}
