//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // A request the scenario sends on purpose that is rightly met with silence, such as one the client never sends.
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class SilentRequestAttribute(string header, string reason) : Attribute
    {
        public string Header { get; } = header;

        public string Reason { get; } = reason;
    }
}
