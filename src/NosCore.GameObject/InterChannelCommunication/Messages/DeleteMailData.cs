using NosCore.Packets.Enumerations;
using System;

namespace NosCore.GameObject.InterChannelCommunication.Messages
{
    public class DeleteMailData : IOrderedMessage
    {
        public long CharacterId { get; set; }
        public short MailId { get; set; }
        public MailBoxType Box { get; set; }
        public string Subject => $"mail:{CharacterId}";

        public Guid Id { get; set; } = Guid.NewGuid();
    }
}
