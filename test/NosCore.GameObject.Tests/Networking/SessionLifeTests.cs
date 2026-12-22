//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class SessionLifeTests
    {
        private static readonly Dictionary<SessionState, SessionTrigger[]> WayTo = new()
        {
            [SessionState.Entering] = [],
            [SessionState.InGame] = [SessionTrigger.StartGame],
            [SessionState.Closing] = [SessionTrigger.Close],
            [SessionState.HandedOver] = [SessionTrigger.HandOver],
        };

        private static readonly Dictionary<(SessionState, SessionTrigger), SessionState> Allowed = new()
        {
            [(SessionState.Entering, SessionTrigger.StartGame)] = SessionState.InGame,
            [(SessionState.Entering, SessionTrigger.Close)] = SessionState.Closing,
            [(SessionState.Entering, SessionTrigger.HandOver)] = SessionState.HandedOver,
            [(SessionState.InGame, SessionTrigger.Close)] = SessionState.Closing,
            [(SessionState.InGame, SessionTrigger.HandOver)] = SessionState.HandedOver,
            [(SessionState.Closing, SessionTrigger.HandOver)] = SessionState.HandedOver,
        };

        [TestMethod]
        public void OnlyTheListedMovesAreAllowedAndTheOthersChangeNothing()
        {
            foreach (var (state, way) in WayTo)
            {
                foreach (var trigger in Enum.GetValues<SessionTrigger>())
                {
                    var life = new SessionLife();
                    foreach (var step in way)
                    {
                        Assert.IsTrue(life.TryFire(step));
                    }

                    var allowed = Allowed.TryGetValue((state, trigger), out var next);

                    Assert.AreEqual(state, life.State);
                    Assert.AreEqual(allowed, life.TryFire(trigger), $"{trigger} while {state}");
                    Assert.AreEqual(allowed ? next : state, life.State, $"{trigger} while {state}");
                }
            }
        }

        [TestMethod]
        public async Task ADisconnectCrossingAHandOverNeverTakesTheCharacterBack()
        {
            for (var i = 0; i < 1000; i++)
            {
                var life = new SessionLife();
                life.TryFire(SessionTrigger.StartGame);

                await Task.WhenAll(
                    Task.Run(() => life.TryFire(SessionTrigger.Close)),
                    Task.Run(() => life.TryFire(SessionTrigger.HandOver)));

                Assert.AreEqual(SessionState.HandedOver, life.State);
            }
        }
    }
}
