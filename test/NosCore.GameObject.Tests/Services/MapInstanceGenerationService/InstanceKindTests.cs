//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds;

namespace NosCore.GameObject.Tests.Services.MapInstanceGenerationService
{
    [TestClass]
    public class InstanceKindTests
    {
        [TestMethod]
        public void EveryInstanceTypeHasItsOwnKind()
        {
            var types = Enum.GetValues<MapInstanceType>();

            Assert.IsTrue(types.All(type => InstanceKind.Of(type).Type == type));
            Assert.AreEqual(types.Length, types.Select(type => InstanceKind.Of(type).GetType()).Distinct().Count());
        }

        [TestMethod]
        public void OnlyTheOpenWorldIsOpenWorld() =>
            CollectionAssert.AreEqual(new[] { MapInstanceType.BaseMapInstance },
                Enum.GetValues<MapInstanceType>().Where(type => InstanceKind.Of(type).IsOpenWorld).ToArray());

        [TestMethod]
        public void ScriptedMonstersStayDeadInTimeSpacesRaidsAndGlacernonRaids() =>
            CollectionAssert.AreEquivalent(
                new[] { MapInstanceType.TimeSpaceInstance, MapInstanceType.RaidInstance, MapInstanceType.Act4Instance },
                Enum.GetValues<MapInstanceType>().Where(type => !InstanceKind.Of(type).RespawnsMonsters).ToArray());

        [TestMethod]
        public void OnlyInstantCombatMonstersLeaveNoItems() =>
            CollectionAssert.AreEquivalent(
                new[] { MapInstanceType.InstantCombatInstance },
                Enum.GetValues<MapInstanceType>().Where(type => !InstanceKind.Of(type).DropsItems).ToArray());

        [TestMethod]
        public void GoldFallsOnlyInTheOpenWorld() =>
            CollectionAssert.AreEquivalent(
                new[] { MapInstanceType.BaseMapInstance },
                Enum.GetValues<MapInstanceType>().Where(type => InstanceKind.Of(type).DropsGold).ToArray());
    }
}
