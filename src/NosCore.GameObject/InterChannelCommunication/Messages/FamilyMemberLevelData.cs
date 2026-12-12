//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.InterChannelCommunication.Messages
{
    public class FamilyMemberLevelData : IMessage
    {
        public long FamilyId { get; set; }

        public long CharacterId { get; set; }

        public byte Level { get; set; }

        public byte HeroLevel { get; set; }

        public Guid Id { get; set; } = Guid.NewGuid();
    }
}
