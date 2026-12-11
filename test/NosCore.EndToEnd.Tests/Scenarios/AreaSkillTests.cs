//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class AreaSkillTests
    {
        private const short MonsterX = 60;
        private const short MonsterY = 60;

        private static async Task<TestClient> CasterAsync(string name, short x)
        {
            var player = await Harness.AddPlayerAsync(name, WorldData.Meadow, x, MonsterY, c => c.Mp = 1000);
            await Harness.TeachAsync(player, WorldData.GroundSkill);
            var client = Harness.Client(player);
            try
            {
                await client.EnterWorldAsync(player.Slot);
                return client;
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }

        [TestMethod]
        public async Task ASkillAimedAtTheGroundHitsWhatStandsThere()
        {
            await using var alice = await CasterAsync("Alice", MonsterX - 2);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, MonsterX - 3, MonsterY);
            var cast = bob.Mark();

            await alice.SendAsync(new UseAoeSkillPacket { CastId = WorldData.GroundSkillCastId, MapX = MonsterX, MapY = MonsterY });

            var shown = await bob.ExpectSinceAsync<BsPacket>(cast, p => p.VisualId == alice.CharacterId, "the skill landing on the ground");
            Assert.AreEqual((MonsterX, MonsterY, WorldData.GroundSkill), (shown.MapX, shown.MapY, shown.SkillVnum));
            await bob.ExpectSinceAsync<SuPacket>(cast, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.TargetVisualType == VisualType.Monster && p.TargetId == WorldData.SturdyMonster, "the monster hit");
        }

        [TestMethod]
        public async Task ASkillAimedOutOfReachIsCancelled()
        {
            await using var alice = await CasterAsync("Alice", MonsterX - 2);
            var cast = alice.Mark();

            await alice.SendAsync(new UseAoeSkillPacket
            {
                CastId = WorldData.GroundSkillCastId, MapX = (short)(MonsterX - 2 + WorldData.GroundSkillReach + 5), MapY = MonsterY
            });

            await alice.ExpectSinceAsync<CancelPacket>(cast, p => p.TargetId == WorldData.GroundSkillCastId, "the cast cancelled");
            Assert.IsTrue(await alice.NoneSinceAsync<BsPacket>(cast, null, TimeSpan.FromSeconds(1)), "nothing lands");
        }
    }
}
