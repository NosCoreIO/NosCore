//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;

namespace NosCore.GameObject.InterChannelCommunication.Messages
{
    public class FriendConnectionData : IMessage
    {
        public long CharacterId { get; set; }

        public string? Name { get; set; }

        public bool IsConnected { get; set; }

        public List<long> FriendIds { get; set; } = [];

        public Guid Id { get; set; } = Guid.NewGuid();
    }
}
