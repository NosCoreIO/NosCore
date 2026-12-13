//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Infrastructure;
using NosCore.PacketHandlers.Generated;
using NosCore.PacketHandlers.Login;
using NosCore.Packets.Attributes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests
{
    // LegacyScan is the startup scan the generator replaced, kept as the oracle its
    // output is diffed against.
    [TestClass]
    public class PacketHandlerRegistrationParityTests
    {
        [TestMethod]
        public void GeneratedWorldHandlerListMatchesTheReflectionScan()
            => AssertMatches(LegacyScan(typeof(IWorldPacketHandler)), GeneratedPacketHandlers.WorldHandlerTypes);

        [TestMethod]
        public void GeneratedLoginHandlerListMatchesTheReflectionScan()
            => AssertMatches(LegacyScan(typeof(ILoginPacketHandler)), GeneratedPacketHandlers.LoginHandlerTypes);

        // The old walk returned null - silently dropping the handler - when the chain
        // did not match.
        [TestMethod]
        public void EveryHandlerReportsThePacketItsBaseClassWasClosedOver()
        {
            var mismatched = GeneratedPacketHandlers.WorldHandlerTypes
                .Concat(GeneratedPacketHandlers.LoginHandlerTypes)
                .Select(t => new
                {
                    Type = t,
                    Declared = (Type?)t.GetProperty(nameof(IPacketHandler.PacketType)).NotNull()
                        .GetValue(System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(t)),
                    FromBase = t.BaseType?.GenericTypeArguments.FirstOrDefault()
                })
                .Where(x => x.Declared != x.FromBase)
                .Select(x => $"{x.Type.Name}: PacketType={x.Declared?.Name}, base={x.FromBase?.Name}")
                .ToList();

            Assert.AreEqual(0, mismatched.Count, string.Join(Environment.NewLine, mismatched));
        }

        [TestMethod]
        public void GeneratedPacketMetadataMatchesTheAttributesOnEachPacket()
        {
            var mismatched = new List<string>();
            foreach (var packetType in GeneratedPacketHandlers.WorldHandlerTypes
                         .Concat(GeneratedPacketHandlers.LoginHandlerTypes)
                         .Select(t => t.BaseType?.GenericTypeArguments.FirstOrDefault())
                         .OfType<Type>()
                         .Distinct())
            {
                var header = packetType.GetCustomAttribute<PacketHeaderAttribute>(true);
                var generatedHeader = GeneratedPacketMetadata.Instance.GetHeader(packetType);
                if (header?.GetType() != generatedHeader?.GetType() ||
                    header?.Identification != generatedHeader?.Identification ||
                    header?.Scopes != generatedHeader?.Scopes ||
                    header?.AllowDuplicateHeader != generatedHeader?.AllowDuplicateHeader)
                {
                    mismatched.Add($"{packetType.Name}: header {header?.Identification}, generated {generatedHeader?.Identification}");
                }

                var refusals = packetType.GetCustomAttributes<RefusedWhileAttribute>(true)
                    .Select(r => (r.States, r.Message)).ToList();
                var generatedRefusals = GeneratedPacketMetadata.Instance.GetRefusals(packetType)
                    .Select(r => (r.States, r.Message)).ToList();
                if (!refusals.SequenceEqual(generatedRefusals))
                {
                    mismatched.Add($"{packetType.Name}: {refusals.Count} refusals, generated {generatedRefusals.Count}");
                }
            }

            Assert.AreEqual(0, mismatched.Count, string.Join(Environment.NewLine, mismatched));
        }

        private static void AssertMatches(IEnumerable<Type> legacy, IEnumerable<Type> generated)
        {
            var expected = legacy.OrderBy(t => t.FullName, StringComparer.Ordinal).ToList();
            var actual = generated.OrderBy(t => t.FullName, StringComparer.Ordinal).ToList();

            var missing = expected.Except(actual).Select(t => $"MISSING: {t.FullName}");
            var extra = actual.Except(expected).Select(t => $"EXTRA:   {t.FullName}");
            var message = string.Join(Environment.NewLine, missing.Concat(extra));

            Assert.AreEqual(string.Empty, message, message);
        }

        private static IEnumerable<Type> LegacyScan(Type marker) =>
            typeof(NoS0575PacketHandler).Assembly.GetTypes()
                .Where(type => typeof(IPacketHandler).IsAssignableFrom(type) && marker.IsAssignableFrom(type))
                // The old scan passed GetTypes() straight to Autofac, so it saw interfaces and
                // abstract bases too; only concrete classes were ever resolvable.
                .Where(type => type is { IsClass: true, IsAbstract: false });
    }
}
