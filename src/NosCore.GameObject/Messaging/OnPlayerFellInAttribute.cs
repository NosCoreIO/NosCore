//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Messaging
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class OnPlayerFellInAttribute(MapInstanceType type) : GameEventKeyAttribute<PlayerFellEvent>
    {
        public MapInstanceType Type { get; } = type;
    }
}
