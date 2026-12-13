//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.GameObject.Generated;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ChannelCommunicationService.Handlers;

namespace NosCore.GameObject.Tests
{
    [TestClass]
    public class GeneratedTypeScansTests
    {
        // The types an assembly scan of the container would have registered, in its order.
        private static List<Type> Scan(Func<Type, bool> filter) => typeof(GeneratedTypeScans).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
                        && !t.IsDefined(typeof(CompilerGeneratedAttribute), false)
                        && !typeof(Delegate).IsAssignableFrom(t))
            .Where(filter)
            .ToList();

        [TestMethod]
        public void SessionDisconnectHandlersMatchTheScanInOrder() =>
            CollectionAssert.AreEqual(Scan(typeof(ISessionDisconnectHandler).IsAssignableFrom), GeneratedTypeScans.SessionDisconnectHandlers);

        [TestMethod]
        public void ChannelCommunicationMessageHandlersMatchTheScanInOrder() =>
            CollectionAssert.AreEqual(Scan(typeof(IChannelCommunicationMessageHandler<IMessage>).IsAssignableFrom),
                GeneratedTypeScans.ChannelCommunicationMessageHandlers);

        [TestMethod]
        public void DtosMatchTheScan() =>
            CollectionAssert.AreEquivalent(Scan(typeof(IDto).IsAssignableFrom), GeneratedTypeScans.Dtos);

        [TestMethod]
        public void HubsMatchTheScan() =>
            CollectionAssert.AreEquivalent(Scan(t => t.Name.EndsWith("Hub", StringComparison.Ordinal)), GeneratedTypeScans.Hubs);

        [TestMethod]
        public void ServicesMatchTheScan() =>
            CollectionAssert.AreEquivalent(Scan(t => t.Name.EndsWith("Service", StringComparison.Ordinal)), GeneratedTypeScans.Services);

        // These lists are registered as their interfaces, where the last registration wins, so
        // their order only stays irrelevant while no two of them share an interface.
        [TestMethod]
        public void NoTwoScannedHubsOrServicesShareAnInterface()
        {
            foreach (var list in new[] { GeneratedTypeScans.Hubs, GeneratedTypeScans.Services })
            {
                var shared = list.SelectMany(t => t.GetInterfaces().Where(i => i.Namespace?.StartsWith("NosCore", StringComparison.Ordinal) == true && i != typeof(ISingletonService))
                        .Select(i => (Interface: i, Type: t)))
                    .GroupBy(p => p.Interface)
                    .Where(g => g.Count() > 1)
                    .Select(g => $"{g.Key.Name}: {string.Join(", ", g.Select(p => p.Type.Name))}")
                    .ToList();

                Assert.IsEmpty(shared, string.Join(Environment.NewLine, shared));
            }
        }
    }
}
