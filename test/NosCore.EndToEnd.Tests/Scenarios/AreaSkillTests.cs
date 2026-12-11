//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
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

        private const short ListerX = 70;
        private const short ListerY = 70;

        private static async Task<TestClient> ListerAsync()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, ListerX, ListerY, c => c.Mp = 1000);
            await Harness.TeachAsync(player, WorldData.ListSkill);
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

        private static MultiTargetListPacket Listing(params int[] monsters) => new()
        {
            TargetsAmount = (byte)monsters.Length,
            Targets = new List<MultiTargetListSubPacket>(Array.ConvertAll(monsters,
                m => new MultiTargetListSubPacket { VisualType = VisualType.Monster, VisualId = m })),
        };

        private static UseSkillPacket ListSkillOn(int monster) =>
            new() { CastId = WorldData.ListSkillCastId, TargetVisualType = VisualType.Monster, TargetId = monster };

        private static Func<SuPacket, bool> ListSkillHit(TestClient caster, int monster) => p =>
            p.VisualType == VisualType.Player && p.VisualId == caster.CharacterId && p.TargetVisualType == VisualType.Monster
            && p.TargetId == monster && p.SkillVnum == WorldData.ListSkill;

        [TestMethod]
        public async Task ASkillAlsoStrikesTheTargetsListedForIt()
        {
            await using var alice = await ListerAsync();
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, ListerX, ListerY + 1);
            var cast = bob.Mark();

            await alice.SendAsync(Listing(WorldData.Brute));
            await alice.SendAsync(ListSkillOn(WorldData.SturdyMonster));

            await bob.ExpectSinceAsync(cast, ListSkillHit(alice, WorldData.SturdyMonster), "the target struck");
            await bob.ExpectSinceAsync(cast, ListSkillHit(alice, WorldData.Brute), "the listed monster struck");
        }

        [TestMethod]
        public async Task WithoutAListOnlyTheTargetIsStruck()
        {
            await using var alice = await ListerAsync();
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, ListerX, ListerY + 1);
            var cast = bob.Mark();

            await alice.SendAsync(ListSkillOn(WorldData.SturdyMonster));

            await bob.ExpectSinceAsync(cast, ListSkillHit(alice, WorldData.SturdyMonster), "the target struck");
            Assert.IsTrue(await bob.NoneSinceAsync(cast, ListSkillHit(alice, WorldData.Brute), TimeSpan.FromSeconds(1)),
                "nothing else is struck");
        }

        [TestMethod]
        public async Task AListedMonsterOutOfReachIsNotStruck()
        {
            await using var alice = await ListerAsync();
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, ListerX, ListerY + 1);
            var cast = bob.Mark();

            await alice.SendAsync(Listing(WorldData.WeakMonster));
            await alice.SendAsync(ListSkillOn(WorldData.SturdyMonster));

            await bob.ExpectSinceAsync(cast, ListSkillHit(alice, WorldData.SturdyMonster), "the target struck");
            Assert.IsTrue(await bob.NoneSinceAsync(cast, ListSkillHit(alice, WorldData.WeakMonster), TimeSpan.FromSeconds(1)),
                "the far monster is left alone");
        }
    }
}
