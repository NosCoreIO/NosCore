//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Quicklist;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class JobLevelTests
    {
        private static readonly JobExperienceService JobLevels = new();

        // One kill away from the job level the taunt is sold at.
        private static readonly Action<Character> AboutToReachTheTauntsJobLevel = c =>
        {
            c.Class = CharacterClassType.Swordsman;
            c.JobLevel = WorldData.TauntSkillJobLevel - 1;
            c.JobLevelXp = JobLevels.GetJobExperience(CharacterClassType.Swordsman, WorldData.TauntSkillJobLevel - 1) - 1;
        };

        // One kill away from its second job level, without the skills that are there to learn.
        private static readonly Action<Character> AboutToLearnAsAnAdventurer = c =>
        {
            c.Class = CharacterClassType.Adventurer;
            c.JobLevel = 1;
            c.JobLevelXp = JobLevels.GetJobExperience(CharacterClassType.Adventurer, 1) - 1;
        };

        // One kill away from the last adventurer job level, old enough to change class.
        private static readonly Action<Character> AboutToReachTheClassChange = c =>
        {
            c.Class = CharacterClassType.Adventurer;
            c.Level = 18;
            c.JobLevel = 19;
            c.JobLevelXp = JobLevels.GetJobExperience(CharacterClassType.Adventurer, 19) - 1;
        };

        [TestMethod]
        public async Task AnAdventurerReachingTheLastJobLevelIsToldTheClassChangeIsOpenInsteadOfTheJobLevel()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 30, 71, AboutToReachTheClassChange);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Prey,
                "the prey on the map");
            var beforeTheKill = alice.Mark();

            await Steps.KillAsync(alice, WorldData.Prey);

            await alice.ExpectAsync<SayiPacket>(p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.Type == SayColorType.Yellow && p.Message == Game18NConstString.LevelForClassChangeReached, "the chat line");
            await alice.ExpectAsync<MsgiPacket>(p => p.Type == MessageType.Default && p.Message == Game18NConstString.LevelForClassChangeReached,
                "the class change across the screen");
            await alice.ExpectAsync<MsgiPacket>(p => p.Type == MessageType.Default && p.Message == Game18NConstString.MaxJobLevelReached,
                "the last job level across the screen");
            await alice.ExpectAsync<EffectPacket>(p => p.VisualEntityId == alice.CharacterId && p.Id == 8, "the job level effect");
            await alice.ExpectAsync<LevPacket>(p => p.JobLevel == 20, "the levels");
            Assert.IsTrue(await alice.NoneSinceAsync<MsgiPacket>(beforeTheKill, p => p.Message == Game18NConstString.JobLevelIncreased,
                TimeSpan.FromMilliseconds(200)));
        }

        [TestMethod]
        public async Task AJobLevelThatTeachesASkillSaysSoInTheChatAndAcrossTheScreenThenRedrawsTheBar()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 30, 71, AboutToLearnAsAnAdventurer);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Prey,
                "the prey on the map");

            await Steps.KillAsync(alice, WorldData.Prey);

            await alice.ExpectAsync<MsgiPacket>(p => p.Message == Game18NConstString.JobLevelIncreased, "the job level");
            await alice.ExpectAsync<SayiPacket>(p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.Type == SayColorType.Yellow && p.Message == Game18NConstString.SkillLearned, "the chat line");
            await alice.ExpectAsync<MsgiPacket>(p => p.Type == MessageType.Default && p.Message == Game18NConstString.SkillLearned,
                "the line across the screen");
            await alice.ExpectAsync<SkiPacket>(p => p.Skills?.Any(s => s?.SkillVnum == WorldData.StopBleedingSkill) == true, "the skill list with the new skill");
            await alice.ExpectAsync<QSlotPacket>(p => p.Slot == 0, "the first quick bar");
            await alice.ExpectAsync<QSlotPacket>(p => p.Slot == 1, "the second quick bar");
            await alice.ExpectAsync<LevPacket>(p => p.JobLevel == 2, "the levels");
        }

        [TestMethod]
        public async Task ASwordsmanLearnsNothingByItselfWithAJobLevel()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 30, 71, AboutToReachTheTauntsJobLevel);
            await Harness.TeachAsync(player, WorldData.SwordsmanSwing);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Prey,
                "the prey on the map");
            var beforeTheKill = alice.Mark();

            await Steps.KillAsync(alice, WorldData.Prey);

            await alice.ExpectAsync<LevPacket>(p => p.JobLevel == WorldData.TauntSkillJobLevel, "the levels");
            Assert.IsTrue(await alice.NoneSinceAsync<MsgiPacket>(beforeTheKill, p => p.Message == Game18NConstString.SkillLearned,
                TimeSpan.FromMilliseconds(200)));
        }
    }
}
