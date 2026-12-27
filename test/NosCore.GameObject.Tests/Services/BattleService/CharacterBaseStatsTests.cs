//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.Algorithm.AttributeService;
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
        private readonly List<BuffInstance> _active = [];
        private readonly List<BCardDto> _worn = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(_active);
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(() => EquipmentStats.None with { BCards = _worn });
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

            var attributes = new AttributeService();
            var expected = attributes.GetStats(cls, attributes.GetAttributes(cls, level));
            Assert.AreEqual(expected, new AttributeStats(stats.MinHit, stats.MinDistance, stats.HitRate, stats.DistanceRate,
                stats.Defence, stats.DistanceDefence, stats.MagicDefence, stats.DefenceDodge, stats.DistanceDefenceDodge));
        }

        [TestMethod]
        public void TheCharacterWindowShowsWhatGearAddsButNoRunningCard()
        {
            var bare = _provider.GetSheet(_session.Character).MinHit;
            _worn.Add(MoreAttack(30));
            _active.Add(new BuffInstance(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue, [MoreAttack(200)]));

            Assert.AreEqual(bare + 30, _provider.GetSheet(_session.Character).MinHit);
            Assert.AreEqual(bare + 230, _provider.GetStats(_session.Character).MinHit);
        }

        private static BCardDto MoreAttack(int amount) => new()
        {
            Type = BCardEffect.AttackPowerAllAttacksIncreased.Type(),
            SubType = BCardEffect.AttackPowerAllAttacksIncreased.SubType(),
            FirstData = amount,
        };

        [TestMethod]
        public void AnNpcIsToldApartFromAMonster()
        {
            var kind = new NpcMonsterDto { NpcMonsterVNum = 503, MaxHp = 10 };
            var npc = _provider.GetStats(_session.Character.MapInstance.SummonNpc(kind, 5, 5));
            var monster = _provider.GetStats(_session.Character.MapInstance.SummonMonster(kind, 5, 5, true));

            Assert.IsTrue(npc is { IsNpc: true, IsMonster: true });
            Assert.IsTrue(monster is { IsNpc: false, IsMonster: true });
        }
    }
}
