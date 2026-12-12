//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject;

// On a partial class, implements the interface by forwarding every member to the class's own
// `Target` through its `Guard(Action)` and `Guard<T>(Func<T>)` methods, so no member can skip the guard.
[AttributeUsage(AttributeTargets.Class)]
public sealed class GuardedForwarderAttribute(Type forwarded) : Attribute
{
    public Type Forwarded { get; } = forwarded;
}
