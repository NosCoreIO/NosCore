//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class CombatTests
    {
        // The second channel, so that moving its clock forward leaves the other scenarios alone.
        private const int OwnClock = 1;
        private static readonly TimeSpan StreakForgotten = TimeSpan.FromSeconds(4);

        private static async Task<SuPacket> HitAsync(TestClient attacker, TestClient watcher, int monster) =>
            (await Steps.HitUntilAsync(attacker, watcher, monster, hit => hit.SkillVnum == 200 && hit.Damage != 0)).Hit;

        [TestMethod]
        public async Task AHitTakesHpFromAMonsterAndEveryoneSeesIt()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 60, 61);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 62, 62);

            var hit = await HitAsync(alice, bob, WorldData.SturdyMonster);

            Assert.IsTrue(hit.TargetIsAlive, "the monster is still alive");
            Assert.IsTrue(hit.Damage > 0, "the hit does damage");
        }

        [TestMethod]
        public async Task ADeadMonsterIsNotShownToSomeoneEnteringTheMap()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 45, 46);
            Assert.IsTrue(alice.Received.OfType<InPacket>().Any(Shows(WorldData.SlowMonster)), "alive, it is shown");

            var hit = await HitAsync(alice, alice, WorldData.SlowMonster);
            Assert.IsFalse(hit.TargetIsAlive, "the monster is dead");

            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 47, 47);

            Assert.IsFalse(bob.Received.OfType<InPacket>().Any(p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.SlowMonster),
                "a monster waiting to respawn is not on the map for a newcomer");
            Assert.IsTrue(bob.Received.OfType<InPacket>().Any(Shows(WorldData.SturdyMonster)), "the living ones are");
        }

        [TestMethod]
        public async Task AMainWeaponCardMarksWhatAMainWeaponHitLandsOn()
        {
            var alice = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 61, 60);
            await Harness.GiveBuffAsync(alice, WorldData.WeaponCard, 600);
            await using var client = Harness.Client(alice);
            await client.EnterWorldAsync(0);
            var before = client.Mark();

            await HitAsync(client, client, WorldData.SturdyMonster);

            await client.ExpectSinceAsync<BfPacket>(before, Marks(WorldData.MainWeaponMark), "the main weapon's mark on the monster");
            Assert.IsTrue(await client.NoneSinceAsync<BfPacket>(before, Marks(WorldData.SecondaryWeaponMark), TimeSpan.FromSeconds(1)),
                "a hit with the main weapon does not roll the secondary weapon's card");
        }

        private static Func<BfPacket, bool> Marks(short card) => packet =>
            packet.VisualType == VisualType.Monster && packet.VisualId == WorldData.SturdyMonster && packet.Buff is { } buff && buff.BuffId == card;

        private static Func<InPacket, bool> Shows(int monster) => packet =>
            packet.VisualType == VisualType.Monster && packet.VisualId == monster && packet.VNum == (monster == WorldData.SlowMonster ? "4" : monster == WorldData.SturdyMonster ? "3" : "2");

        [TestMethod]
        public async Task ALearnedUpgradeAddsItsCardToTheSkillItUpgrades()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 60, 61);
            await Harness.TeachAsync(player, WorldData.WeakeningUpgrade);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            var (_, cast) = await Steps.HitUntilAsync(alice, alice, WorldData.SturdyMonster, hit => hit.SkillVnum == 200 && hit.Damage != 0);

            await alice.ExpectSinceAsync<BfPacket>(cast,
                p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.SturdyMonster && p.Buff is { } buff
                    && buff.BuffId == WorldData.WeakeningCard && buff.Duration > 0, "the upgrade's card on the monster");
        }

        [TestMethod]
        public async Task ASkillWithoutItsUpgradeCausesNoCardOfIt()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 60, 61);

            var (_, cast) = await Steps.HitUntilAsync(alice, alice, WorldData.SturdyMonster, hit => hit.SkillVnum == 200 && hit.Damage != 0);

            Assert.IsTrue(await alice.NoneSinceAsync<BfPacket>(cast, p => p.Buff?.BuffId == WorldData.WeakeningCard, TimeSpan.FromSeconds(1)),
                "no card from an upgrade she has not learned");
        }

        [TestMethod]
        public async Task KillingAMonsterGivesExperience()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 31);
            var before = alice.Mark();

            var hit = await HitAsync(alice, alice, WorldData.WeakMonster);

            Assert.IsFalse(hit.TargetIsAlive, "the monster is dead");
            var level = await alice.ExpectSinceAsync<LevPacket>(before, null, "the experience");
            Assert.IsTrue(level.LevelXp > 0, "experience was gained");
        }

        [TestMethod]
        public async Task AMonsterTenLevelsLowerGivesFullExperienceFromAct6On()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Skytrail, 40, 41, c => c.Level = WorldData.SkytrailPreyLevel + 10);

            var kill = await Steps.KillAsync(alice, WorldData.SkytrailPrey);

            var level = await alice.ExpectSinceAsync<LevPacket>(kill.Cast, null, "the experience");
            Assert.AreEqual(WorldData.SkytrailPreyXp, level.LevelXp);
        }

        [TestMethod]
        public async Task TheLastBlowEarnsTheExperienceCutWhenAnotherSideLandedTheFirst()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 20, 51);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 21, 50);
            var first = await Steps.HitUntilAsync(alice, alice, WorldData.ContestedMonster, hit => hit.Damage != 0);
            Assert.IsTrue(first.Hit.TargetIsAlive, "the first blow left the monster standing");
            var aliceFought = alice.Mark();

            var kill = await Steps.KillAsync(bob, WorldData.ContestedMonster);

            await bob.ExpectSinceAsync<SayiPacket>(kill.Cast, p => p.VisualId == bob.CharacterId
                && p.Message == Game18NConstString.NotFirstAttaquantExperienceReduced, "the cut told to Bob");
            await bob.ExpectSinceAsync<LevPacket>(kill.Cast, null, "Bob's experience for the kill");
            Assert.IsTrue(await alice.NoneSinceAsync<LevPacket>(aliceFought, _ => true, TimeSpan.FromSeconds(1)),
                "Alice earned experience for a kill Bob finished");
        }

        private static async Task<SuPacket> ComboBlowAsync(TestClient attacker)
        {
            var cast = attacker.Mark();
            await attacker.SendAsync(new UseSkillPacket
            {
                CastId = WorldData.ComboSkillCastId, TargetVisualType = VisualType.Monster, TargetId = WorldData.SturdyMonster
            });
            var hit = await attacker.ExpectSinceAsync<SuPacket>(cast,
                p => p.VisualId == attacker.CharacterId && p.SkillVnum == WorldData.ComboSkill && p.TargetId == WorldData.SturdyMonster, "the blow");
            await attacker.ExpectSinceAsync<SkillResetPacket>(cast, p => p.CastId == WorldData.ComboSkillCastId, "the skill ready again");
            return hit;
        }

        [TestMethod]
        public async Task TheSecondAndThirdBlowOfAStreakHitHarderAndTheStreakThenStartsOver()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 59, 60);
            await Harness.TeachAsync(player, WorldData.ComboSkill);
            await Harness.GiveAsync(player, new WearableInstance
            {
                ItemVNum = WorldData.Blade, Amount = 1, DamageMinimum = 2000, DamageMaximum = 2000, HitRate = 30000
            }, NoscorePocketType.Wear, (short)EquipmentType.MainWeapon);
            await using var alice = await Harness.EnterAsync(player, OwnClock);

            // A miss ends the streak and a critical blow hides what it adds, so she starts over until neither happens.
            List<SuPacket> blows;
            var tries = 0;
            do
            {
                Assert.IsTrue(tries++ < 10, "no streak of plain blows in ten tries");
                await Harness.Stack.AdvanceClockAsync(OwnClock, StreakForgotten);
                blows = [];
                while (blows.Count < 4)
                {
                    blows.Add(await ComboBlowAsync(alice));
                }
            }
            while (blows.Any(b => b.HitMode != SuPacketHitMode.SuccessAttack));

            CollectionAssert.AreEqual(new long?[]
            {
                WorldData.ComboFirstAnimation, WorldData.ComboSecondAnimation, WorldData.ComboThirdAnimation, WorldData.ComboFirstAnimation
            }, blows.Select(b => b.AttackAnimation).ToArray(), "each blow of the streak has its own animation");
            var damage = blows.Select(b => (int)b.Damage).ToArray();
            Assert.IsTrue(damage[0] < damage[1] && damage[1] < damage[2] && damage[3] < damage[1],
                $"each blow of the streak hits harder and the fourth starts over: {string.Join(", ", damage)}");

            await Harness.Stack.AdvanceClockAsync(OwnClock, StreakForgotten);
            Assert.AreEqual<long?>(WorldData.ComboFirstAnimation, (await ComboBlowAsync(alice)).AttackAnimation, "a pause ends the streak");
        }
    }
}
