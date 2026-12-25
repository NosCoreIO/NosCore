//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class InstantCombatParserTests
    {
        private readonly List<InstantCombatMonsterDto> _existingMonsters = new();
        private readonly List<InstantCombatDropDto> _existingDrops = new();
        private readonly List<InstantCombatMonsterDto> _savedMonsters = new();
        private readonly List<InstantCombatDropDto> _savedDrops = new();
        private readonly List<short> _deletedMonsters = new();
        private readonly List<short> _deletedDrops = new();
        private readonly List<InstantCombatPrizeRequirementDto> _existingRequirements = new();
        private readonly List<InstantCombatPrizeRequirementDto> _savedRequirements = new();
        private readonly List<short> _deletedRequirements = new();
        private InstantCombatParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var monsters = DaoMock.Create<InstantCombatMonsterDto, short>();
            monsters.Setup(s => s.LoadAllAsync()).ReturnsAsync(_existingMonsters);
            monsters.Setup(s => s.TryDeleteAsync(It.IsAny<IEnumerable<short>>()))
                .Callback<IEnumerable<short>>(ids => _deletedMonsters.AddRange(ids))
                .ReturnsAsync(new List<InstantCombatMonsterDto>());
            monsters.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<InstantCombatMonsterDto>>()))
                .Callback<IEnumerable<InstantCombatMonsterDto>>(rows => _savedMonsters.AddRange(rows))
                .ReturnsAsync(true);
            var drops = DaoMock.Create<InstantCombatDropDto, short>();
            drops.Setup(s => s.LoadAllAsync()).ReturnsAsync(_existingDrops);
            drops.Setup(s => s.TryDeleteAsync(It.IsAny<IEnumerable<short>>()))
                .Callback<IEnumerable<short>>(ids => _deletedDrops.AddRange(ids))
                .ReturnsAsync(new List<InstantCombatDropDto>());
            drops.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<InstantCombatDropDto>>()))
                .Callback<IEnumerable<InstantCombatDropDto>>(rows => _savedDrops.AddRange(rows))
                .ReturnsAsync(true);
            var requirements = DaoMock.Create<InstantCombatPrizeRequirementDto, short>();
            requirements.Setup(s => s.LoadAllAsync()).ReturnsAsync(_existingRequirements);
            requirements.Setup(s => s.TryDeleteAsync(It.IsAny<IEnumerable<short>>()))
                .Callback<IEnumerable<short>>(ids => _deletedRequirements.AddRange(ids))
                .ReturnsAsync(new List<InstantCombatPrizeRequirementDto>());
            requirements.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<InstantCombatPrizeRequirementDto>>()))
                .Callback<IEnumerable<InstantCombatPrizeRequirementDto>>(rows => _savedRequirements.AddRange(rows))
                .ReturnsAsync(true);
            _parser = new InstantCombatParser(monsters.Object, drops.Object, requirements.Object, NullLogger<InstantCombatParser>.Instance,
                TestLocalizers.Log);
        }

        [TestMethod]
        public async Task EveryWaveRowIsStoredInOrderWithIdsFromOne()
        {
            await _parser.InsertInstantCombatWavesAsync();

            Assert.AreEqual(InstantCombatWaves.Monsters.Count, _savedMonsters.Count);
            Assert.AreEqual(InstantCombatWaves.Drops.Count, _savedDrops.Count);
            CollectionAssert.AreEqual(Enumerable.Range(1, _savedMonsters.Count).Select(i => (short)i).ToList(),
                _savedMonsters.Select(m => m.InstantCombatMonsterId).ToList());
            CollectionAssert.AreEqual(Enumerable.Range(1, _savedDrops.Count).Select(i => (short)i).ToList(),
                _savedDrops.Select(d => d.InstantCombatDropId).ToList());
        }

        [TestMethod]
        public async Task ARowKeepsEveryColumnOfItsTable()
        {
            await _parser.InsertInstantCombatWavesAsync();

            var monster = InstantCombatWaves.Monsters[0];
            var savedMonster = _savedMonsters[0];
            Assert.AreEqual(monster, (savedMonster.LevelMinimum, savedMonster.Wave, savedMonster.NpcMonsterVNum,
                savedMonster.Amount, savedMonster.IsMoving));
            var drop = InstantCombatWaves.Drops[0];
            var savedDrop = _savedDrops[0];
            Assert.AreEqual(drop, (savedDrop.LevelMinimum, savedDrop.Wave, savedDrop.ItemVNum, savedDrop.Amount, savedDrop.Chance));
            var box = InstantCombatWaves.Drops[^1];
            Assert.AreEqual<(byte, byte, short, short, int?)>((80, 3, 5723, 1, 3_500), box);
            Assert.AreEqual(box.Chance, _savedDrops[^1].Chance);
            var requirement = InstantCombatWaves.PrizeRequirements[0];
            var savedRequirement = _savedRequirements[0];
            Assert.AreEqual(requirement, (savedRequirement.LevelMinimum, savedRequirement.Wave, savedRequirement.RequiredDamage, savedRequirement.Gold));
        }

        [TestMethod]
        public async Task ARerunReplacesTheStoredRows()
        {
            _existingMonsters.Add(new InstantCombatMonsterDto { InstantCombatMonsterId = 900 });
            _existingDrops.Add(new InstantCombatDropDto { InstantCombatDropId = 901 });
            _existingRequirements.Add(new InstantCombatPrizeRequirementDto { InstantCombatPrizeRequirementId = 902 });

            await _parser.InsertInstantCombatWavesAsync();

            CollectionAssert.AreEqual(new short[] { 900 }, _deletedMonsters);
            CollectionAssert.AreEqual(new short[] { 901 }, _deletedDrops);
            CollectionAssert.AreEqual(new short[] { 902 }, _deletedRequirements);
            Assert.AreEqual(InstantCombatWaves.PrizeRequirements.Count, _savedRequirements.Count);
            Assert.AreEqual(InstantCombatWaves.Monsters.Count, _savedMonsters.Count);
        }
    }
}
