//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    [TestClass]
    public class ScriptRunRewardServiceTests
    {
        private const short StrongHit = 202;
        private const short Weapon = 1;

        private TestWorld World;
        private ClientSession Session;
        private ScriptDto Run;
        private ScriptDto LevelRun;
        private Mock<IExperienceProgressionService> Progression;
        private IScriptRunRewardService Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Run = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 171, StepType = "run", Argument1 = 5 };
            LevelRun = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 1145, StepType = "run", Argument1 = 19 };
            World.Inject(new List<SkillDto> { new() { SkillVNum = StrongHit } });
            World.Inject(new List<ScriptRunRewardDto>
            {
                new() { Id = Guid.NewGuid(), ScriptId = Run.Id, Order = 0, SkillVNum = StrongHit, Line = Game18NConstString.LearnedStrongHitSkill },
                new()
                {
                    Id = Guid.NewGuid(), ScriptId = Run.Id, Order = 1, ItemVNum = Weapon, Amount = 1, Upgrade = 1,
                    Line = Game18NConstString.ReceivedWoodenSword, Notice = Game18NConstString.ReceivedWoodenSword,
                },
                new() { Id = Guid.NewGuid(), ScriptId = LevelRun.Id, Level = 14, JobLevel = 15 },
            });
            World.UseReal<ISkillService, GameObject.Services.SkillService.SkillService>();
            Progression = World.Freeze<Mock<IExperienceProgressionService>>();
            Service = World.Create<ScriptRunRewardService>();
            Session.LastPackets.Clear();
        }

        [TestMethod]
        public async Task ARunHandsOverItsSkillsAndItemsWithTheirLines()
        {
            await new Spec("Playing a run step teaches its skill and gives its item, each with its line")
                .WhenAsync(TheRunIsPlayed)
                .Then(TheSkillShouldBeKnown)
                .And(TheItemShouldBeInTheBagWithUpgrade_, (byte)1)
                .And(TheLinesShouldBe_, new[] { Game18NConstString.LearnedStrongHitSkill, Game18NConstString.ReceivedWoodenSword })
                .And(TheNoticeShouldBe_, Game18NConstString.ReceivedWoodenSword)
                .And(TheItemShouldAppearBeforeItsLine)
                .And(TheSkillBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARunReportedTwiceGivesOnce()
        {
            await new Spec("A run step reported again hands nothing over a second time")
                .GivenAsync(TheRunIsPlayed)
                .WhenAsync(TheRunIsPlayed)
                .Then(TheBagShouldHold_Items, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARunReportedAgainAfterSigningInAgainGivesNothing()
        {
            await new Spec("A run step that paid is remembered with the character, so signing in again does not pay it twice")
                .GivenAsync(TheRunIsPlayed)
                .And(TheCharacterIsSavedAndLoadedAgain)
                .WhenAsync(TheRunIsPlayed)
                .Then(TheBagShouldHold_Items, 1)
                .ExecuteAsync();
        }

        private void TheCharacterIsSavedAndLoadedAgain()
        {
            var row = CharacterMapping.Save(Session.Character);
            Session.Character.RewardedScriptRunId = null;
            CharacterMapping.Load(row, Session.Character);
        }

        [TestMethod]
        public async Task AnInterruptedRunCanFinishAfterSigningInAgain()
        {
            ARunGivingTwoWeaponsAndALevel();
            Progression.SetupSequence(p => p.SetLevelAsync(It.IsAny<PlayerComponentBundle>(), 14))
                .ThrowsAsync(new TimeoutException()).Returns(Task.CompletedTask);

            await Assert.ThrowsExactlyAsync<TimeoutException>(TheRunIsPlayed);
            TheSkillShouldBeKnown();
            TheBagShouldHold_Items(0);
            TheCharacterIsSavedAndLoadedAgain();
            Assert.IsTrue(Service.HasUnpaidRewards(Session.Character, Run));

            await TheRunIsPlayed();
            await TheRunIsPlayed();
            Assert.IsFalse(Service.HasUnpaidRewards(Session.Character, Run));
            TheBagShouldHold_Items(2);
            TheSkillBarShouldBeSent();
        }

        [TestMethod]
        public async Task AFailedAnnouncementCannotCostAnItemOrPayItTwice()
        {
            var sender = new Mock<IPacketSender>();
            sender.Setup(s => s.SendPacketAsync(It.IsAny<SayiPacket>())).ThrowsAsync(new TimeoutException());
            Session.Character.Sender = sender.Object;

            await Assert.ThrowsExactlyAsync<TimeoutException>(TheRunIsPlayed);
            TheItemShouldBeInTheBagWithUpgrade_(1);
            TheCharacterIsSavedAndLoadedAgain();
            await TheRunIsPlayed();
            TheBagShouldHold_Items(1);
        }

        [TestMethod]
        public async Task BothItemsWaitWhenOneOfTheirSlotsWasTakenMeanwhile()
        {
            ARunGivingTwoWeaponsAndALevel();
            Progression.Setup(p => p.SetLevelAsync(It.IsAny<PlayerComponentBundle>(), 14)).Callback(() =>
            {
                Session.Character.Level = 14;
                TheBagIsFull();
                FreeOneSlot();
            }).Returns(Task.CompletedTask);

            await TheRunIsPlayed();
            Assert.IsTrue(Service.HasUnpaidRewards(Session.Character, Run));
            Assert.IsFalse(Session.Character.Inventory.Values.Any(i => i.ItemInstance.Upgrade > 0));
            TheLinesShouldBe_([Game18NConstString.NotEnoughSpace]);

            FreeOneSlot();
            await TheRunIsPlayed();
            Assert.AreEqual(2, Session.Character.Inventory.Values.Count(i => i.ItemInstance.Upgrade == 1));
            Assert.IsFalse(Service.HasUnpaidRewards(Session.Character, Run));
        }

        [TestMethod]
        public async Task APlayerAlreadyLeavingKeepsTheRunForNextTime()
        {
            Session.Character.Sender = Session;
            Assert.IsTrue(await Session.Departure.StartAsync(TimeSpan.FromSeconds(1)));

            await TheRunIsPlayed();

            Assert.IsTrue(Service.HasUnpaidRewards(Session.Character, Run));
            TheBagShouldHold_Items(0);
            Assert.IsFalse(Session.Character.Skills.ContainsKey(StrongHit));
        }

        [TestMethod]
        public async Task ARunPaidWhileTheLevelChangedIsNotPaidTwice()
        {
            ARunGivingTwoWeaponsAndALevel();
            Progression.Setup(p => p.SetLevelAsync(It.IsAny<PlayerComponentBundle>(), 14))
                .Callback(() => Session.Character.RewardedScriptRunId = Run.Id).Returns(Task.CompletedTask);

            await TheRunIsPlayed();

            TheBagShouldHold_Items(0);
        }

        private void ARunGivingTwoWeaponsAndALevel()
        {
            Session.Character.Level = 1;
            World.Inject(new List<ScriptRunRewardDto>
            {
                new() { ScriptId = Run.Id, Order = 0, SkillVNum = StrongHit },
                new() { ScriptId = Run.Id, Order = 1, ItemVNum = Weapon, Amount = 1, Upgrade = 1 },
                new() { ScriptId = Run.Id, Order = 2, Level = 14 },
                new() { ScriptId = Run.Id, Order = 3, ItemVNum = Weapon, Amount = 1, Upgrade = 1 },
            });
            Service = World.Create<ScriptRunRewardService>();
        }

        private void FreeOneSlot() =>
            Session.Character.Inventory.DeleteById(Session.Character.Inventory.Values.First().ItemInstanceId);

        [TestMethod]
        public async Task TheStoryWaitsForAFullBagUntilTheRunCanBePaid()
        {
            World.Inject(new List<ScriptDto> { Run, LevelRun });
            World.Inject(Service);
            var teleports = World.Freeze<Mock<IStoryTeleportService>>();
            var story = World.Create<StoryScriptService>();
            var played = new ScriptClientPacket { Type = QuestActionType.Achieve, FirstArgument = Run.Argument1 };
            var closed = new ScriptClientPacket { Type = QuestActionType.Dialog, FirstArgument = Run.ScriptId, SecondArgument = Run.ScriptStepId };
            var character = Session.Character;
            character.Script = Run;
            TheBagIsFull();

            await story.RunScriptAsync(character, played);
            await story.RunScriptAsync(character, closed);
            Assert.AreEqual(Run.Id, character.CurrentScriptId);
            teleports.Verify(t => t.ReportAsync(character, Run), Times.Never);
            Assert.IsFalse(Session.Character.Skills.ContainsKey(StrongHit));
            TheLinesShouldBe_([Game18NConstString.NotEnoughSpace]);

            foreach (var item in Session.Character.Inventory.Values.ToList())
            {
                Session.Character.Inventory.DeleteById(item.ItemInstanceId);
            }

            await story.ResumeAsync(character);
            await story.RunScriptAsync(character, played);
            await story.RunScriptAsync(character, closed);
            Assert.AreEqual(LevelRun.Id, character.CurrentScriptId);
            teleports.Verify(t => t.ReportAsync(character, Run), Times.Once);
            TheSkillShouldBeKnown();
            TheBagShouldHold_Items(1);
        }

        private void TheBagIsFull()
        {
            while (World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(
                World.Create<IItemGenerationService>().Create(Weapon, 1), Session.Character.CharacterId)) is { Count: > 0 })
            {
            }
        }

        [TestMethod]
        public async Task AStepWithoutRewardsGivesNothing()
        {
            await new Spec("A run step that gives nothing sends nothing")
                .WhenAsync(AnotherRunIsPlayed)
                .Then(NothingShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(13, 14, 1, 1, DisplayName = "Below both levels")]
        [DataRow(14, 14, 0, 1, DisplayName = "Only the job level is lower")]
        [DataRow(20, 20, 0, 0, DisplayName = "Past both levels")]
        public async Task ARunRaisesOnlyTheLevelsThatAreLower(int level, int jobLevel, int levelRaises, int jobRaises)
        {
            Session.Character.Level = (byte)level;
            Session.Character.JobLevel = (byte)jobLevel;

            await Service.GiveAsync(Session.Character, LevelRun);

            Progression.Verify(p => p.SetLevelAsync(It.IsAny<PlayerComponentBundle>(), 14), Times.Exactly(levelRaises));
            Progression.Verify(p => p.SetJobLevelAsync(It.IsAny<PlayerComponentBundle>(), 15), Times.Exactly(jobRaises));
        }

        [TestMethod]
        public async Task ARetryTeachesTheSkillWhenTheJobLevelAnnouncementFailed()
        {
            World.Inject(new List<SkillDto> { new() { SkillVNum = 204, IsAdventurerSkill = true, LevelMinimum = 15 } });
            Service = World.Create<ScriptRunRewardService>();
            Session.Character.JobLevel = 14;
            Progression.Setup(p => p.SetJobLevelAsync(It.IsAny<PlayerComponentBundle>(), 15))
                .Callback(() => Session.Character.JobLevel = 15).ThrowsAsync(new TimeoutException());

            await Assert.ThrowsExactlyAsync<TimeoutException>(() => Service.GiveAsync(Session.Character, LevelRun));
            TheCharacterIsSavedAndLoadedAgain();
            Assert.IsTrue(Service.HasUnpaidRewards(Session.Character, LevelRun));
            Assert.IsFalse(Session.Character.Skills.ContainsKey(204));

            await Service.GiveAsync(Session.Character, LevelRun);

            Assert.IsTrue(Session.Character.Skills.ContainsKey(204));
            Assert.IsFalse(Service.HasUnpaidRewards(Session.Character, LevelRun));
            Progression.Verify(p => p.SetJobLevelAsync(It.IsAny<PlayerComponentBundle>(), 15), Times.Once);
        }

        [TestMethod]
        public async Task ARunDoesNotRaiseTheJobLevelOfAClass()
        {
            Session.Character.Class = CharacterClassType.Mage;
            Session.Character.Level = 13;
            Session.Character.JobLevel = 1;

            await Service.GiveAsync(Session.Character, LevelRun);

            Progression.Verify(p => p.SetLevelAsync(It.IsAny<PlayerComponentBundle>(), 14), Times.Once);
            Progression.Verify(p => p.SetJobLevelAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<byte>()), Times.Never);
        }

        private Task TheRunIsPlayed() => Service.GiveAsync(Session.Character, Run);

        private Task AnotherRunIsPlayed() => Service.GiveAsync(Session.Character,
            new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 172, StepType = "run", Argument1 = 6 });

        private void TheSkillShouldBeKnown() => Assert.IsTrue(Session.Character.Skills.ContainsKey(StrongHit));

        private void TheItemShouldBeInTheBagWithUpgrade_(byte upgrade)
        {
            var item = Session.Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == Weapon);
            Assert.AreEqual(upgrade, item.ItemInstance.Upgrade);
        }

        private void TheBagShouldHold_Items(int count) =>
            Assert.AreEqual(count, Session.Character.Inventory.Values.Count(i => i.ItemInstance.ItemVNum == Weapon));

        private void TheLinesShouldBe_(Game18NConstString[] lines) =>
            CollectionAssert.AreEqual(lines, Session.LastPackets.OfType<SayiPacket>().Select(p => p.Message).ToList());

        private void TheItemShouldAppearBeforeItsLine() =>
            CollectionAssert.AreEqual(new[] { typeof(SayiPacket), typeof(IvnPacket), typeof(SayiPacket), typeof(MsgiPacket) },
                Session.LastPackets.Where(p => p is SayiPacket or IvnPacket or MsgiPacket).Select(p => p?.GetType()).ToList());

        private void TheNoticeShouldBe_(Game18NConstString notice) =>
            Assert.AreEqual(notice, Session.LastPackets.OfType<MsgiPacket>().Single().Message);

        private void TheSkillBarShouldBeSent() => Assert.AreEqual(1, Session.LastPackets.OfType<SkiPacket>().Count());

        private void NothingShouldBeSent() => Assert.AreEqual(0, Session.LastPackets.Count);
    }
}
