//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.InterChannelCommunication;

// The method tells the master of something that already happened. It is stored on its way, and may be read again.
[AttributeUsage(AttributeTargets.Method)]
public sealed class ReportAttribute : Attribute;
