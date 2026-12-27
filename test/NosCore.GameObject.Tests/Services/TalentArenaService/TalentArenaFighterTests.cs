//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Tests.Services.TalentArenaService
{
    [TestClass]
    public class TalentArenaFighterTests
    {
        private static readonly Dictionary<FighterState, FighterTrigger[]> WayTo = new()
        {
            [FighterState.Waiting] = [],
            [FighterState.Called] = [FighterTrigger.Call],
            [FighterState.Helping] = [FighterTrigger.Call, FighterTrigger.Arrive],
            [FighterState.Fighting] = [FighterTrigger.Fight],
            [FighterState.Defeated] = [FighterTrigger.Fight, FighterTrigger.Fall],
            [FighterState.Left] = [FighterTrigger.Leave],
        };

        private static readonly Dictionary<(FighterState, FighterTrigger), FighterState> Allowed = new()
        {
            [(FighterState.Waiting, FighterTrigger.Call)] = FighterState.Called,
            [(FighterState.Waiting, FighterTrigger.Fight)] = FighterState.Fighting,
            [(FighterState.Waiting, FighterTrigger.Leave)] = FighterState.Left,
            [(FighterState.Called, FighterTrigger.Arrive)] = FighterState.Helping,
            [(FighterState.Called, FighterTrigger.EndCall)] = FighterState.Waiting,
            [(FighterState.Called, FighterTrigger.Fight)] = FighterState.Fighting,
            [(FighterState.Called, FighterTrigger.Leave)] = FighterState.Left,
            [(FighterState.Helping, FighterTrigger.EndCall)] = FighterState.Waiting,
            [(FighterState.Helping, FighterTrigger.Fight)] = FighterState.Fighting,
            [(FighterState.Helping, FighterTrigger.Leave)] = FighterState.Left,
            [(FighterState.Fighting, FighterTrigger.Fall)] = FighterState.Defeated,
            [(FighterState.Fighting, FighterTrigger.Leave)] = FighterState.Left,
            [(FighterState.Defeated, FighterTrigger.Leave)] = FighterState.Left,
        };

        [TestMethod]
        public void OnlyTheListedMovesAreAllowedAndTheOthersChangeNothing()
        {
            foreach (var (state, way) in WayTo)
            {
                foreach (var trigger in Enum.GetValues<FighterTrigger>())
                {
                    var fighter = new TalentArenaFighter(new TalentArenaSeat(1, Guid.Empty, 0, 0), ArenaTeamType.Zenas);
                    foreach (var step in way)
                    {
                        Assert.IsTrue(fighter.TryFire(step));
                    }

                    var allowed = Allowed.TryGetValue((state, trigger), out var next);

                    Assert.AreEqual(state, fighter.State);
                    Assert.AreEqual(allowed, fighter.TryFire(trigger), $"{trigger} while {state}");
                    Assert.AreEqual(allowed ? next : state, fighter.State, $"{trigger} while {state}");
                }
            }
        }
    }
}
