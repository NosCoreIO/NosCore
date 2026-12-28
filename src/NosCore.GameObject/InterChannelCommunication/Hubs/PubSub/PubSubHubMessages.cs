//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Messages;
using System;
using System.Collections.Generic;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;

public record PublishMessagesRequest(List<IMessage> Messages) : IMasterRequest;

public record GetSubscribersRequest : IMasterRequest;

public record SubscribeRequest(string ChannelKey, Subscriber Subscriber, bool IsReclaim = false, string? Address = null) : IMasterRequest;

public record UnsubscribeRequest(string ChannelKey, long Id, Guid Registration) : IMasterRequest;

public record DisconnectAccountRequest(string AccountName) : IMasterRequest;

public record ChannelMessage(IMessage Message);

public record OrderedChannelMessage(IMessage Message, string Subject);
