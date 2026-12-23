//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.MateService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MateLifeTests
    {
        private static readonly Instant Later = Instant.FromUtc(2026, 12, 22, 12, 0);

        private static readonly Dictionary<(MateState, MateTrigger), MateState> Allowed = new()
        {
            [(MateState.Home, MateTrigger.Join)] = MateState.WithOwner,
            [(MateState.WithOwner, MateTrigger.KnockOut)] = MateState.Recovering,
            [(MateState.WithOwner, MateTrigger.GoHome)] = MateState.Home,
            [(MateState.Recovering, MateTrigger.Recover)] = MateState.WithOwner,
            [(MateState.Recovering, MateTrigger.GoHome)] = MateState.Home,
        };

        [TestMethod]
        public void OnlyTheListedMovesAreAllowedAndTheOthersChangeNothing()
        {
            foreach (var state in Enum.GetValues<MateState>())
            {
                foreach (var trigger in Enum.GetValues<MateTrigger>())
                {
                    var mate = In(state);
                    var allowed = Allowed.TryGetValue((state, trigger), out var next);

                    Assert.AreEqual(state, mate.State);
                    Assert.AreEqual(allowed, MateLife.Of(mate, Later).TryFire(trigger), $"{trigger} while {state}");
                    Assert.AreEqual(allowed ? next : state, mate.State, $"{trigger} while {state}");
                }
            }
        }

        [TestMethod]
        public void AMateSentHomeWhileItRecoversIsRested()
        {
            var mate = In(MateState.Recovering);

            Assert.IsTrue(mate.TryGoHome());

            Assert.AreEqual(mate.MaxHp, mate.Hp);
            Assert.IsNull(mate.RevivesAt);
        }

        private static GameObject.Services.MateService.Mate In(MateState state)
        {
            var mate = TestMates.Pet(1, state != MateState.Home);
            if (state == MateState.Recovering)
            {
                mate.TryKnockOut(Later);
            }

            return mate;
        }
    }
}
