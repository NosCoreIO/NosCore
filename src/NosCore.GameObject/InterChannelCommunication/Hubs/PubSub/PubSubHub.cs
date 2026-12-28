//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.AuthService;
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
    public class PubSubHub(MasterClientList masterClientList, IMessageBus bus, MessagingConfiguration messaging, IClock clock,
        IAuthCodeService authCodeService)
        : IPubSubHub
    {
        // A handler's own bus sends once the handler is over, side by side with its answer: whoever got the answer
        // could publish again and have that arrive first.
        private readonly IMessageBus _bus = bus is MessageContext handler ? new MessageBus(handler.Runtime) : bus;

        public Task<bool> SendMessageAsync(IMessage message) => SendMessagesAsync([message]);

        public Task<bool> SendMessagesAsync(List<IMessage> messages) => BroadcastAsync(messages);

        public Task<List<Subscriber>> GetSubscribersAsync()
        {
            return Task.FromResult(masterClientList.ConnectedAccounts.SelectMany(x => x.Value.Values).ToList());
        }

        public Task<bool> SubscribeAsync(Subscriber subscriber) =>
            throw new InvalidOperationException("The master server is not a channel");

        public Task<bool> ReclaimAsync(Subscriber subscriber) =>
            throw new InvalidOperationException("The master server is not a channel");

        public Task<bool> UnsubscribeAsync(long id, string? movingAccount = null) =>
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

        public bool Subscribe(string channelKey, Subscriber subscriber, bool isReclaim = false)
        {
            if (subscriber.Name == null
                || !masterClientList.ConnectedAccounts.TryGetValue(channelKey, out var accounts)
                || !masterClientList.Channels.TryGetValue(channelKey, out var channel))
            {
                return false;
            }

            // An account no channel has claimed yet may still be playing on one that is finding its way back.
            if (!isReclaim && !masterClientList.AccountClaims.ContainsKey(subscriber.Name) && ChannelsAreReturning())
            {
                return false;
            }

            var claim = new AccountClaim(channelKey, subscriber.Id);
            var claimed = masterClientList.AccountClaims.GetOrAdd(subscriber.Name, claim);
            if (claimed != claim)
            {
                return false;
            }

            subscriber.ChannelId = channel.Id;
            var current = accounts.GetOrAdd(subscriber.Id, subscriber);
            if (current != subscriber)
            {
                if (current.Name != subscriber.Name)
                {
                    masterClientList.AccountClaims.TryRemove(new KeyValuePair<string, AccountClaim>(subscriber.Name, claim));
                    return false;
                }

                // What a channel says of a sign-in it still holds can be older than the choice of the character.
                subscriber.ConnectedCharacter ??= current.ConnectedCharacter;
                accounts[subscriber.Id] = subscriber;
            }

            if (isReclaim)
            {
                masterClientList.PlayersReturned(clock.GetCurrentInstant());
            }

            return true;
        }

        private bool ChannelsAreReturning() => masterClientList.ReturnTimeLeft(clock.GetCurrentInstant()) > Duration.Zero;

        public bool Unsubscribe(string channelKey, long id, string? movingAccount = null)
        {
            Subscriber? subscriber = null;
            if (masterClientList.ConnectedAccounts.TryGetValue(channelKey, out var accounts)
                && accounts.TryGetValue(id, out subscriber))
            {
                if ((movingAccount != null && movingAccount != subscriber.Name)
                    || !accounts.TryRemove(new KeyValuePair<long, Subscriber>(id, subscriber)))
                {
                    return false;
                }
            }

            // The registration can disappear after confirmation. A committed transfer still identifies
            // the account, source channel and session. A lost registration alone never activates a move.
            var name = subscriber?.Name ?? movingAccount;
            if (name == null)
            {
                return false;
            }

            var claim = new AccountClaim(channelKey, id);
            masterClientList.AccountClaims.TryRemove(new KeyValuePair<string, AccountClaim>(name, claim));
            if (masterClientList.AccountClaims.ContainsKey(name))
            {
                return false;
            }

            var released = authCodeService.ReleaseChannelChange(name, claim, movingAccount != null);
            if (released)
            {
                masterClientList.Expect(subscriber?.ConnectedCharacter, clock.GetCurrentInstant() + AuthCodeService.ChannelChangeLifetime);
            }

            return movingAccount == null || released;
        }

        public static async Task<Reply<bool>> Handle(PublishMessagesRequest request, PubSubHub hub) =>
            new(await hub.BroadcastAsync(request.Messages));

        public static async Task<Reply<List<Subscriber>>> Handle(GetSubscribersRequest _, PubSubHub hub) =>
            new(await hub.GetSubscribersAsync());

        public static async Task<Reply<bool>> Handle(DisconnectAccountRequest request, PubSubHub hub) =>
            new(await hub.DisconnectAccountAsync(request.AccountName));

        public static Reply<bool> Handle(SubscribeRequest request, PubSubHub hub) =>
            new(hub.Subscribe(request.ChannelKey, request.Subscriber, request.IsReclaim));

        public static Reply<bool> Handle(UnsubscribeRequest request, PubSubHub hub) =>
            new(hub.Unsubscribe(request.ChannelKey, request.Id, request.MovingAccount));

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
