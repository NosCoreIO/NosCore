//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autofac;
using NosCore.Data.CommandPackets;
using NosCore.Networking.Encoding;
using NosCore.Packets;
using NosCore.Packets.Attributes;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Networking
{
    public static class PacketTypes
    {
        public static List<Type> LoginScreen() => ConcretePackets(typeof(IPacket).Assembly)
            .Where(p => p.GetCustomAttribute<PacketHeaderAttribute>() is not { } header || (header.Scopes & Scope.OnLoginScreen) != 0)
            .ToList();

        public static List<Type> World() => ConcretePackets(typeof(IPacket).Assembly)
            .Where(p => p.GetCustomAttribute<PacketHeaderAttribute>() is not { } header || (header.Scopes & Scope.OnLoginScreen) == 0)
            .Concat(ConcretePackets(typeof(HelpPacket).Assembly).Where(p => !LibraryHeaders.Value.Contains(HeaderOf(p))))
            .ToList();

        // The local packets that share a header with one of the packet library's.
        public static List<Type> LocalVariants() => ConcretePackets(typeof(HelpPacket).Assembly)
            .Where(p => LibraryHeaders.Value.Contains(HeaderOf(p)))
            .ToList();

        public static IDeserializer WorldDeserializer() =>
            new CommandDeserializer(new LocalVariantDeserializer(new Deserializer(World()), LocalVariants()));

        public static ISerializer WorldSerializer() => new Serializer(World().Concat(LocalVariants()));

        public static string HeaderOf(Type packet) => packet.GetCustomAttribute<PacketHeaderAttribute>()?.Identification ?? packet.Name;

        private static readonly Lazy<HashSet<string>> LibraryHeaders = new(() =>
            ConcretePackets(typeof(IPacket).Assembly).Select(HeaderOf).ToHashSet());

        public static void RegisterPacketSerializers(this ContainerBuilder builder, List<Type> packetTypes)
        {
            builder.Register(_ => new Deserializer(packetTypes)).AsImplementedInterfaces().SingleInstance();
            builder.Register(_ => new Serializer(packetTypes)).AsImplementedInterfaces().SingleInstance();
        }

        public static void RegisterWorldPacketSerializers(this ContainerBuilder builder)
        {
            builder.Register(_ => WorldDeserializer()).As<IDeserializer>().SingleInstance();
            builder.Register(_ => WorldSerializer()).As<ISerializer>().SingleInstance();
            // Clients with the same encoder share the bytes of a broadcast, which is otherwise encoded once for each.
            builder.RegisterType<WorldEncoder>().AsImplementedInterfaces().SingleInstance();
        }

        private static IEnumerable<Type> ConcretePackets(Assembly assembly) =>
            assembly.GetTypes().Where(p => p.GetInterfaces().Contains(typeof(IPacket)) && p.IsClass && !p.IsAbstract);
    }
}
