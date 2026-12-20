//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Messaging
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class OnBCardEffectAttribute(BCardEffect effect) : GameEventKeyAttribute<BCardLandedEvent>
    {
        public BCardEffect Effect { get; } = effect;
    }
}
