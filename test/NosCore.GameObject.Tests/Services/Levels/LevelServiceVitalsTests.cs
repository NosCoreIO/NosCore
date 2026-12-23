//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Tests.Services.BattleService;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.HpService;
using NosCore.Algorithm.MpService;
using NosCore.Algorithm.SpecialistPointService;
using NosCore.Algorithm.SpPerfectionService;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.Levels
{
    [TestClass]
    public class LevelServiceVitalsTests
    {
        private TestWorld World;
        private ClientSession _session;
        private ExperienceProgressionService _progression;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Class = CharacterClassType.Swordsman;
            _session.Character.Level = 20;
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns(new List<BuffInstance>());
            var vitality = new VitalityService(new HpService(), new MpService(),
                Effects.Lasting(new EquipmentStatsService(new CardCatalog(new List<CardDto>(), new List<BCardDto>(), new List<ItemDto>()), new EquipmentSetCatalog([], [], [], []),
                    new SpecialistCardService(new SpecialistPointService()), new SpPerfectionService(), RuneMock.Effects(), ShellMock.Upgrades()),
                    new PassiveSkillService(new NpcCombatCatalog([], [], [], [], []))),
                buffs.Object);
            vitality.Refresh(_session.Character);
            World.Inject<IVitalityService>(vitality);
            _progression = World.Create<ExperienceProgressionService>();
        }

        [TestMethod]
        public async Task ASetLevelFillsTheMaximumsOfTheNewLevel()
        {
            await _progression.SetLevelAsync(_session.Character, 27);

            Assert.AreEqual((int)new HpService().GetHp(CharacterClassType.Swordsman, 27), _session.Character.MaxHp);
            Assert.AreEqual((int)new MpService().GetMp(CharacterClassType.Swordsman, 27), _session.Character.MaxMp);
            Assert.AreEqual(_session.Character.MaxHp, _session.Character.Hp);
            Assert.AreEqual(_session.Character.MaxMp, _session.Character.Mp);
        }
    }
}
