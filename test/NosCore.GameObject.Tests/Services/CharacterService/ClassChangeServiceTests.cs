//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.SkillService;
using NosCore.Core.Configuration;
using NosCore.GameObject.Services.FactionService;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using FactionType = NosCore.Packets.Enumerations.FactionType;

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
            World.UseReal<IFactionService, GameObject.Services.FactionService.FactionService>();
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
        }

        [TestMethod]
        public async Task SkillPointsWithheldAtCreationAreForgotten()
        {
            await new Spec("A class change starts the job levels again, so none of them is skipped any more")
                .Given(TheCharacterIsAnAdventurerWith_MaxHp, 100)
                .And(TheCharacterHas_WithheldSkillPoints, 60)
                .WhenAsync(ChangingClassTo_, CharacterClassType.Mage)
                .Then(TheWithheldSkillPointsShouldBe_, 0)
                .ExecuteAsync();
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

        [TestMethod]
        public async Task JobExperienceManaAndQuickBarAreKept()
        {
            await new Spec("A class change starts the job over but keeps its experience, the mana left and the quick bar")
                .Given(TheCharacterIsAnAdventurerWith_MaxHp, 100)
                .And(TheCharacterHas_JobExperienceAnd_Mana, 80L, 5)
                .And(TheQuickBarHolds_InSlot_, (short)16, (short)8)
                .WhenAsync(ChangingClassTo_, CharacterClassType.Mage)
                .Then(TheCharacterShouldHave_JobExperienceAnd_Mana, 80L, 5)
                .And(TheQuickBarShouldHold_InSlot_, (short)16, (short)8)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, FactionType.Angel, Game18NConstString.Angel)]
        [DataRow(1, FactionType.Demon, Game18NConstString.Demon)]
        public async Task TheNewClassJoinsAFaction(int roll, FactionType faction, Game18NConstString name)
        {
            await new Spec("A character without a faction joins one as its class changes")
                .Given(TheCharacterIsAnAdventurerWith_MaxHp, 100)
                .And(TheDrawIs_, roll)
                .WhenAsync(ChangingClassTo_, CharacterClassType.Archer)
                .Then(TheFactionShouldBe_, faction)
                .And(ThePowerOf_ShouldBeAnnounced, name)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheConfiguredSkillsAreGiven()
        {
            World.WorldConfiguration.Value.BasicSkills = new()
            {
                [nameof(CharacterClassType.Mage)] = new() { [StarterOrigin.CreateAndUpgrade] = [260, 261] }
            };
            var skills = World.Freeze<Mock<ISkillService>>();
            await ChangingClassTo_(CharacterClassType.Mage);

            skills.Verify(s => s.GrantAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<short>()), Times.Exactly(2));
            skills.Verify(s => s.GrantAsync(It.IsAny<PlayerComponentBundle>(), 260), Times.Once);
            skills.Verify(s => s.SendSkillBarAsync(It.IsAny<PlayerComponentBundle>()), Times.Once);
        }

        [TestMethod]
        public async Task AFactionAlreadyJoinedIsKept()
        {
            await new Spec("A character that has a faction keeps it as its class changes")
                .Given(TheCharacterIsAnAdventurerWith_MaxHp, 100)
                .And(TheDrawIs_, 0)
                .And(TheCharacterIsOf_, FactionType.Demon)
                .WhenAsync(ChangingClassTo_, CharacterClassType.Archer)
                .Then(TheFactionShouldBe_, FactionType.Demon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhatDoesNotFitInTheBagComesByParcel()
        {
            World.Freeze<Mock<IMailHub>>().Setup(m => m.ShowStoredMailAsync(It.IsAny<long>())).ReturnsAsync(true);
            World.UseReal<IParcelPostService, ParcelPostService>();
            World.WorldConfiguration.Value.BasicEquipments = new()
            {
                [nameof(CharacterClassType.Archer)] = new()
                {
                    [StarterOrigin.CreateAndUpgrade] = [new BasicEquipment { VNum = 1012, Amount = 10, NoscorePocketType = NoscorePocketType.Main }]
                }
            };
            World.WorldConfiguration.Value.BackpackSize = 0;

            await ChangingClassTo_(CharacterClassType.Archer);

            Assert.AreEqual(0, _session.Character.Inventory.CountItem(1012));
            Assert.AreEqual(1, (await World.MailDao.LoadAllAsync()).Count(m => m.ReceiverId == _session.Character.CharacterId));
        }

        private void TheCharacterHas_JobExperienceAnd_Mana(long experience, int mana)
        {
            _session.Character.JobLevelXp = experience;
            _session.Character.MaxMp = 100;
            _session.Character.Mp = mana;
        }

        private void TheCharacterShouldHave_JobExperienceAnd_Mana(long experience, int mana) =>
            Assert.AreEqual((1, experience, mana), (_session.Character.JobLevel, _session.Character.JobLevelXp, _session.Character.Mp));

        private void TheQuickBarHolds_InSlot_(short skill, short slot) =>
            _session.Character.QuicklistEntries = [new QuicklistEntryDto { Id = Guid.NewGuid(), QuickListIndex = 0, Slot = slot, Type = 1, IconType = 1, IconVNum = skill }];

        private void TheQuickBarShouldHold_InSlot_(short skill, short slot) =>
            Assert.AreEqual((skill, slot), (_session.Character.QuicklistEntries.Single().IconVNum, _session.Character.QuicklistEntries.Single().Slot));

        private void TheDrawIs_(int roll) => World.Freeze<Mock<IRandomProvider>>().Setup(s => s.Next(0, 2)).Returns(roll);

        private void TheCharacterIsOf_(FactionType faction) => _session.Character.SetFaction(faction);

        private void TheFactionShouldBe_(FactionType faction) => Assert.AreEqual(faction, _session.Character.Faction);

        private void ThePowerOf_ShouldBeAnnounced(Game18NConstString name) => Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>()
            .Any(p => p.Message == Game18NConstString.ObtainedPowerLatheoreEgg && p.ArgumentType == 12 && Convert.ToInt32(p.Game18NArguments.Single()) == (int)name));

        private async Task TheCharacterOwnsAPet_(short vNum)
        {
            var owned = await World.MateDao.TryInsertOrUpdateAsync(new MateDto
            {
                CharacterId = _session.Character.CharacterId, VNum = vNum, MateType = MateType.Pet, Level = 15
            }) ?? throw new AssertFailedException("The pet was not stored.");
            var mate = World.Create<GameObject.Services.MateService.MateService>().Adopt(owned, new NpcMonsterDto { NpcMonsterVNum = vNum }, [], _session.Character.Inventory);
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

        private void TheCharacterHas_WithheldSkillPoints(int points) => _session.Character.WithheldSkillPoints = points;

        private void TheWithheldSkillPointsShouldBe_(int points) => Assert.AreEqual(points, _session.Character.WithheldSkillPoints);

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
