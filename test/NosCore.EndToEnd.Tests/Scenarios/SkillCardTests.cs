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
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class SkillCardTests
    {
        private static async Task<TestClient> KnowingAsync(short x, params short[] skills)
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, x, 78);
            foreach (var skill in skills)
            {
                await Harness.TeachAsync(player, skill);
            }

            var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            return alice;
        }

        private static Task CastOnHerselfAsync(TestClient caster, short castId) =>
            caster.SendAsync(new UseSkillPacket { CastId = castId, TargetVisualType = VisualType.Player, TargetId = caster.CharacterId });

        private static Func<BfPacket, bool> Card(TestClient bearer, short card, bool on) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == bearer.CharacterId
                && packet.Buff is { } buff && buff.BuffId == card && buff.Duration > 0 == on;

        [TestMethod]
        public async Task ASkillCanTakeOffACardItsTargetBears()
        {
            await using var alice = await KnowingAsync(40, WorldData.WingsSkill, WorldData.DispelSkill);
            var winged = alice.Mark();
            await CastOnHerselfAsync(alice, WorldData.WingsSkillCastId);
            await alice.ExpectSinceAsync(winged, Card(alice, WorldData.WingsCard, true), "the wings");
            var dispelled = alice.Mark();

            await CastOnHerselfAsync(alice, WorldData.DispelSkillCastId);

            await alice.ExpectSinceAsync(dispelled, Card(alice, WorldData.WingsCard, false), "the wings taken off");
        }

        [TestMethod]
        public async Task ACardReplacesTheCardOfItsGroupItsBearerHad()
        {
            await using var alice = await KnowingAsync(42, WorldData.HasteSkill, WorldData.SprintSkill);
            var hasted = alice.Mark();
            await CastOnHerselfAsync(alice, WorldData.HasteSkillCastId);
            await alice.ExpectSinceAsync(hasted, Card(alice, WorldData.HasteCard, true), "the haste");
            var sprinted = alice.Mark();

            await CastOnHerselfAsync(alice, WorldData.SprintSkillCastId);

            await alice.ExpectSinceAsync(sprinted, Card(alice, WorldData.HasteCard, false), "the haste taken off");
            await alice.ExpectSinceAsync(sprinted, Card(alice, WorldData.SprintCard, true), "the sprint in its place");
        }

        [TestMethod]
        public async Task ACardFromAnotherGroupLeavesTheOthersOn()
        {
            await using var alice = await KnowingAsync(43, WorldData.HasteSkill, WorldData.WingsSkill);
            var hasted = alice.Mark();
            await CastOnHerselfAsync(alice, WorldData.HasteSkillCastId);
            await alice.ExpectSinceAsync(hasted, Card(alice, WorldData.HasteCard, true), "the haste");
            var winged = alice.Mark();

            await CastOnHerselfAsync(alice, WorldData.WingsSkillCastId);

            await alice.ExpectSinceAsync(winged, Card(alice, WorldData.WingsCard, true), "the wings");
            Assert.IsTrue(await alice.NoneSinceAsync(winged, Card(alice, WorldData.HasteCard, false), TimeSpan.FromSeconds(1)), "the haste stays");
        }

        [TestMethod]
        public async Task ACardFromASkillRunsOutAndItsBearerIsToldItIsLost()
        {
            await using var alice = await KnowingAsync(44, WorldData.BriefSkill);
            var cast = alice.Mark();

            await CastOnHerselfAsync(alice, WorldData.BriefSkillCastId);

            await alice.ExpectSinceAsync(cast, Card(alice, WorldData.BriefCard, true), "the card");
            await alice.ExpectSinceAsync(cast, Card(alice, WorldData.BriefCard, false), "the card running out", TimeSpan.FromSeconds(10));
            Assert.IsTrue(alice.Since<SayiPacket>(cast).Any(p => p.VisualId == alice.CharacterId && p.Type == SayColorType.WhiteTimeout
                && p.Message == Game18NConstString.LostSideEffect), "she is told the card is lost");
        }

        [TestMethod]
        public async Task ABrokenCardOpensTheSkillItNames()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 80, 81);
            await Harness.TeachAsync(player, WorldData.OfferingSkill);
            await Harness.TeachAsync(player, WorldData.OfferedSkill);
            await using var alice = await Harness.EnterAsync(player);
            var offered = new UseSkillPacket { CastId = WorldData.OfferedSkillCastId, TargetVisualType = VisualType.Monster, TargetId = WorldData.Brute };
            var early = alice.Mark();
            await alice.SendAsync(offered);
            await alice.ExpectSinceAsync<CancelPacket>(early, null, "the skill refused while nothing opens it");

            await CastOnHerselfAsync(alice, WorldData.OfferingSkillCastId);
            await alice.ExpectSinceAsync(early, Card(alice, WorldData.OfferingCard, on: true), "the card");
            await Steps.HitUntilAsync(alice, alice, WorldData.Brute, hit => hit.Damage != 0);

            PacketAssert.AreEqual(new MslotPacket { SkillCastId = WorldData.OfferedSkill, KeyId = KeyBind.CtrlA },
                await alice.ExpectSinceAsync<MslotPacket>(early, null, "the skill opened by the monster's blow"));
            await alice.SendAsync(offered);
            await alice.ExpectSinceAsync<SuPacket>(early, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.SkillVnum == WorldData.OfferedSkill, "the skill it opened");
        }
    }
}
