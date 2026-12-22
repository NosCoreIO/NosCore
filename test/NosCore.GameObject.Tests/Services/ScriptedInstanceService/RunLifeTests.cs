//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.ScriptedInstanceService;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class RunLifeTests
    {
        private static readonly Dictionary<RunState, RunTrigger[]> WayTo = new()
        {
            [RunState.Waiting] = [],
            [RunState.AwaitingConfirmation] = [RunTrigger.Begin],
            [RunState.UnderWay] = [RunTrigger.Begin, RunTrigger.Confirm],
            [RunState.Ending] = [RunTrigger.Begin, RunTrigger.End],
            [RunState.Ended] = [RunTrigger.Begin, RunTrigger.End, RunTrigger.ShowEnding],
            [RunState.Abandoned] = [RunTrigger.Abandon],
        };

        private static readonly Dictionary<(RunState, RunTrigger), RunState> Allowed = new()
        {
            [(RunState.Waiting, RunTrigger.Begin)] = RunState.AwaitingConfirmation,
            [(RunState.Waiting, RunTrigger.End)] = RunState.Ending,
            [(RunState.Waiting, RunTrigger.Abandon)] = RunState.Abandoned,
            [(RunState.AwaitingConfirmation, RunTrigger.Confirm)] = RunState.UnderWay,
            [(RunState.AwaitingConfirmation, RunTrigger.End)] = RunState.Ending,
            [(RunState.AwaitingConfirmation, RunTrigger.Abandon)] = RunState.Abandoned,
            [(RunState.UnderWay, RunTrigger.End)] = RunState.Ending,
            [(RunState.UnderWay, RunTrigger.Abandon)] = RunState.Abandoned,
            [(RunState.Ending, RunTrigger.ShowEnding)] = RunState.Ended,
            [(RunState.Ending, RunTrigger.Abandon)] = RunState.Abandoned,
            [(RunState.Ended, RunTrigger.Abandon)] = RunState.Abandoned,
        };

        [TestMethod]
        public void OnlyTheListedMovesAreAllowedAndTheOthersChangeNothing()
        {
            foreach (var (state, way) in WayTo)
            {
                foreach (var trigger in Enum.GetValues<RunTrigger>())
                {
                    var life = new RunLife(asksToStart: true);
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
        public void ARunThatDoesNotAskIsUnderWayAsSoonAsItBegins()
        {
            var life = new RunLife(asksToStart: false);

            life.TryFire(RunTrigger.Begin);

            Assert.AreEqual(RunState.UnderWay, life.State);
        }
    }
}
