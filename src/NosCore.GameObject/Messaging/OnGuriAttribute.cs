//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Messaging.Events;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class OnGuriAttribute(GuriPacketType type) : GameEventKeyAttribute<GuriPacketReceivedEvent>
    {
        public GuriPacketType Type { get; } = type;
    }
}
