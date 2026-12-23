//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    [TestClass]
    public class ClassChangeServiceTests
    {
        private const int SwordsmanMaxHp = 4321;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IGameEventDispatcher> _gameEvents;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            World.Freeze<Mock<IVitalityService>>()
                .Setup(s => s.Refresh(It.IsAny<PlayerComponentBundle>()))
                .Callback<PlayerComponentBundle>(p => p.MaxHp = p.Class == CharacterClassType.Swordsman ? SwordsmanMaxHp : 100)
                .Returns(true);
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
        }

        [TestMethod]
        public async Task TheNewClassHealthIsUsedAtOnce()
        {
            await new Spec("A class change fills the health bar of the new class, not the adventurer's")
                .Given(TheCharacterIsAnAdventurerWith_MaxHp, 100)
                .WhenAsync(ChangingClassTo_, CharacterClassType.Swordsman)
                .Then(TheMaxHpShouldBe_, SwordsmanMaxHp)
                .And(TheHpShouldBe_, SwordsmanMaxHp)
                .And(TheStatPacketShouldShow_, SwordsmanMaxHp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNewClassWalkingSpeedIsApplied()
        {
            await new Spec("A class change refreshes the walking speed, which differs between classes")
                .Given(TheCharacterIsAnAdventurerWith_MaxHp, 100)
                .WhenAsync(ChangingClassTo_, CharacterClassType.Swordsman)
                .Then(TheMovementConditionShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TrainingCoursesAndTattoosAreKept()
        {
            await new Spec("A class change drops the adventurer's skills but keeps the training courses and tattoos")
                .Given(TheCharacterIsAnAdventurerWith_MaxHp, 100)
                .And(TheCharacterKnowsAnAdventurerSkill_ATrainingCourse_AndATattoo_, (short)200, (short)21, (short)1600)
                .WhenAsync(ChangingClassTo_, CharacterClassType.Swordsman)
                .Then(TheCharacterShouldKnow_, new short[] { 21, 1600 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePetsStayInTheMateList()
        {
            await new Spec("A class change clears the client's mate list and sends the pets back into it")
                .Given(TheCharacterIsAnAdventurerWith_MaxHp, 100)
                .AndAsync(TheCharacterOwnsAPet_, (short)9)
                .WhenAsync(ChangingClassTo_, CharacterClassType.Mage)
                .Then(TheMateListShouldBeSentAfterItIsCleared_, (short)9)
                .ExecuteAsync();
        }

        private async Task TheCharacterOwnsAPet_(short vNum)
        {
            var owned = await World.MateDao.TryInsertOrUpdateAsync(new MateDto
            {
                CharacterId = _session.Character.CharacterId, VNum = vNum, MateType = MateType.Pet, Level = 15
            }) ?? throw new AssertFailedException("The pet was not stored.");
            var mate = World.Create<GameObject.Services.MateService.MateService>().Adopt(owned, new NpcMonsterDto { NpcMonsterVNum = vNum }, []);
            _session.Character.Mates[mate.MateTransportId] = mate;
        }

        private void TheMateListShouldBeSentAfterItIsCleared_(short vNum)
        {
            var packets = _session.LastPackets.ToList();
            var cleared = packets.FindLastIndex(p => p is PclearPacket);
            Assert.IsTrue(cleared >= 0, "The mate list was never cleared.");
            Assert.AreEqual((long)vNum, packets.Skip(cleared).OfType<ScpPacket>().Single().NpcMonsterVNum);
        }

        private void TheCharacterKnowsAnAdventurerSkill_ATrainingCourse_AndATattoo_(short skill, short course, short tattoo)
        {
            Learn(new SkillDto { SkillVNum = skill, SkillType = 1, Class = 0 });
            Learn(new SkillDto { SkillVNum = course, SkillType = 0, Class = 0 });
            Learn(new SkillDto { SkillVNum = tattoo, SkillType = 1, Class = 27 });
        }

        private void Learn(SkillDto skill) =>
            _session.Character.Skills[skill.SkillVNum] = new CharacterSkill { SkillVNum = skill.SkillVNum, Skill = skill };

        private void TheCharacterShouldKnow_(short[] skills) =>
            CollectionAssert.AreEquivalent(skills, _session.Character.Skills.Keys.ToArray());

        private void TheCharacterIsAnAdventurerWith_MaxHp(int maxHp)
        {
            _session.Character.Class = CharacterClassType.Adventurer;
            _session.Character.MaxHp = maxHp;
            _session.Character.Hp = maxHp;
        }

        private Task ChangingClassTo_(CharacterClassType classType) =>
            World.Create<ClassChangeService>().ChangeClassAsync(_session, classType);

        private void TheMaxHpShouldBe_(int maxHp) => Assert.AreEqual(maxHp, _session.Character.MaxHp);

        private void TheHpShouldBe_(int hp) => Assert.AreEqual(hp, _session.Character.Hp);

        private void TheStatPacketShouldShow_(int maxHp) =>
            Assert.AreEqual(maxHp, _session.LastPackets.OfType<StatPacket>().Last().HpMaximum);

        private void TheMovementConditionShouldBeRefreshed()
        {
            var characterId = _session.Character.CharacterId;
            _gameEvents.Verify(e => e.RaiseAsync(It.Is<MovementConditionChangedEvent>(
                evt => evt.Target.VisualId == characterId)), Times.Once);
        }
    }
}
