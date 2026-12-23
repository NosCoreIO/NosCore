//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.InterChannelCommunication;

// The method finds out whether the master is there, so it is sent even while the master is gone.
[AttributeUsage(AttributeTargets.Method)]
public sealed class ContactAttribute : Attribute;
