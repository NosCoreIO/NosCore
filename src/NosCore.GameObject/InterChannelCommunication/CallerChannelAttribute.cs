//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.InterChannelCommunication;

// The request carries the calling channel's key, and the hub answers it through an overload of
// the method that takes that key first.
[AttributeUsage(AttributeTargets.Method)]
public sealed class CallerChannelAttribute : Attribute;
