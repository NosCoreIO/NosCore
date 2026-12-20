//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.GameObject.Tests.Services.SkillService
{
    [TestClass]
    public class SkillDeletionTests
    {
        private TestWorld World;
        private NosCore.GameObject.Services.SkillService.SkillService _service;
        private ClientSession _session;
        private RememberingSkillDao _dao;

        private static readonly SkillDto Slash = new() { SkillVNum = 220, SkillType = 1, Class = 1, CastId = 0 };
        private static readonly SkillDto Combo = new() { SkillVNum = 222, SkillType = 1, Class = 1, CastId = 2, LevelMinimum = 1, CpCost = 5 };
        private static readonly SkillDto ComboPlus = new()
            { SkillVNum = 330, SkillType = 2, Class = 1, CastId = 2, UpgradeSkill = 222, UpgradeType = 1, LevelMinimum = 10, CpCost = 2 };
        private static readonly SkillDto Strike = new() { SkillVNum = 1525, SkillType = 1, Class = 4, CastId = 0 };
        private static readonly SkillDto Kick = new() { SkillVNum = 1529, SkillType = 1, Class = 4, CastId = 1 };
        private static readonly SkillDto Passive = new() { SkillVNum = 20, SkillType = 0, CastId = 0 };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Class = CharacterClassType.Swordsman;
            _session.Character.JobLevel = 20;
            _session.Character.Gold = 1000;
            _dao = new RememberingSkillDao();
            var skills = new List<SkillDto> { Slash, Combo, ComboPlus, Passive, Strike, Kick };
            _service = new NosCore.GameObject.Services.SkillService.SkillService(_dao, skills,
                new NosCore.GameObject.Services.SkillService.SkillCatalog(skills), new Mock<IVitalityService>().Object,
                new Mock<IBattleStatsProvider>().Object, World.Create<NosCore.GameObject.Services.ExperienceService.LevelService>(),
                new NosCore.Algorithm.SkillPointService.SkillPointService(), World.Create<SkillCastService>());
        }

        private CharacterSkill Know(SkillDto skill)
        {
            var known = new CharacterSkill { Id = Guid.NewGuid(), CharacterId = _session.Character.VisualId, SkillVNum = skill.SkillVNum, Skill = skill };
            _session.Character.Skills[skill.SkillVNum] = known;
            _dao.Rows.Add(new CharacterSkillDto { Id = known.Id, CharacterId = known.CharacterId, SkillVNum = skill.SkillVNum });
            return known;
        }

        private Game18NConstString? LastMessage() => _session.GetLastPacket<MsgiPacket>()?.Message;

        [TestMethod]
        public async Task ADeletedSkillLeavesTheListAndTheDatabase()
        {
            Know(Slash);
            Know(Combo);

            await _service.DeleteAsync(_session.Character, Combo.SkillVNum);

            Assert.IsFalse(_session.Character.Skills.ContainsKey(Combo.SkillVNum));
            Assert.IsFalse(_dao.Rows.Any(r => r.SkillVNum == Combo.SkillVNum));
            Assert.IsFalse(_session.LastPackets.OfType<SkiPacket>().Single().Skills?.Any(s => s?.SkillVnum == Combo.SkillVNum) == true);
            Assert.AreEqual(1000, _session.Character.Gold);
        }

        [TestMethod]
        public async Task TheClassBasicAttackCannotBeDeleted()
        {
            Know(Slash);

            await _service.DeleteAsync(_session.Character, Slash.SkillVNum);

            Assert.IsTrue(_session.Character.Skills.ContainsKey(Slash.SkillVNum));
            Assert.AreEqual(Game18NConstString.SkillCanNotBeDelleted, LastMessage());
        }

        [TestMethod]
        public async Task AMartialArtistsBasicAttackCannotBeDeleted()
        {
            _session.Character.Class = CharacterClassType.MartialArtist;
            Know(Strike);

            await _service.DeleteAsync(_session.Character, Strike.SkillVNum);

            Assert.IsTrue(_session.Character.Skills.ContainsKey(Strike.SkillVNum));
            Assert.AreEqual(Game18NConstString.SkillCanNotBeDelleted, LastMessage());
        }

        [TestMethod]
        public void TheSkillBarLeadsWithTheClassBasicAttacks()
        {
            _session.Character.Class = CharacterClassType.MartialArtist;
            Know(Strike);
            Know(Kick);

            var ski = _session.Character.GenerateSki(useSpecialist: false);

            Assert.AreEqual(Strike.SkillVNum, ski.PrimarySkillVnum);
            Assert.AreEqual(Kick.SkillVNum, ski.SecondarySkillVnum);
        }

        [TestMethod]
        public async Task ASkillWithAPlusSkillOnItCannotBeDeleted()
        {
            Know(Combo);
            Know(ComboPlus);

            await _service.DeleteAsync(_session.Character, Combo.SkillVNum);

            Assert.IsTrue(_session.Character.Skills.ContainsKey(Combo.SkillVNum));
            Assert.AreEqual(Game18NConstString.CannotDeleteIfLinkedToSkill, LastMessage());
        }

        [TestMethod]
        public async Task APlusSkillCanBeDeleted()
        {
            Know(Combo);
            Know(ComboPlus);

            await _service.DeleteAsync(_session.Character, ComboPlus.SkillVNum);

            Assert.IsFalse(_session.Character.Skills.ContainsKey(ComboPlus.SkillVNum));
            Assert.IsTrue(_session.Character.Skills.ContainsKey(Combo.SkillVNum));
        }

        [TestMethod]
        public async Task NoSkillIsDeletedWhileOneCoolsDown()
        {
            Know(Combo);
            _session.Character.Skills[Slash.SkillVNum] = new CharacterSkill
            {
                SkillVNum = Slash.SkillVNum,
                Skill = new SkillDto { SkillVNum = 220, SkillType = 1, Class = 1, CastId = 0, Cooldown = 100 },
                LastUse = World.Clock.GetCurrentInstant()
            };

            await _service.DeleteAsync(_session.Character, Combo.SkillVNum);

            Assert.IsTrue(_session.Character.Skills.ContainsKey(Combo.SkillVNum));
            Assert.AreEqual(Game18NConstString.SkillResetToDelete, LastMessage());
        }

        [TestMethod]
        public async Task AnUnknownSkillOrAPassiveIsIgnored()
        {
            Know(Passive);

            await _service.DeleteAsync(_session.Character, Combo.SkillVNum);
            await _service.DeleteAsync(_session.Character, Passive.SkillVNum);

            Assert.IsTrue(_session.Character.Skills.ContainsKey(Passive.SkillVNum));
            Assert.IsFalse(_session.LastPackets.Any());
        }
    }
}
