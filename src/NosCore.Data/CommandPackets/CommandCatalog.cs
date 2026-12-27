//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NosCore.Packets.Attributes;
using NosCore.Shared.Enumerations;

namespace NosCore.Data.CommandPackets
{
    public sealed record CommandDescription(IReadOnlyList<string> Headers, AuthorityType Authority, string Help);

    public static class CommandCatalog
    {
        private static readonly Lazy<IReadOnlyList<CommandDescription>> Commands = new(() =>
            typeof(ICommandPacket).Assembly.GetTypes()
                .Where(type => typeof(ICommandPacket).IsAssignableFrom(type) && type is { IsClass: true, IsAbstract: false })
                .OrderBy(type => type.Name)
                .SelectMany(Describe)
                .ToList());

        public static IEnumerable<CommandDescription> AvailableTo(AuthorityType authority) =>
            Commands.Value.Where(command => command.Authority <= authority);

        // What to answer a line that could not be read as a command: its arguments, or how to list the commands when there is none
        // of that name. Null for whoever may not know.
        public static string? HelpFor(string header, AuthorityType authority) =>
            Commands.Value.FirstOrDefault(command => command.Headers.Contains(header, StringComparer.OrdinalIgnoreCase)) is { } found
                ? found.Authority <= authority ? found.Help : null
                : AvailableTo(authority).Any() ? new HelpPacket().Help() : null;

        private static IEnumerable<CommandDescription> Describe(Type type) =>
            type.GetCustomAttribute<CommandPacketHeaderAttribute>() is { } header && Activator.CreateInstance(type) is ICommandPacket command
                ? [new CommandDescription([header.Identification, .. type.GetCustomAttributes<PacketHeaderAliasAttribute>().Select(alias => alias.Identification)],
                    header.Authority, command.Help())]
                : [];
    }
}
