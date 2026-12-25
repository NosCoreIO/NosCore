//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.StaticEntities;
using NosCore.Database.Entities;
using NosCore.Parser.Parsers;
using NosCore.Tests.Shared;
using NosCore.Data.Dto;
using NosCore.Packets.Enumerations;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class ScriptParserTests
    {
        private TestWorld World;
        private readonly TempFolder _folder = new();
        private IDao<ScriptDto, Guid> _scripts;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _scripts = World.Create<Dao<Script, ScriptDto, Guid>>();
            World.Inject(_scripts);
        }

        [TestCleanup]
        public void Cleanup() => _folder.Dispose();

        private async Task ImportAsync(string tutorial)
        {
            await File.WriteAllTextAsync(Path.Combine(_folder, "tutorial.dat"), tutorial);
            await World.Create<ScriptParser>().InsertScriptsAsync(_folder);
        }

        [TestMethod]
        public async Task ASecondImportUpdatesEachStepInPlace()
        {
            await ImportAsync("script 1\r\n10\ttalk 9000\r\n25\tquest 1997\r\n");
            var ids = _scripts.LoadAll().ToDictionary(s => s.ScriptStepId, s => s.Id);

            await ImportAsync("script 1\r\n10\ttalk 9001\r\n25\tquest 1997\r\n");

            var stored = _scripts.LoadAll().ToList();
            Assert.AreEqual(2, stored.Count);
            Assert.AreEqual(ids[10], stored.Single(s => s.ScriptStepId == 10).Id);
            Assert.AreEqual((short)9001, stored.Single(s => s.ScriptStepId == 10).Argument1);
        }

        [TestMethod]
        public async Task ARunStepWithAKnownDestinationIsStoredWithIt()
        {
            await ImportAsync("script 1\r\n474\trun 200\r\n480\trun 12\r\n500\trun 9\r\n510\ttalk 200\r\n");

            var stored = _scripts.LoadAll().ToDictionary(s => s.ScriptStepId);
            Assert.AreEqual(((short?)1, (short?)81, (short?)33), (stored[474].TeleportMapId, stored[474].TeleportX, stored[474].TeleportY));
            Assert.AreEqual(((short?)20001, (short?)5, (short?)8), (stored[480].TeleportMapId, stored[480].TeleportX, stored[480].TeleportY));
            Assert.IsNull(stored[500].TeleportMapId);
            Assert.IsNull(stored[510].TeleportMapId);
        }
    
        [TestMethod]
        public async Task AStepWithoutAnArgumentIsStored()
        {
            await ImportAsync("script 4\r\n75\ttarget 97 50 2\r\n80\tq_complete 1613\r\n85\ttargetoff\r\nend\r\n");

            var stored = _scripts.LoadAll().ToDictionary(s => s.ScriptStepId);
            Assert.AreEqual(3, stored.Count);
            Assert.AreEqual("targetoff", stored[85].StepType);
            Assert.IsNull(stored[85].Argument1);
            Assert.IsNull(stored[85].StringArgument);
        }

        [TestMethod]
        public async Task ARunStepThatHandsOverSkillsStoresThemInOrderOnce()
        {
            var skills = World.Create<Dao<Skill, SkillDto, short>>();
            await skills.TryInsertOrUpdateAsync(new[] { new SkillDto { SkillVNum = 202, NameI18NKey = "zts202e" }, new SkillDto { SkillVNum = 203, NameI18NKey = "zts203e" } }).OrThrowAsync();
            var rewards = World.Create<Dao<ScriptRunReward, ScriptRunRewardDto, Guid>>();
            World.Inject<IDao<SkillDto, short>>(skills);
            World.Inject<IDao<ScriptRunRewardDto, Guid>>(rewards);

            await ImportAsync("script 1\r\n171\trun 5\r\n172\trun 4\r\n");
            var ids = rewards.LoadAll().Select(r => r.Id).OrderBy(id => id).ToList();
            await ImportAsync("script 1\r\n171\trun 5\r\n172\trun 4\r\n");

            var run = _scripts.LoadAll().Single(s => s.ScriptStepId == 171).Id;
            var stored = rewards.LoadAll().OrderBy(r => r.Order).ToList();
            CollectionAssert.AreEqual(new short?[] { 202, 203 }, stored.Select(r => r.SkillVNum).ToList());
            Assert.IsTrue(stored.All(r => r.ScriptId == run));
            Assert.AreEqual(Game18NConstString.LearnedStrongHitSkill, stored[0].Line);
            CollectionAssert.AreEqual(ids, stored.Select(r => r.Id).OrderBy(id => id).ToList());
        }

        [TestMethod]
        public async Task ARunStepThatRaisesLevelsStoresThem()
        {
            var rewards = World.Create<Dao<ScriptRunReward, ScriptRunRewardDto, Guid>>();
            World.Inject<IDao<ScriptRunRewardDto, Guid>>(rewards);

            await ImportAsync("script 1\r\n703\trun 15\r\n1145\trun 19\r\n1950\trun 24\r\n");

            var steps = _scripts.LoadAll().ToDictionary(s => s.ScriptStepId, s => s.Id);
            var stored = rewards.LoadAll().ToDictionary(r => r.ScriptId, r => (r.Level, r.JobLevel));
            Assert.AreEqual(((byte?)10, (byte?)null), stored[steps[703]]);
            Assert.AreEqual(((byte?)14, (byte?)15), stored[steps[1145]]);
            Assert.AreEqual(((byte?)null, (byte?)19), stored[steps[1950]]);
        }
    }
}
