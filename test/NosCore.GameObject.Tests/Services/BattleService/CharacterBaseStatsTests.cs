//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.CloseDefenceService;
using NosCore.Algorithm.DistanceDefenceService;
using NosCore.Algorithm.DistanceDodgeService;
using NosCore.Algorithm.HitDodgeService;
using NosCore.Algorithm.HitRateService;
using NosCore.Algorithm.MagicDefenceService;
using NosCore.Algorithm.SecondaryHitRateService;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class CharacterBaseStatsTests
    {
        private TestWorld World;
        private ClientSession _session;
        private BattleStatsProvider _provider;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>());
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            _provider = BattleStats.Provider(buffs.Object, equipment.Object);
        }

        [TestMethod]
        [DataRow(CharacterClassType.Adventurer, (byte)1)]
        [DataRow(CharacterClassType.Swordsman, (byte)23)]
        [DataRow(CharacterClassType.Archer, (byte)47)]
        [DataRow(CharacterClassType.Mage, (byte)80)]
        [DataRow(CharacterClassType.MartialArtist, (byte)99)]
        public void ABareCharacterHasTheClassTablesOfItsLevel(CharacterClassType cls, byte level)
        {
            _session.Character.Class = cls;
            _session.Character.Level = level;

            var stats = _provider.GetStats(_session.Character);

            Assert.AreEqual(new HitRateService().GetHitRate(cls, level), stats.HitRate);
            Assert.AreEqual(new SecondaryHitRateService().GetSecondaryHitRate(cls, level), stats.DistanceRate);
            Assert.AreEqual(new CloseDefenceService().GetCloseDefence(cls, level), stats.Defence);
            Assert.AreEqual(new DistanceDefenceService().GetDistanceDefence(cls, level), stats.DistanceDefence);
            Assert.AreEqual(new MagicDefenceService().GetMagicDefence(cls, level), stats.MagicDefence);
            Assert.AreEqual(new HitDodgeService().GetHitDodge(cls, level), stats.DefenceDodge);
            Assert.AreEqual(new DistanceDodgeService().GetDistanceDodge(cls, level), stats.DistanceDefenceDodge);
        }
    }
}
