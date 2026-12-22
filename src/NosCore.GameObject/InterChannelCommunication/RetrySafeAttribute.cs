//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.InterChannelCommunication;

// The method only reads, so the master may run it again when the database fails for a moment.
[AttributeUsage(AttributeTargets.Method)]
public sealed class RetrySafeAttribute : Attribute;
