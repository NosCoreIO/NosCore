//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using NosCore.Packets;
using NosCore.Packets.Attributes;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Networking
{
    // The packet library reads a line by its header alone. A local packet class that shares its header with
    // one of the library's takes only the lines whose first field is the one it is created with; every other
    // line is the library's.
    public sealed class LocalVariantDeserializer : IDeserializer
    {
        private readonly IDeserializer _library;
        private readonly Dictionary<(string Header, string FirstField), IDeserializer> _variants;

        public LocalVariantDeserializer(IDeserializer library, IEnumerable<Type> variants)
        {
            _library = library;
            _variants = variants.ToDictionary(Line, type => (IDeserializer)new Deserializer([type]));
        }

        public IPacket Deserialize(string packet)
        {
            var fields = packet.Replace('^', ' ').Split(' ', 4, StringSplitOptions.RemoveEmptyEntries);
            var header = fields.Length > 1 && ushort.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ? 1 : 0;
            return fields.Length > header + 1 && _variants.TryGetValue((fields[header].TrimStart('#'), fields[header + 1]), out var variant)
                ? variant.Deserialize(packet)
                : _library.Deserialize(packet);
        }

        private static (string Header, string FirstField) Line(Type type)
        {
            var first = type.GetProperties().Single(property => property.GetCustomAttribute<PacketIndexAttribute>()?.Index == 0);
            var value = first.GetValue(Activator.CreateInstance(type));
            return (PacketTypes.HeaderOf(type), Convert.ToString(value is Enum ? Convert.ChangeType(value, Enum.GetUnderlyingType(value.GetType()), CultureInfo.InvariantCulture) : value, CultureInfo.InvariantCulture) ?? string.Empty);
        }
    }
}
