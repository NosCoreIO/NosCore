//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class MapDisconnectHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
        }

        [TestMethod]
        public async Task LoggingOutTakesThePetOffTheMap()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 4, 4, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var map = _session.Character.MapInstance;
            map.LastPackets.Clear();

            await World.Create<MapDisconnectHandler>().HandleDisconnectAsync(_session);

            Assert.IsTrue(map.LastPackets.OfType<OutPacket>()
                .Any(s => s.VisualType == VisualType.Npc && s.VisualId == pet.MateTransportId));
            Assert.IsNull(pet.Entity);
        }

        [TestMethod]
        public async Task TheMapFallsAsleepAfterItsLastPlayerLogsOut()
        {
            var map = _session.Character.MapInstance;
            map.Sessions = Mock.Of<ISessionGroup>(s => s.Remove(_session.ConnectedChannel));
            map.IsSleeping = false;

            await World.Create<MapDisconnectHandler>().HandleDisconnectAsync(_session);

            Assert.IsFalse(map.IsSleeping);
            World.Clock.AdvanceSeconds(31);
            Assert.IsTrue(map.IsSleeping);
        }

        [TestMethod]
        public async Task ThePetStaysUntilTheMapHasFinishedWhatItIsDoing()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId);
            _session.Character.Mates[pet.MateTransportId] = pet;
            var map = _session.Character.MapInstance;
            await pet.SpawnAsync(_session.Character, map, 4, 4, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var leaving = Task.CompletedTask;

            await map.Executor.RunAsync(() =>
            {
                using (ExecutionContext.SuppressFlow())
                {
                    leaving = Task.Run(() => World.Create<MapDisconnectHandler>().HandleDisconnectAsync(_session));
                }

                Assert.IsFalse(leaving.Wait(TimeSpan.FromMilliseconds(200)));
                Assert.IsNotNull(pet.Entity);
                return Task.CompletedTask;
            });

            await leaving.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.IsNull(pet.Entity);
        }

        [TestMethod]
        public async Task APetLeftAtHomeSendsNothingOnLogout()
        {
            var pet = TestMates.Pet(_session.Character.CharacterId, isTeamMember: false);
            _session.Character.Mates[pet.MateTransportId] = pet;
            var map = _session.Character.MapInstance;
            map.LastPackets.Clear();

            await World.Create<MapDisconnectHandler>().HandleDisconnectAsync(_session);

            Assert.IsFalse(map.LastPackets.OfType<OutPacket>().Any(s => s.VisualType == VisualType.Npc));
        }
    }
}
