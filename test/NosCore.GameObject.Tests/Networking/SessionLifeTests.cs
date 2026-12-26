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
            [SessionState.SigningIn] = [],
            [SessionState.AwaitingCode] = [SessionTrigger.AskForCode],
            [SessionState.ChoosingCharacter] = [SessionTrigger.SignIn],
            [SessionState.LoadingCharacter] = [SessionTrigger.SignIn, SessionTrigger.SelectCharacter],
            [SessionState.EnteringGame] = [SessionTrigger.SignIn, SessionTrigger.SelectCharacter, SessionTrigger.FinishLoading],
            [SessionState.Arriving] = [SessionTrigger.SignIn, SessionTrigger.SelectCharacter, SessionTrigger.FinishLoading, SessionTrigger.StartGame],
            [SessionState.ReceivingLists] = [SessionTrigger.SignIn, SessionTrigger.SelectCharacter, SessionTrigger.FinishLoading, SessionTrigger.StartGame, SessionTrigger.ShowMap],
            [SessionState.InGame] = [SessionTrigger.SignIn, SessionTrigger.SelectCharacter, SessionTrigger.FinishLoading, SessionTrigger.StartGame, SessionTrigger.ShowMap, SessionTrigger.Arrive],
            [SessionState.Closing] = [SessionTrigger.Close],
            [SessionState.HandedOver] = [SessionTrigger.SignIn, SessionTrigger.SelectCharacter, SessionTrigger.FinishLoading, SessionTrigger.HandOver],
        };

        private static readonly Dictionary<(SessionState, SessionTrigger), SessionState> Allowed = new()
        {
            [(SessionState.SigningIn, SessionTrigger.AskForCode)] = SessionState.AwaitingCode,
            [(SessionState.SigningIn, SessionTrigger.SignIn)] = SessionState.ChoosingCharacter,
            [(SessionState.SigningIn, SessionTrigger.Close)] = SessionState.Closing,
            [(SessionState.AwaitingCode, SessionTrigger.SignIn)] = SessionState.ChoosingCharacter,
            [(SessionState.AwaitingCode, SessionTrigger.Close)] = SessionState.Closing,
            [(SessionState.ChoosingCharacter, SessionTrigger.SelectCharacter)] = SessionState.LoadingCharacter,
            [(SessionState.LoadingCharacter, SessionTrigger.FinishLoading)] = SessionState.EnteringGame,
            [(SessionState.LoadingCharacter, SessionTrigger.Close)] = SessionState.Closing,
            [(SessionState.ChoosingCharacter, SessionTrigger.Close)] = SessionState.Closing,
            [(SessionState.EnteringGame, SessionTrigger.StartGame)] = SessionState.Arriving,
            [(SessionState.Arriving, SessionTrigger.ShowMap)] = SessionState.ReceivingLists,
            [(SessionState.ReceivingLists, SessionTrigger.Arrive)] = SessionState.InGame,
            [(SessionState.ReceivingLists, SessionTrigger.Close)] = SessionState.Closing,
            [(SessionState.ReceivingLists, SessionTrigger.HandOver)] = SessionState.HandedOver,
            [(SessionState.Arriving, SessionTrigger.Close)] = SessionState.Closing,
            [(SessionState.Arriving, SessionTrigger.HandOver)] = SessionState.HandedOver,
            [(SessionState.EnteringGame, SessionTrigger.Close)] = SessionState.Closing,
            [(SessionState.EnteringGame, SessionTrigger.HandOver)] = SessionState.HandedOver,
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
                foreach (var step in WayTo[SessionState.InGame])
                {
                    life.TryFire(step);
                }

                await Task.WhenAll(
                    Task.Run(() => life.TryFire(SessionTrigger.Close)),
                    Task.Run(() => life.TryFire(SessionTrigger.HandOver)));

                Assert.AreEqual(SessionState.HandedOver, life.State);
            }
        }
    }
}
