//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.InterChannelCommunication;

// Left out of the generated request, client and receiver: the hub's partial client and its own
// Handle carry the call.
[AttributeUsage(AttributeTargets.Method)]
public sealed class HandWrittenAttribute : Attribute;
