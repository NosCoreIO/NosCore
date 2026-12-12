//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.Data.CommandPackets
{
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class HelpNameAttribute(string name) : Attribute
    {
        public string Name { get; } = name;
    }
}
