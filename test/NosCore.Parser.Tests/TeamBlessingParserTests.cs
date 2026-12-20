//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using SpecLight;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class TeamBlessingParserTests
    {
        // Rows as the client's team.dat lays them out, one field per line ending in a bare CR.
        private const string BushtailBlessing =
            "#=======\t \rVNUM\t1\t1\rTITLE\tzts1e\rDESC\tzts2e\rTARGET\t156\t769\t1384\t844\t//Vnum\r" +
            "BUFF\t0\t1\t4\t1000\t/// slot, scope, target, card\r";

        private const string BlessingOfWater =
            "#=======\t \rVNUM\t5\t5\rTITLE\tzts9e\rDESC\tzts10e\rTARGET\t176\t581\t1446\t2618\rBUFF\t0\t1\t1\t1004\r";

        private const string FirstPrize =
            "#=======\t \rVNUM\t1000\t1000\rTITLE\tzts57e\rTARGET\t9404\t9178\t9179\t0\rBUFF\t1\t2\t1\t0\r";

        private string _folder;
        private readonly List<CardDto> _cards = new();
        private readonly List<NpcMonsterDto> _monsters = new();
        private readonly List<TeamBlessingDto> _blessings = new();
        private readonly List<TeamBlessingMemberDto> _members = new();
        private TeamBlessingParser _parser;

        [TestInitialize]
        public void Setup()
        {
            _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(_folder);
            var cards = DaoMock.Create<CardDto, short>();
            cards.Setup(s => s.LoadAllAsync()).ReturnsAsync(_cards);
            var monsters = DaoMock.Create<NpcMonsterDto, short>();
            monsters.Setup(s => s.LoadAllAsync()).ReturnsAsync(_monsters);
            var blessings = DaoMock.Create<TeamBlessingDto, short>();
            blessings.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<TeamBlessingDto>>()))
                .Callback<IEnumerable<TeamBlessingDto>>(r => _blessings.AddRange(r))
                .ReturnsAsync(true);
            var members = DaoMock.Create<TeamBlessingMemberDto, int>();
            members.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<TeamBlessingMemberDto>>()))
                .Callback<IEnumerable<TeamBlessingMemberDto>>(r => _members.AddRange(r))
                .ReturnsAsync(true);
            _parser = new TeamBlessingParser(cards.Object, monsters.Object, blessings.Object, members.Object,
                NullLoggerFactory.Instance, TestLocalizers.Log);
            _cards.AddRange(new short[] { 1000, 1004 }.Select(id => new CardDto { CardId = id }));
            _monsters.AddRange(new short[] { 156, 769, 1384, 844, 176, 581, 1446, 2618 }
                .Select(vnum => new NpcMonsterDto { NpcMonsterVNum = vnum }));
        }

        [TestCleanup]
        public void Cleanup() => Directory.Delete(_folder, true);

        [TestMethod]
        public async Task ABlessingKeepsItsTeamItsCardAndWhoItBlesses()
        {
            await new Spec("A blessing keeps its four NosMates, its card, where it works and who it blesses")
                .GivenAsync(TeamDatHolds_, BushtailBlessing + FirstPrize)
                .WhenAsync(TheFileIsParsed)
                .Then(Blessing_GrantsCard_, (short)1, (short)1000)
                .And(Blessing_WorksIn_, (short)1, TeamBlessingScope.CelestialSpire)
                .And(Blessing_Blesses_, (short)1, TeamBlessingTarget.NosMates)
                .And(BlessingAsksFor_, (short)1, new short[] { 156, 769, 1384, 844 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePrizeRowsAreNotBlessings()
        {
            await new Spec("The ranking prize rows are not read as blessings")
                .GivenAsync(TeamDatHolds_, BushtailBlessing + BlessingOfWater + FirstPrize)
                .WhenAsync(TheFileIsParsed)
                .Then(OnlyBlessings_AreStored, new short[] { 1, 5 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlessingWithAMissingMonsterIsSkipped()
        {
            await new Spec("A blessing whose NosMate is missing from the data is skipped")
                .GivenAsync(TeamDatHolds_, BushtailBlessing + BlessingOfWater)
                .And(MonsterIsMissing_, (short)2618)
                .WhenAsync(TheFileIsParsed)
                .Then(OnlyBlessings_AreStored, new short[] { 1 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlessingWithAMissingCardIsSkipped()
        {
            await new Spec("A blessing whose card is missing from the data is skipped")
                .GivenAsync(TeamDatHolds_, BushtailBlessing + BlessingOfWater)
                .And(CardIsMissing_, (short)1000)
                .WhenAsync(TheFileIsParsed)
                .Then(OnlyBlessings_AreStored, new short[] { 5 })
                .ExecuteAsync();
        }

        private Task TeamDatHolds_(string content) => File.WriteAllTextAsync(Path.Combine(_folder, "team.dat"), content);

        private void MonsterIsMissing_(short vnum) => _monsters.RemoveAll(m => m.NpcMonsterVNum == vnum);

        private void CardIsMissing_(short cardId) => _cards.RemoveAll(c => c.CardId == cardId);

        private Task TheFileIsParsed() => _parser.InsertTeamBlessingsAsync(_folder);

        private void Blessing_GrantsCard_(short id, short cardId) =>
            Assert.AreEqual(cardId, _blessings.Single(b => b.TeamBlessingId == id).CardId);

        private void Blessing_WorksIn_(short id, TeamBlessingScope scope) =>
            Assert.AreEqual(scope, _blessings.Single(b => b.TeamBlessingId == id).Scope);

        private void Blessing_Blesses_(short id, TeamBlessingTarget target) =>
            Assert.AreEqual(target, _blessings.Single(b => b.TeamBlessingId == id).Target);

        private void BlessingAsksFor_(short id, short[] vnums)
        {
            var members = _members.Where(m => m.TeamBlessingId == id).ToList();
            CollectionAssert.AreEqual(vnums, members.Select(m => m.NpcMonsterVNum).ToArray());
            Assert.AreEqual(members.Count, members.Select(m => m.TeamBlessingMemberId).Distinct().Count());
        }

        private void OnlyBlessings_AreStored(short[] ids)
        {
            CollectionAssert.AreEquivalent(ids, _blessings.Select(b => b.TeamBlessingId).ToArray());
            CollectionAssert.AreEquivalent(ids, _members.Select(m => m.TeamBlessingId).Distinct().ToArray());
        }
    }
}
