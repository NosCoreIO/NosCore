//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Handlers.Nrun;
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
        [TestMethod]
        public void EachRunnerHasOneHandlerWrittenForIt()
        {
            var handlers = typeof(INrunEventHandler).Assembly.GetTypes()
                .Where(t => typeof(INrunEventHandler).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
                .Select(t => (INrunEventHandler)RuntimeHelpers.GetUninitializedObject(t))
                .Where(h => !h.ServesFromData)
                .ToList();
            var shared = Enum.GetValues<NrunRunnerType>()
                .Select(r => (Runner: r, Names: handlers.Where(h => h.Handles(r)).Select(h => h.GetType().Name).ToList()))
                .Where(x => x.Names.Count > 1)
                .Select(x => $"{x.Runner}: {string.Join(", ", x.Names)}")
                .ToList();

            Assert.IsTrue(handlers.Count > 30);
            Assert.AreEqual(0, shared.Count, string.Join("; ", shared));
        }

        [TestMethod]
        public async Task AnExchangeAsksForTheRecipeOfTheRunnerItWasCalledWith()
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            session.WalkTo(1, 1);
            var npc = session.WithNpcAt(100, 1, 1);
            var service = new Mock<INpcExchangeService>();
            var handler = new NpcExchangeHandler(service.Object,
                [new NpcExchangeDto { Runner = NrunRunnerType.ExchangeForMagicCamel }]);

            await handler.HandleAsync(session, npc, Run(NrunRunnerType.ExchangeForMagicCamel, npc));
            await handler.HandleAsync(session, null, Run(NrunRunnerType.ExchangeForMagicCamel, npc));

            Assert.AreEqual(NrunOrigin.DialogLine, handler.Origin);
            Assert.IsTrue(handler.ServesFromData);
            Assert.IsTrue(handler.Handles(NrunRunnerType.ExchangeForMagicCamel));
            Assert.IsFalse(handler.Handles(NrunRunnerType.ExchangeForGlacerusRaidSeal));
            service.Verify(s => s.ExchangeAsync(session, npc, NrunRunnerType.ExchangeForMagicCamel), Times.Once);
            service.VerifyNoOtherCalls();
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
