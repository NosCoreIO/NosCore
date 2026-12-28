//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.InterChannelCommunication.Messages
{
    // Some channels may have missed news: each one reads again what its players hold and shows them.
    public class CatchUpData : IMessage
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public bool FriendsOnly { get; set; }
    }
}
