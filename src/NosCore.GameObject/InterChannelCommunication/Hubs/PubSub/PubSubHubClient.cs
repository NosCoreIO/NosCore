//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.WebApi;
using NosCore.GameObject.Infrastructure;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IMessage = NosCore.GameObject.InterChannelCommunication.Messages.IMessage;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.PubSub
{
    public class PubSubHubClient(MasterBus master, InterChannelNode node) : IPubSubHub
    {
        public Task<bool> SendMessageAsync(IMessage message) => SendMessagesAsync([message]);

        public Task<bool> SendMessagesAsync(List<IMessage> messages)
        {
            RequestInProgress.Settle();
            return master.RequestAsync<bool>(new PublishMessagesRequest(messages));
        }

        public Task<List<Subscriber>> GetSubscribersAsync() =>
            master.RequestAsync<List<Subscriber>>(new GetSubscribersRequest());

        public async Task<IReadOnlySet<long>> GetOnlineCharacterIdsAsync() =>
            await master.RequestAsync<HashSet<long>>(new GetOnlineCharacterIdsRequest());

        public async Task<bool> SubscribeAsync(Subscriber subscriber, string? address = null) =>
            await master.RequestAsync<bool?>(new SubscribeRequest(node.QueueName, subscriber, Address: address)) == true;

        public Task<bool?> ReclaimAsync(Subscriber subscriber, string? address = null) =>
            master.RequestAsync<bool?>(new SubscribeRequest(node.QueueName, subscriber, master.RequestTime, address));

        public async Task<bool> UnsubscribeAsync(long id, Guid registration)
        {
            try
            {
                return await master.RequestAsync<bool>(new UnsubscribeRequest(node.QueueName, id, registration));
            }
            catch
            {
                master.PendingReleases.Enqueue(new ReleasedSession(id, registration));
                throw;
            }
        }

        public Task<bool> DisconnectAccountAsync(string accountName)
        {
            RequestInProgress.Settle();
            return master.RequestAsync<bool>(new DisconnectAccountRequest(accountName));
        }
    }
}
