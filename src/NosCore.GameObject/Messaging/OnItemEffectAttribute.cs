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
    public sealed class OnItemEffectAttribute(ItemEffectType effect) : GameEventKeyAttribute<ItemUsedEvent>
    {
        public ItemEffectType Effect { get; } = effect;
    }
}
