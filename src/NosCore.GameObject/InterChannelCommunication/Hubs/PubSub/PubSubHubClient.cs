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

        public Task<bool> SubscribeAsync(Subscriber subscriber) =>
            master.RequestAsync<bool>(new SubscribeRequest(node.QueueName, subscriber));

        public Task<bool> ReclaimAsync(Subscriber subscriber) =>
            master.RequestAsync<bool>(new SubscribeRequest(node.QueueName, subscriber, true));

        public Task<bool> UnsubscribeAsync(long id, Guid registration) =>
            master.RequestAsync<bool>(new UnsubscribeRequest(node.QueueName, id, registration));

        public Task<bool> DisconnectAccountAsync(string accountName)
        {
            RequestInProgress.Settle();
            return master.RequestAsync<bool>(new DisconnectAccountRequest(accountName));
        }
    }
}
