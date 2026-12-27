//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class ServingPlayersTests
    {
        private readonly List<ClientSession> _sessions = [];
        private readonly List<ClientSession> _served = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            for (var i = 0; i < 3; i++)
            {
                _sessions.Add(await world.CreateSessionAsync());
            }
        }

        [TestMethod]
        public async Task APlayerWhoLeavesBeforeTheirTurnIsPassedOver()
        {
            await _sessions.ForEachPlayerAsync((session, _) =>
            {
                _sessions[1].ClearPlayerEntity();
                _served.Add(session);
                return Task.CompletedTask;
            });

            CollectionAssert.AreEqual(new[] { _sessions[0], _sessions[2] }, _served);
        }

        [TestMethod]
        public async Task APlayerWhoLeavesDuringTheirTurnDoesNotStopTheRest()
        {
            var levels = new List<byte>();
            await _sessions.ForEachPlayerAsync((session, _) =>
            {
                if (session == _sessions[1])
                {
                    session.ClearPlayerEntity();
                }

                levels.Add(session.Character.Level);
                _served.Add(session);
                return Task.CompletedTask;
            });

            CollectionAssert.AreEqual(new[] { _sessions[0], _sessions[2] }, _served);
        }

        [TestMethod]
        public async Task AFailingTurnIsReportedOnceEverybodyHadTheirs()
        {
            await Assert.ThrowsExactlyAsync<TimeoutException>(() => _sessions.ForEachPlayerAsync((session, _) =>
            {
                _served.Add(session);
                return session == _sessions[0] ? throw new TimeoutException() : Task.CompletedTask;
            }));

            CollectionAssert.AreEqual(_sessions, _served);
        }

        [TestMethod]
        public async Task SeveralFailingTurnsAreAllReported()
        {
            var failure = await Assert.ThrowsExactlyAsync<AggregateException>(() =>
                _sessions.ForEachPlayerAsync((_, _) => throw new TimeoutException()));

            Assert.HasCount(3, failure.InnerExceptions);
        }

        [TestMethod]
        public async Task CharactersWhoLeaveAreAlsoPassedOver()
        {
            var players = _sessions.Characters().ToList();
            var served = new List<long>();

            await players.ForEachPlayerAsync((PlayerComponentBundle player) =>
            {
                _sessions[1].ClearPlayerEntity();
                served.Add(player.CharacterId);
                return Task.CompletedTask;
            });

            CollectionAssert.AreEqual(new[] { players[0].CharacterId, players[2].CharacterId }, served);
        }

        [TestMethod]
        public void APlayerWhoLeavesWhileLookedAtIsNoMatch()
        {
            var matches = _sessions.WherePlayer(player =>
            {
                _sessions[1].ClearPlayerEntity();
                return player.Level > 0;
            }).ToList();

            CollectionAssert.AreEqual(new[] { _sessions[0], _sessions[2] }, matches);
        }
    }
}
