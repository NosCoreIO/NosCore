//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class SkillSummonParserTests
    {
        private const short MeteorStorm = 1331;
        private const short SuperAbracadabra = 1138;
        private const short FirstMeteorite = 2352;
        private const short SecondMeteorite = 2353;

        private readonly List<SkillDto> _skills = new();
        private readonly List<NpcMonsterDto> _monsters = new();
        private readonly List<SkillSummonDto> _saved = new();
        private SkillSummonParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var skills = DaoMock.Create<SkillDto, short>();
            skills.Setup(s => s.LoadAllAsync()).ReturnsAsync(_skills);
            var monsters = DaoMock.Create<NpcMonsterDto, short>();
            monsters.Setup(s => s.LoadAllAsync()).ReturnsAsync(_monsters);
            var rows = DaoMock.Create<SkillSummonDto, int>();
            rows.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<SkillSummonDto>>()))
                .Callback<IEnumerable<SkillSummonDto>>(r =>
                {
                    var written = r.ToList();
                    _saved.RemoveAll(s => written.Any(w => w.SkillSummonId == s.SkillSummonId));
                    _saved.AddRange(written);
                })
                .ReturnsAsync(true);
            rows.Setup(s => s.LoadAllAsync()).ReturnsAsync(_saved);
            rows.Setup(s => s.TryDeleteAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync((IEnumerable<int> ids) =>
                {
                    var deleted = _saved.Where(s => ids.Contains(s.SkillSummonId)).ToList();
                    _saved.RemoveAll(deleted.Contains);
                    return deleted;
                });
            _parser = new SkillSummonParser(skills.Object, monsters.Object, rows.Object,
                NullLogger<SkillSummonParser>.Instance, TestLocalizers.Log);
            _monsters.Add(new NpcMonsterDto { NpcMonsterVNum = FirstMeteorite });
            _monsters.Add(new NpcMonsterDto { NpcMonsterVNum = SecondMeteorite });
        }

        [TestMethod]
        public async Task MeteorStormCallsBothMeteoritesSevenToThree()
        {
            _skills.Add(new SkillDto { SkillVNum = MeteorStorm });

            await _parser.InsertSkillSummonsAsync();

            CollectionAssert.AreEquivalent(
                new[] { (FirstMeteorite, (byte)7), (SecondMeteorite, (byte)3) },
                _saved.Where(r => r.SkillVNum == MeteorStorm).Select(r => (r.NpcMonsterVNum, r.Weight)).ToArray());
            Assert.AreEqual(_saved.Count, _saved.Select(r => r.SkillSummonId).Distinct().Count());
        }

        [TestMethod]
        public async Task SuperAbracadabraCallsItsFourDarkClones()
        {
            short[] clones = [2112, 2113, 2114, 2115];
            _skills.Add(new SkillDto { SkillVNum = SuperAbracadabra });
            _monsters.AddRange(clones.Select(vnum => new NpcMonsterDto { NpcMonsterVNum = vnum }));

            await _parser.InsertSkillSummonsAsync();

            CollectionAssert.AreEquivalent(clones, _saved.Select(r => r.NpcMonsterVNum).ToArray());
        }

        [TestMethod]
        public async Task SkillsAndMonstersMissingFromTheDataAreSkipped()
        {
            _skills.Add(new SkillDto { SkillVNum = MeteorStorm });
            _monsters.RemoveAll(m => m.NpcMonsterVNum == SecondMeteorite);

            await _parser.InsertSkillSummonsAsync();

            Assert.AreEqual(FirstMeteorite, _saved.Single().NpcMonsterVNum);
        }

        [TestMethod]
        public async Task RerunAfterAMonsterLeftTheDataMatchesAFreshImport()
        {
            _skills.Add(new SkillDto { SkillVNum = MeteorStorm });
            await _parser.InsertSkillSummonsAsync();
            _monsters.RemoveAll(m => m.NpcMonsterVNum == FirstMeteorite);

            await _parser.InsertSkillSummonsAsync();

            Assert.AreEqual(SecondMeteorite, _saved.Single().NpcMonsterVNum);
        }

        [TestMethod]
        public async Task NothingIsWrittenWithoutTheSkill()
        {
            await _parser.InsertSkillSummonsAsync();

            Assert.AreEqual(0, _saved.Count);
        }
    }
}
