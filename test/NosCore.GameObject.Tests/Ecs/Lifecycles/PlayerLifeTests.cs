//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Infrastructure;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Lifecycles
{
    [TestClass]
    public class PlayerLifeTests
    {
        private static readonly Dictionary<(LifeState, LifeTrigger), LifeState> Allowed = new()
        {
            [(LifeState.Alive, LifeTrigger.Fall)] = LifeState.Fallen,
            [(LifeState.Fallen, LifeTrigger.Ask)] = LifeState.AwaitingAnswer,
            [(LifeState.Fallen, LifeTrigger.Revive)] = LifeState.Reviving,
            [(LifeState.Fallen, LifeTrigger.StandUp)] = LifeState.Alive,
            [(LifeState.AwaitingAnswer, LifeTrigger.Revive)] = LifeState.Reviving,
            [(LifeState.AwaitingAnswer, LifeTrigger.TimeOut)] = LifeState.Reviving,
            [(LifeState.AwaitingAnswer, LifeTrigger.StandUp)] = LifeState.Alive,
            [(LifeState.Fallen, LifeTrigger.AwaitSeal)] = LifeState.AwaitingSeal,
            [(LifeState.AwaitingSeal, LifeTrigger.Seal)] = LifeState.Sealed,
            [(LifeState.AwaitingSeal, LifeTrigger.StandUp)] = LifeState.Alive,
            [(LifeState.Sealed, LifeTrigger.BreakSeal)] = LifeState.Reviving,
            [(LifeState.Sealed, LifeTrigger.StandUp)] = LifeState.Alive,
            [(LifeState.Reviving, LifeTrigger.FailToRevive)] = LifeState.Fallen,
            [(LifeState.Reviving, LifeTrigger.StandUp)] = LifeState.Alive,
        };

        private PlayerComponentBundle _player;

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            _player = (await world.CreateSessionAsync()).Character;
        }

        [TestMethod]
        public void OnlyTheListedMovesAreAllowedAndTheOthersChangeNothing()
        {
            foreach (var state in Enum.GetValues<LifeState>())
            {
                foreach (var trigger in Enum.GetValues<LifeTrigger>())
                {
                    _player.DownState = state == LifeState.Alive ? LifeState.Fallen : state;
                    _player.IsAlive = state == LifeState.Alive;

                    var allowed = Allowed.TryGetValue((state, trigger), out var next);

                    Assert.AreEqual(allowed, PlayerLife.Of(_player).TryFire(trigger), $"{trigger} while {state}");
                    Assert.AreEqual(allowed ? next : state, _player.Life, $"{trigger} while {state}");
                    Assert.AreEqual(_player.Life == LifeState.Alive, _player.IsAlive);
                }
            }
        }

        [TestMethod]
        public void OnlyOneAnswerStartsARevival()
        {
            _player.Fall();

            Assert.IsTrue(_player.TryStartReviving());
            Assert.IsFalse(_player.TryStartReviving());
        }
    }
}
