//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Services.ScriptedInstanceService;

// The class gets a generated implementation of the interface that forwards to a target given to its
// constructor, until Close() cuts it off.
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ClosableScopeAttribute(Type of) : Attribute
{
    public Type Of { get; } = of;
}
