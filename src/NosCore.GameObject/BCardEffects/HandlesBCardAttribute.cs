//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.BCardEffects;

// Claims a card line for the effect class it sits on. BCardEffectDispatch sends every claimed line to
// the parts that class implements, and BCardLandedEvent is routed by it; a line belongs to one class.
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class HandlesBCardAttribute(BCardEffect effect) : GameEventKeyAttribute<BCardLandedEvent>
{
    public BCardEffect Effect { get; } = effect;

    // The line is the opposite of the class's effect, such as the decrease of what it increases.
    public bool Reduces { get; set; }
}
