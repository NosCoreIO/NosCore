//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System;

namespace NosCore.GameObject.InterChannelCommunication.Messages
{
    public class FamilyMemberConnectionData : IOrderedMessage
    {
        public long FamilyId { get; set; }

        public long CharacterId { get; set; }

        public bool IsConnected { get; set; }

        public string? Name { get; set; }

        public Game18NConstString? Rank { get; set; }

        public string Subject => $"character:{CharacterId}";

        public Guid Id { get; set; } = Guid.NewGuid();
    }
}
