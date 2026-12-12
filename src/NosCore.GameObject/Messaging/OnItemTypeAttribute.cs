//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Messaging
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class OnItemTypeAttribute(ItemType type) : GameEventKeyAttribute<ItemUsedEvent>
    {
        public ItemType Type { get; } = type;
    }
}
