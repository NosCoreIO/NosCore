using System;

namespace NosCore.GameObject.InterChannelCommunication.Messages
{
    public class RelationsChangedData : IOrderedMessage
    {
        public long CharacterId { get; set; }

        public string Subject => $"relations:{CharacterId}";

        public Guid Id { get; set; } = Guid.NewGuid();
    }
}
