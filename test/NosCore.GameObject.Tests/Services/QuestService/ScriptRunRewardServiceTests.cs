//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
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
        private IScriptRunRewardService Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Run = new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 171, StepType = "run", Argument1 = 5 };
            World.Inject(new List<SkillDto> { new() { SkillVNum = StrongHit } });
            World.Inject(new List<ScriptRunRewardDto>
            {
                new() { Id = Guid.NewGuid(), ScriptId = Run.Id, Order = 0, SkillVNum = StrongHit, Line = Game18NConstString.LearnedStrongHitSkill },
                new()
                {
                    Id = Guid.NewGuid(), ScriptId = Run.Id, Order = 1, ItemVNum = Weapon, Amount = 1, Upgrade = 1,
                    Line = Game18NConstString.ReceivedWoodenSword, Notice = Game18NConstString.ReceivedWoodenSword,
                },
            });
            World.UseReal<ISkillService, GameObject.Services.SkillService.SkillService>();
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
        public async Task AStepWithoutRewardsGivesNothing()
        {
            await new Spec("A run step that gives nothing sends nothing")
                .WhenAsync(AnotherRunIsPlayed)
                .Then(NothingShouldBeSent)
                .ExecuteAsync();
        }

        private Task TheRunIsPlayed() => Service.GiveAsync(Session.Character, Run);

        private Task AnotherRunIsPlayed() => Service.GiveAsync(Session.Character,
            new ScriptDto { Id = Guid.NewGuid(), ScriptId = 1, ScriptStepId = 172, StepType = "run", Argument1 = 6 });

        private void TheSkillShouldBeKnown() => Assert.IsTrue(Session.Character.Skills.ContainsKey(StrongHit));

        private void TheItemShouldBeInTheBagWithUpgrade_(byte upgrade)
        {
            var item = Session.Character.InventoryService.Values.Single(i => i.ItemInstance.ItemVNum == Weapon);
            Assert.AreEqual(upgrade, item.ItemInstance.Upgrade);
        }

        private void TheBagShouldHold_Items(int count) =>
            Assert.AreEqual(count, Session.Character.InventoryService.Values.Count(i => i.ItemInstance.ItemVNum == Weapon));

        private void TheLinesShouldBe_(Game18NConstString[] lines) =>
            CollectionAssert.AreEqual(lines, Session.LastPackets.OfType<SayiPacket>().Select(p => p.Message).ToList());

        private void TheNoticeShouldBe_(Game18NConstString notice) =>
            Assert.AreEqual(notice, Session.LastPackets.OfType<MsgiPacket>().Single().Message);

        private void TheSkillBarShouldBeSent() => Assert.AreEqual(1, Session.LastPackets.OfType<SkiPacket>().Count());

        private void NothingShouldBeSent() => Assert.AreEqual(0, Session.LastPackets.Count);
    }
}
