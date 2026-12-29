//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Messages;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;

public interface IPubSubHub
{
    Task<bool> SendMessageAsync(IMessage message);

    Task<bool> SendMessagesAsync(List<IMessage> messages);

    [RetrySafe]
    Task<List<Subscriber>> GetSubscribersAsync();

    // Friends and family see a traveller online between channels, even though neither can route a message to them.
    [RetrySafe]
    Task<IReadOnlySet<long>> GetOnlineCharacterIdsAsync();

    Task<bool> SubscribeAsync(Subscriber subscriber, string? address = null);

    // False means refused. Null means the request was too old or too far ahead of the master.
    Task<bool?> ReclaimAsync(Subscriber subscriber, string? address = null);

    Task<bool> UnsubscribeAsync(long id, Guid registration);

    // Asks the channel holding the account to close that session; false when nothing holds it.
    Task<bool> DisconnectAccountAsync(string accountName);
}
