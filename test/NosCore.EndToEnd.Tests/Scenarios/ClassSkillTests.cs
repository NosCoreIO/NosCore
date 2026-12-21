//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class ClassSkillTests
    {
        private static UseSkillPacket OnHerself(TestClient caster, long castId) =>
            new() { CastId = castId, TargetVisualType = VisualType.Player, TargetId = caster.CharacterId };

        private static Func<BfPacket, bool> Bearing(TestClient bearer, short card) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == bearer.CharacterId
                && packet.Buff is { Duration: > 0 } buff && buff.BuffId == card;

        [TestMethod]
        public async Task AClassBarLeadsWithTheBasicAttackItsSkillDataNames()
        {
            var player = await Harness.AddPlayerAsync("Alice", configure: c => c.Class = CharacterClassType.Swordsman);
            await Harness.TeachAsync(player, WorldData.SwordsmanSwing);
            await using var alice = Harness.Client(player);

            await alice.EnterWorldAsync(player.Slot);

            var bar = await alice.ExpectSinceAsync<SkiPacket>(0, null, "the skill bar");
            Assert.AreEqual(WorldData.SwordsmanSwing, bar.PrimarySkillVnum, "the swordsman's own basic attack leads the bar");
        }

        [TestMethod]
        public async Task ASkillThatNeedsABuffIsCalledOffWithoutIt()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 60, 61);
            await Harness.TeachAsync(player, WorldData.HeatedSkill);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var cast = alice.Mark();

            await alice.SendAsync(OnHerself(alice, WorldData.HeatedSkillCastId));

            await alice.ExpectSinceAsync<CancelPacket>(cast, p => p.TargetId == WorldData.HeatedSkillCastId, "the cast called off");
            Assert.IsTrue(await alice.NoneSinceAsync(cast, Bearing(alice, WorldData.BriefCard), TimeSpan.FromSeconds(1)),
                "the skill does nothing");
        }

        [TestMethod]
        public async Task ASkillThatNeedsABuffCastsUnderACardOfItsGroup()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 60, 61);
            await Harness.TeachAsync(player, WorldData.HasteSkill);
            await Harness.TeachAsync(player, WorldData.HeatedSkill);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var hasted = alice.Mark();
            await alice.SendAsync(OnHerself(alice, WorldData.HasteSkillCastId));
            await alice.ExpectSinceAsync(hasted, Bearing(alice, WorldData.HasteCard), "the haste");
            var cast = alice.Mark();

            await alice.SendAsync(OnHerself(alice, WorldData.HeatedSkillCastId));

            await alice.ExpectSinceAsync(cast, Bearing(alice, WorldData.BriefCard), "the skill's own buff");
        }

        [TestMethod]
        public async Task AClassChangeKeepsTheTrainingCourses()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Town, WorldData.BrokerX, (short)(WorldData.BrokerY + 1), c =>
            {
                c.Level = 15;
                c.JobLevel = 20;
            });
            await Harness.TeachAsync(player, WorldData.TrainingCourse);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Broker });
            await alice.ExpectAsync<NpcReqPacket>(p => p.TargetId == WorldData.Broker, "the broker's dialog");
            var changed = alice.Mark();

            await alice.SendAsync(new NrunPacket
            {
                Runner = NrunRunnerType.ChangeClass, Type = (short)CharacterClassType.Swordsman, VisualType = VisualType.Npc, VisualId = WorldData.Broker
            });

            await alice.ExpectSinceAsync<MsgiPacket>(changed, p => p.Message == Game18NConstString.ClassChanged, "the class changed");
            var bar = await alice.ExpectSinceAsync<SkiPacket>(changed, null, "the new skill bar");
            Assert.IsTrue(bar.Skills?.Any(s => s?.SkillVnum == WorldData.TrainingCourse) == true, "the training course is still known");
        }
    }
}
