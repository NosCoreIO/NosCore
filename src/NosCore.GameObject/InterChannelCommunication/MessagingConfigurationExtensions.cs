//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.InterChannelCommunication;

public static class MessagingConfigurationExtensions
{
    public static Uri QueueUri(this MessagingConfiguration configuration, string queueName) =>
        configuration.Transport == MessagingTransport.RabbitMq
            ? new Uri($"rabbitmq://queue/{queueName}")
            : new Uri($"postgresql://{queueName}");

    public static Uri NewsQueueUri(this MessagingConfiguration configuration, string queueName) =>
        configuration.QueueUri(InterChannelNode.NewsQueueOf(queueName));
}
