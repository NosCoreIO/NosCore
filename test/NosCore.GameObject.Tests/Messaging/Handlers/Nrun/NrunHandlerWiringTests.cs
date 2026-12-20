//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.NpcExchangeService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class NrunHandlerWiringTests
    {
        private static IEnumerable<Type> Concrete<T>() => typeof(INrunEventHandler).Assembly.GetTypes()
            .Where(t => typeof(T).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false });

        private static NrunRunnerType RunnerOf(Type handler) =>
            ((INrunEventHandler)RuntimeHelpers.GetUninitializedObject(handler)).Runner;

        [TestMethod]
        public void EachRunnerHasOneHandler()
        {
            var handlers = Concrete<INrunEventHandler>().ToList();
            var shared = handlers
                .GroupBy(RunnerOf)
                .Where(g => g.Count() > 1)
                .Select(g => $"{g.Key}: {string.Join(", ", g.Select(t => t.Name))}")
                .ToList();

            Assert.IsTrue(handlers.Count > 100);
            Assert.AreEqual(0, shared.Count, string.Join("; ", shared));
        }

        [TestMethod]
        public async Task EachExchangeAsksForItsOwnRunnersRecipe()
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            session.WalkTo(1, 1);
            var npc = session.WithNpcAt(100, 1, 1);
            var exchanges = Concrete<NpcExchangeHandler>().ToList();
            Assert.IsTrue(exchanges.Count > 0);

            foreach (var type in exchanges)
            {
                var service = new Mock<INpcExchangeService>();
                var handler = (NpcExchangeHandler)Activator.CreateInstance(type, service.Object).NotNull();

                await handler.HandleAsync(session, npc, Run(handler.Runner, npc));
                await handler.HandleAsync(session, null, Run(handler.Runner, npc));

                Assert.IsTrue(handler.RequiresNpc, type.Name);
                service.Verify(s => s.ExchangeAsync(session, npc, handler.Runner), Times.Once, type.Name);
                service.VerifyNoOtherCalls();
            }
        }

        private static NrunPacket Run(NrunRunnerType runner, NpcComponentBundle npc) => new()
        {
            Runner = runner,
            Type = 0,
            VisualType = VisualType.Npc,
            VisualId = npc.VisualId,
        };
    }
}
