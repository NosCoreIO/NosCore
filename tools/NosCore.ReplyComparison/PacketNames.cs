//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NosCore.Packets;
using NosCore.Packets.Attributes;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.ReplyComparison;

// Names a line by its header and by what its enums say, such as the text a message shows. A capture holds player
// names and ids, so nothing else of a line may leave this class.
public sealed class PacketNames
{
    private readonly Side _client = new(server: false, enums => enums.Take(1));
    private readonly Side _server = new(server: true, enums => enums.Where(field => field.PropertyType == typeof(Game18NConstString)));

    // Null for a line that is no packet NosCore.Packets knows, which may be chat.
    public string? Action(string line) => _client.Name(line);

    public string? Reply(string line) => _server.Name(line);

    private sealed class Side
    {
        private readonly Dictionary<string, List<PropertyInfo>> _tellingFields;
        private readonly Dictionary<string, string> _headerOfAlias;
        private readonly Deserializer _deserializer;

        public Side(bool server, Func<IEnumerable<PropertyInfo>, IEnumerable<PropertyInfo>> telling)
        {
            var types = typeof(IPacket).Assembly.GetTypes()
                .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IPacket).IsAssignableFrom(type)
                    && type.Namespace?.Contains(".ServerPackets", StringComparison.Ordinal) == server)
                .ToList();
            _deserializer = new Deserializer(types);
            _headerOfAlias = types
                .SelectMany(type => type.GetCustomAttributes<PacketHeaderAliasAttribute>(),
                    (type, alias) => (Alias: alias.Identification, Header: type.GetCustomAttribute<PacketHeaderAttribute>()?.Identification ?? alias.Identification))
                .DistinctBy(packet => packet.Alias)
                .ToDictionary(packet => packet.Alias, packet => packet.Header);
            _tellingFields = types
                .Select(type => (Type: type, Header: type.GetCustomAttribute<PacketHeaderAttribute>()?.Identification))
                .Where(packet => packet.Header != null)
                .ToLookup(packet => packet.Header ?? string.Empty, packet => packet.Type)
                .ToDictionary(packets => packets.Key, packets => telling(EnumsOf(packets.First())).ToList());
        }

        public string? Name(string line)
        {
            var fields = line.Split([' ', '^'], 3);
            var header = fields.Length > 1 && fields[0].All(char.IsAsciiDigit) ? fields[1] : fields[0];
            header = _headerOfAlias.GetValueOrDefault(header, header);
            if (!_tellingFields.TryGetValue(header, out var telling) || telling.Count == 0)
            {
                return telling == null ? null : header;
            }

            try
            {
                var packet = _deserializer.Deserialize(line);
                return string.Join(' ', telling.Select(field => field.GetValue(packet)?.ToString()).OfType<string>().Prepend(header));
            }
            catch (ArgumentException)
            {
                return header;
            }
        }

        private static IEnumerable<PropertyInfo> EnumsOf(Type packet) =>
            packet.GetProperties()
                .Select(property => (Property: property, property.GetCustomAttribute<PacketIndexAttribute>()?.Index))
                .Where(field => field.Index != null && (Nullable.GetUnderlyingType(field.Property.PropertyType) ?? field.Property.PropertyType).IsEnum)
                .OrderBy(field => field.Index)
                .Select(field => field.Property);
    }
}
