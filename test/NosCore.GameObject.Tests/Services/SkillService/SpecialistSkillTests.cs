//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.BattleService;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Quicklist;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.SkillService
{
    [TestClass]
    public class SpecialistSkillTests
    {
        private TestWorld World;
        // Flame Druid.
        private const short MorphOfCard = 42;

        private const int ClassTheOldRuleWouldPick = 31 + MorphOfCard;

        private NosCore.GameObject.Services.SkillService.SkillService _service;
        private ClientSession _session;

        private static readonly List<SkillDto> Catalog = new()
        {
            // the adventurer's class skills
            new SkillDto { SkillVNum = 200, IsAdventurerSkill = true, Class = 0, LevelMinimum = 1, CastId = 0 },
            new SkillDto { SkillVNum = 201, IsAdventurerSkill = true, Class = 0, LevelMinimum = 1, CastId = 1 },
            // the Flame Druid's skills, spread over two classes as in the file
            new SkillDto { SkillVNum = 900, Class = 70, UpgradeType = MorphOfCard, LevelMinimum = 1, CastId = 0 },
            new SkillDto { SkillVNum = 901, Class = 71, UpgradeType = MorphOfCard, LevelMinimum = 5, CastId = 8 },
            new SkillDto { SkillVNum = 902, Class = 71, UpgradeType = MorphOfCard, LevelMinimum = 50, CastId = 9 },
            // the other card: its class is precisely the one 31 + 42 went for
            new SkillDto { SkillVNum = 950, Class = (byte)ClassTheOldRuleWouldPick, UpgradeType = 46, LevelMinimum = 1, CastId = 0 },
        };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _service = new NosCore.GameObject.Services.SkillService.SkillService(
                DaoMock.Create<CharacterSkillDto, Guid>().Object, Catalog, new NosCore.GameObject.Services.SkillService.SkillCatalog(Catalog),
                new Mock<IBattleStatsProvider>().Object,
                World.Create<NosCore.GameObject.Services.ExperienceService.LevelService>(), new NosCore.Algorithm.SkillPointService.SkillPointService(),
                World.Create<SkillCastService>());
        }

        [TestMethod]
        public async Task TransformingGrantsTheCardSkills()
        {
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 10);

            var learned = _session.Character.Skills.Keys.ToList();
            CollectionAssert.Contains(learned, (short)900);
            CollectionAssert.Contains(learned, (short)901);
        }

        [TestMethod]
        public async Task TransformingOpensTheFirstPageOfTheQuickbar()
        {
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 10);

            Assert.IsFalse(_session.LastPackets.OfType<SkiPacket>().Single().KeepsQuickbarPage);
        }

        [TestMethod]
        public async Task SkillsAboveTheCardLevelAreNotGranted()
        {
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 10);

            CollectionAssert.DoesNotContain(_session.Character.Skills.Keys.ToList(), (short)902);
        }

        [TestMethod]
        public async Task RaisingTheCardLevelUnlocksTheRest()
        {
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 10);
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 60);

            CollectionAssert.Contains(_session.Character.Skills.Keys.ToList(), (short)902);
        }

        [TestMethod]
        public async Task ALevelUpWhileTransformedTeachesTheUnlockedSkills()
        {
            WearTheCard();
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 10);
            _session.LastPackets.Clear();

            var learned = await _service.LearnSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 50);

            Assert.IsTrue(learned);
            CollectionAssert.Contains(_session.Character.Skills.Keys.ToList(), (short)902);
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.SkillLearned));
            Assert.IsTrue(_session.LastPackets.OfType<SkiPacket>().Single().KeepsQuickbarPage);
        }

        [TestMethod]
        public async Task ALevelUpWhileTransformedKeepsTheCooldownsOfKnownSkills()
        {
            WearTheCard();
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 10);
            var lastUse = World.Clock.GetCurrentInstant();
            _session.Character.Skills[901].LastUse = lastUse;

            await _service.LearnSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 50);

            Assert.AreEqual(lastUse, _session.Character.Skills[901].LastUse);
        }

        [TestMethod]
        public async Task ALevelUpThatUnlocksNothingSaysNothing()
        {
            WearTheCard();
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 10);
            _session.LastPackets.Clear();

            var learned = await _service.LearnSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 11);

            Assert.IsFalse(learned);
            Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());
        }

        [TestMethod]
        public async Task AnotherCardSkillsNeverLeakIn()
        {
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 99);

            var learned = _session.Character.Skills.Keys.ToList();
            CollectionAssert.DoesNotContain(learned, (short)950);
            CollectionAssert.Contains(learned, (short)900);
            CollectionAssert.Contains(learned, (short)901);
        }

        // One card, two classes: taking only one means half a bar.
        [TestMethod]
        public async Task ACardSpreadOverTwoClassesGivesAllOfThem()
        {
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 99);

            var learned = _session.Character.Skills.Keys.ToList();
            CollectionAssert.Contains(learned, (short)900);
            CollectionAssert.Contains(learned, (short)901);
            CollectionAssert.Contains(learned, (short)902);
        }

        [TestMethod]
        public async Task SwappingCardReplacesTheSkillsInsteadOfPilingThemUp()
        {
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 99);
            await _service.LoadSpecialistSkillsAsync(_session.Character, morph: 46, spLevel: 99);

            var learned = _session.Character.Skills.Keys.ToList();
            CollectionAssert.Contains(learned, (short)950);
            CollectionAssert.DoesNotContain(learned, (short)900);
        }

        [TestMethod]
        public async Task RemovingTheCardTakesItsSkillsAway()
        {
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 99);
            await _service.UnloadSpecialistSkillsAsync(_session.Character);

            Assert.IsFalse(_session.Character.Skills.Keys.Any(v => v is 900 or 901 or 902));
        }

        [TestMethod]
        [DataRow(false, DisplayName = "The timer of a specialist skill goes with it")]
        [DataRow(true, DisplayName = "The timer of a class skill used since on the same cast id stays")]
        public async Task RemovingTheCardDropsTheTimersOfItsSkillsOnly(bool classSkillUsedSince)
        {
            var used = NodaTime.Instant.FromUtc(2026, 1, 1, 0, 0);
            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 99);
            var specialist = _session.Character.Skills[901];
            specialist.LastUse = used;
            var castId = specialist.Skill.CastId;
            _session.Character.Skills[1] = new CharacterSkill
            {
                SkillVNum = 1,
                Skill = new SkillDto { SkillVNum = 1, Class = 1, CastId = castId },
                LastUse = classSkillUsedSince ? used.Plus(NodaTime.Duration.FromSeconds(1)) : null
            };
            _session.Character.PendingResets[castId] = used.Plus(NodaTime.Duration.FromMinutes(1));

            await _service.UnloadSpecialistSkillsAsync(_session.Character);

            Assert.AreEqual(classSkillUsedSince, _session.Character.PendingResets.ContainsKey(castId));
        }

        [TestMethod]
        public async Task ClassSkillsSurviveTheTransformation()
        {
            _session.Character.Skills.TryAdd(200, new NosCore.GameObject.Services.BattleService.CharacterSkill
            {
                SkillVNum = 200,
                CharacterId = _session.Character.CharacterId,
                Skill = Catalog.First(s => s.SkillVNum == 200)
            });

            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 99);
            await _service.UnloadSpecialistSkillsAsync(_session.Character);

            CollectionAssert.Contains(_session.Character.Skills.Keys.ToList(), (short)200);
        }
    
        [TestMethod]
        public async Task TransformingShowsTheCardQuickBar()
        {
            WearTheCard();
            _session.Character.SetQuicklistEntry(QSetType.Set, 1, 2, 1, 900);

            await _service.LoadSpecialistSkillsAsync(_session.Character, MorphOfCard, spLevel: 99);

            PacketAssert.AreEqual(new QsetClientSubPacket { Type = QSetType.Set, OriginQuickList = 1, OriginQuickListSlot = 900 },
                QuickBarSlot(1, 2));
        }

        [TestMethod]
        public async Task RemovingTheCardShowsTheNormalQuickBarAgain()
        {
            WearTheCard();
            _session.Character.SetQuicklistEntry(QSetType.Set, 1, 2, 1, 900);
            _session.Character.TransformBack();
            _session.Character.Morph = 0;

            await _service.UnloadSpecialistSkillsAsync(_session.Character);

            PacketAssert.AreEqual(new QsetClientSubPacket { Type = QSetType.Reset },
                QuickBarSlot(1, 2));
        }

        private void WearTheCard()
        {
            _session.Character.Transform();
            _session.Character.Morph = MorphOfCard;
        }

        private QsetClientSubPacket? QuickBarSlot(int bar, int slot) =>
            _session.LastPackets.OfType<QSlotPacket>().Single(p => p.Slot == bar).Data?[slot];
    }
}
