//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class NpcCombatCatalogTests
    {
        [TestMethod]
        public void SkillsBucketByMonsterVnum()
        {
            var catalog = new NpcCombatCatalog(
                new List<NpcMonsterSkillDto>
                {
                    new() { NpcMonsterSkillId = 1, NpcMonsterVNum = 10, SkillVNum = 100 },
                    new() { NpcMonsterSkillId = 2, NpcMonsterVNum = 10, SkillVNum = 200 },
                    new() { NpcMonsterSkillId = 3, NpcMonsterVNum = 20, SkillVNum = 300 },
                },
                new List<DropDto>(),
                new List<BCardDto>(),
                new List<MapTypeMapDto>(), new List<MapTypeDto>());

            var skills = catalog.GetSkills(10);
            Assert.AreEqual(2, skills.Count);
        }

        [TestMethod]
        public void DropsFilterOutNonMobEntries()
        {
            var catalog = new NpcCombatCatalog(
                new List<NpcMonsterSkillDto>(),
                new List<DropDto>
                {
                    new() { DropId = 1, VNum = 1, Amount = 1, DropChance = 500, MonsterVNum = 10 },
                    new() { DropId = 2, VNum = 2, Amount = 1, DropChance = 500, MonsterVNum = null, MapTypeId = MapTypeType.Act1 },
                },
                new List<BCardDto>(),
                new List<MapTypeMapDto>(), new List<MapTypeDto>());

            Assert.AreEqual(1, catalog.GetDrops(10).Count, "only mob-specific drops should be indexed");
        }

        [TestMethod]
        public void GoldMultiplierIsTheHighestOfTheMapsTypes()
        {
            var catalog = new NpcCombatCatalog(
                new List<NpcMonsterSkillDto>(),
                new List<DropDto>(),
                new List<BCardDto>(),
                new List<MapTypeMapDto>
                {
                    new() { MapId = 1, MapTypeId = MapTypeType.Act1 },
                    new() { MapId = 130, MapTypeId = MapTypeType.Act4 },
                    new() { MapId = 130, MapTypeId = MapTypeType.Act42 },
                },
                new List<MapTypeDto>
                {
                    new() { MapTypeId = MapTypeType.Act1, MapTypeName = "Act1" },
                    new() { MapTypeId = MapTypeType.Act4, MapTypeName = "Act4" },
                    new() { MapTypeId = MapTypeType.Act42, MapTypeName = "Act42", GoldMultiplier = 2 },
                });

            Assert.AreEqual(1, catalog.GetGoldMultiplier(1));
            Assert.AreEqual(2, catalog.GetGoldMultiplier(130));
            Assert.AreEqual(1, catalog.GetGoldMultiplier(999));
        }

        [TestMethod]
        public void OneTypeOfTheMapIsEnoughToGiveChampionExperience()
        {
            var catalog = new NpcCombatCatalog([], [], [],
                [
                    new() { MapId = 1, MapTypeId = MapTypeType.Act1 },
                    new() { MapId = 229, MapTypeId = MapTypeType.Act1 },
                    new() { MapId = 229, MapTypeId = MapTypeType.Act61 }
                ],
                [
                    new() { MapTypeId = MapTypeType.Act1, MapTypeName = "Act1" },
                    new() { MapTypeId = MapTypeType.Act61, MapTypeName = "Act6.1", GivesChampionExperience = true }
                ]);

            Assert.IsFalse(catalog.GivesChampionExperience(1));
            Assert.IsTrue(catalog.GivesChampionExperience(229));
            Assert.IsFalse(catalog.GivesChampionExperience(999));
        }

        [TestMethod]
        public void MapDropsFollowTheMapTypes()
        {
            var catalog = new NpcCombatCatalog(
                new List<NpcMonsterSkillDto>(),
                new List<DropDto>
                {
                    new() { DropId = 1, VNum = 1, Amount = 1, DropChance = 500, MonsterVNum = 10, MapTypeId = MapTypeType.Act1 },
                    new() { DropId = 2, VNum = 2, Amount = 1, DropChance = 500, MonsterVNum = null, MapTypeId = MapTypeType.Act1 },
                    new() { DropId = 3, VNum = 3, Amount = 1, DropChance = 500, MonsterVNum = null, MapTypeId = MapTypeType.Act2 },
                },
                new List<BCardDto>(),
                new List<MapTypeMapDto>
                {
                    new() { MapId = 1, MapTypeId = MapTypeType.Act1 },
                    new() { MapId = 145, MapTypeId = MapTypeType.Act2 },
                },
                new List<MapTypeDto>());

            CollectionAssert.AreEqual(new short[] { 2 }, catalog.GetMapDrops(1).Select(d => d.VNum).ToArray());
            CollectionAssert.AreEqual(new short[] { 3 }, catalog.GetMapDrops(145).Select(d => d.VNum).ToArray());
            Assert.AreEqual(0, catalog.GetMapDrops(999).Count);
        }

        [TestMethod]
        public void AMapDropsItsOwnItemsBesidesThoseOfItsType()
        {
            var catalog = new NpcCombatCatalog(new(),
                [new() { VNum = 2, MapTypeId = MapTypeType.Act51 }, new() { VNum = 3, MapId = 181 }, new() { VNum = 4, MapId = 5 }],
                new(),
                [new() { MapId = 181, MapTypeId = MapTypeType.Act51 }, new() { MapId = 182, MapTypeId = MapTypeType.Act51 }],
                new());

            CollectionAssert.AreEqual(new short[] { 2, 3 }, catalog.GetMapDrops(181).Select(d => d.VNum).ToArray());
            CollectionAssert.AreEqual(new short[] { 2 }, catalog.GetMapDrops(182).Select(d => d.VNum).ToArray());
            CollectionAssert.AreEqual(new short[] { 4 }, catalog.GetMapDrops(5).Select(d => d.VNum).ToArray());
        }

        [TestMethod]
        public void UnknownVnumsReturnEmptyLists()
        {
            var catalog = new NpcCombatCatalog(new(), new(), new(), new(), new());
            Assert.AreEqual(0, catalog.GetSkills(999).Count);
            Assert.AreEqual(0, catalog.GetDrops(999).Count);
            Assert.AreEqual(0, catalog.GetNpcBCards(999).Count);
            Assert.AreEqual(0, catalog.GetSkillBCards(999).Count);
        }
    }
}
