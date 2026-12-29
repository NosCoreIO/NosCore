//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class FightTests
    {
        private const int MostHp = 221;
        private const int MostMp = 60;
        private const int RangedSkill = 1;
        private const byte LevelThatLosesDignity = 11;
        private const int RangedSkillRange = 7;

        private static Func<SuPacket, bool> HitBy(TestClient attacker, int monster) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == attacker.CharacterId
                && packet.TargetVisualType == VisualType.Monster && packet.TargetId == monster;

        private static Func<SuPacket, bool> HitOn(TestClient victim, int monster) =>
            packet => packet.VisualType == VisualType.Monster && packet.VisualId == monster
                && packet.TargetVisualType == VisualType.Player && packet.TargetId == victim.CharacterId;

        private static UseSkillPacket Cast(long castId, int monster) =>
            new() { CastId = castId, TargetVisualType = VisualType.Monster, TargetId = monster };

        private static Func<DlgiPacket, bool> AskedHowToRevive =>
            packet => packet.YesPacket is RevivalPacket { Type: RevivalType.InPlace } && packet.NoPacket is RevivalPacket { Type: RevivalType.AtSavePoint };

        private static CancelPacket CastCancelled(long castId) => new() { Type = CancelPacketType.CancelCast, TargetId = castId };

        private static CancelPacket AutoAttackStopped(long castId) => new() { Type = CancelPacketType.CancelAutoAttack, TargetId = castId };

        private static Func<CMapPacket, bool> InTown => packet => packet is { Type: 0, Id: WorldData.Town, IsEntering: true };

        // A hit may miss, and a monster that was missed does not mind: she hits until one lands.
        private static async Task<int> ProvokeAsync(TestClient attacker)
        {
            var provoked = attacker.Mark();
            await Steps.HitUntilAsync(attacker, attacker, WorldData.Biter, hit => hit.Damage != 0);
            return provoked;
        }

        // With little HP left, hitting the biter is a sure way to die.
        private static async Task<int> DieAsync(TestClient victim)
        {
            var provoked = await ProvokeAsync(victim);
            await victim.ExpectSinceAsync<SuPacket>(provoked, p => HitOn(victim, WorldData.Biter)(p) && !p.TargetIsAlive, "the blow that kills",
                TimeSpan.FromSeconds(20));
            await victim.ExpectSinceAsync(provoked, AskedHowToRevive, "the question how to revive");
            return provoked;
        }

        [TestMethod]
        public async Task AMonsterThatIsHitHitsBackAndTakesHp()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 80, 21);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 82, 22);
            Assert.IsTrue(await alice.NoneSinceAsync(0, HitOn(alice, WorldData.Biter), TimeSpan.FromSeconds(1)), "left alone, it leaves her alone");

            var hit = await ProvokeAsync(alice);

            var blow = await bob.ExpectAsync<SuPacket>(p => HitOn(alice, WorldData.Biter)(p) && p.Damage != 0, "the biter hitting back",
                TimeSpan.FromSeconds(20));
            var damage = (int)blow.Damage;
            Assert.IsTrue(blow.TargetIsAlive, "she is still alive");
            Assert.AreEqual((MostHp - damage) / (MostHp / 100), blow.HpPercentage, "the part of her HP she has left");
            var stat = await alice.ExpectSinceAsync<StatPacket>(hit, p => p.Hp < MostHp, "her HP after the blow");
            Assert.AreEqual(MostHp - damage, stat.Hp);
        }

        [TestMethod]
        public async Task ACharacterWhoseHpRunsOutDiesAndIsAskedHowToRevive()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 80, 21, c => c.Hp = 1);

            var died = await DieAsync(alice);

            await alice.ExpectSinceAsync<StatPacket>(died, p => p is { Hp: 0, Mp: > 0 }, "no HP left and her MP kept");
            var question = alice.Since<DlgiPacket>(died).First();
            Assert.IsTrue(AskedHowToRevive(question), "revive here or at the save point");
            Assert.AreEqual(Game18NConstString.ContinueHereFree, question.Question);
        }

        [TestMethod]
        public async Task TheBlowThatKillsSaysSoAndIsFollowedByNoWordOfHerDeath()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 80, 21, c => c.Hp = 1);

            var died = await DieAsync(alice);

            Assert.IsFalse(alice.Since<DiePacket>(died).Any(p => p.VisualId == alice.CharacterId));
        }

        [TestMethod]
        public async Task TheQuestionHowToReviveWaitsWhileTheBodyLies()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 80, 21, c => (c.Level, c.Hp) = (LevelThatLosesDignity, 1));
            var provoked = await ProvokeAsync(alice);

            await alice.ExpectSinceAsync<SuPacket>(provoked, p => HitOn(alice, WorldData.Biter)(p) && !p.TargetIsAlive, "the blow that kills",
                TimeSpan.FromSeconds(20));

            Assert.IsTrue(await alice.NoneSinceAsync(provoked, AskedHowToRevive, TimeSpan.FromSeconds(1.5)), "not asked at once");
            await alice.ExpectSinceAsync(provoked, AskedHowToRevive, "the question how to revive");
            Assert.AreEqual(1, alice.Since<FdPacket>(provoked).Count(), "the dignity bar is sent once");
        }

        [TestMethod]
        public async Task TheDeadNeitherWalkNorFightNorDrinkPotions()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 80, 21, c => c.Hp = 1);
            await Harness.GiveAsync(player, WorldData.Potion, 2, pocket: NoscorePocketType.Main);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 82, 22);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await DieAsync(alice);
            var dead = alice.Mark();
            var watched = bob.Mark();

            await alice.WalkAsync(80, 22);
            await alice.SendAsync(Cast(0, WorldData.Biter));
            await alice.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
            });

            Assert.IsTrue(await bob.NoneSinceAsync<IPacket>(watched, p => p is MovePacket { VisualType: VisualType.Player } step
                && step.VisualEntityId == alice.CharacterId || p is SuPacket hit && HitBy(alice, WorldData.Biter)(hit), TimeSpan.FromSeconds(2)),
                "she neither walks nor hits");
            Assert.IsFalse(alice.Since(dead).Any(p => p is IvnPacket or StatPacket { Hp: > 0 }), "no potion is drunk");
        }

        [TestMethod]
        public async Task RevivingOnTheSpotGivesBackAllHpAndIsSeenByBystanders()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 80, 21, c => c.Hp = 1);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 82, 22);
            await DieAsync(alice);
            var revived = alice.Mark();
            var watched = bob.Mark();

            await alice.SendAsync(new RevivalPacket { Type = RevivalType.InPlace });

            await bob.ExpectSinceAsync<RevivePacket>(watched, p => p is { VisualType: VisualType.Player, Data: 0 } && p.VisualId == alice.CharacterId,
                "her revival");
            await bob.ExpectSinceAsync<TpPacket>(watched, p => p is { VisualType: VisualType.Player, X: 80, Y: 21, Unknown: 0 }
                && p.VisualId == alice.CharacterId, "her standing where she fell");
            var stat = await alice.ExpectSinceAsync<StatPacket>(revived, p => p.Hp > 0, "her HP after reviving");
            Assert.AreEqual((MostHp, MostMp), (stat.Hp, stat.Mp));

            await alice.WalkAsync(80, 22);
            await bob.ExpectSinceAsync<MovePacket>(watched, p => p is { VisualType: VisualType.Player, MapX: 80, MapY: 22 }
                && p.VisualEntityId == alice.CharacterId, "her walking again");
        }

        [TestMethod]
        public async Task RevivingAtTheSavePointBringsTheCharacterBackToTown()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 80, 21, c => c.Hp = 1);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 82, 22);
            await using (var alice = Harness.Client(player))
            {
                await alice.EnterWorldAsync(player.Slot);
                await DieAsync(alice);
                var revived = alice.Mark();
                var watched = bob.Mark();

                await alice.SendAsync(new RevivalPacket { Type = RevivalType.AtSavePoint });

                await alice.ExpectSinceAsync(revived, InTown, "the town she revives in");
                var stat = await alice.ExpectSinceAsync<StatPacket>(revived, p => p.Hp > 0, "her HP after reviving");
                Assert.AreEqual((1, 1), (stat.Hp, stat.Mp));
                await bob.ExpectSinceAsync<OutPacket>(watched, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId,
                    "her leaving the meadow");
            }

            await using var back = await Harness.ComeBackAsync(player);
            var stored = await Harness.StoredAsync(player.CharacterId);
            Assert.AreEqual(WorldData.Town, stored.MapId, "she is stored in town");
            Assert.IsTrue(stored.Hp > 0, "and alive");
        }

        [TestMethod]
        public async Task ACharacterWhoLeavesTheWorldDeadIsStoredDead()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 80, 21, c => c.Hp = 1);
            await using (var alice = Harness.Client(player))
            {
                await alice.EnterWorldAsync(player.Slot);
                await DieAsync(alice);
            }

            var waited = Stopwatch.StartNew();
            while ((await Harness.StoredAsync(player.CharacterId)).Hp != 0 && waited.Elapsed < TimeSpan.FromSeconds(15))
            {
                await Task.Delay(250);
            }

            Assert.AreEqual(0, (await Harness.StoredAsync(player.CharacterId)).Hp, "leaving does not bring her back to life");
        }

        // The harness cannot bring such a character in the usual way: that waits for the map it was stored on.
        [TestMethod]
        public async Task ACharacterStoredDeadComesBackAtItsSavePointBarelyAlive()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 82, 30, c => c.Hp = 0);
            await using var alice = Harness.Client(player);
            await alice.ConnectAsync();
            var entered = alice.Mark();
            await alice.SendAsync(new SelectPacket { Slot = player.Slot });
            await alice.ExpectAsync<OkPacket>();

            await alice.SendAsync(new GameStartPacket());
            await alice.SendAsync(new LbsPacket { Type = 0 });

            await alice.ExpectSinceAsync(entered, InTown, "the town she comes back in");
            var bars = await alice.ExpectSinceAsync<StatPacket>(entered, null, "her bars on entering");
            Assert.AreEqual((1, 1), (bars.Hp, bars.Mp), "one point of each");
            Assert.IsFalse(alice.Since<DlgiPacket>(entered).Any(AskedHowToRevive), "nobody asks her how to revive");
        }

        [TestMethod]
        public async Task TheLivingCannotReviveThemselvesBackToFullHp()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 82, 24, c => c.Hp = 100);
            var asked = alice.Mark();

            await alice.SendAsync(new RevivalPacket { Type = RevivalType.InPlace });
            await alice.SendAsync(new RevivalPacket { Type = RevivalType.AtSavePoint });

            Assert.IsTrue(await alice.NoneSinceAsync<IPacket>(asked, p => p is StatPacket { Hp: > 100 } or RevivePacket or CMapPacket,
                TimeSpan.FromSeconds(1)), "nothing is restored and she stays where she is");
        }

        [TestMethod]
        public async Task ARangedSkillReachesAMonsterWithinItsRangeOnly()
        {
            await using var near = await Harness.EnterAsync("Alice", WorldData.Meadow, 60, (short)(60 + RangedSkillRange));
            await using var far = await Harness.EnterAsync("Bob", WorldData.Meadow, 60, (short)(60 + RangedSkillRange + 5));
            var refused = far.Mark();
            var watched = near.Mark();

            await far.SendAsync(Cast(RangedSkill, WorldData.SturdyMonster));

            PacketAssert.AreEqual(AutoAttackStopped(RangedSkill), await far.ExpectSinceAsync<CancelPacket>(refused, description: "the refusal"));
            Assert.IsTrue(await near.NoneSinceAsync(watched, HitBy(far, WorldData.SturdyMonster), TimeSpan.FromSeconds(1)), "no hit from out of range");

            await near.SendAsync(Cast(RangedSkill, WorldData.SturdyMonster));

            var hit = await far.ExpectAsync(HitBy(near, WorldData.SturdyMonster), "the hit from within range");
            Assert.AreEqual(201, hit.SkillVnum, "the ranged skill");
        }

        [TestMethod]
        public async Task AMeleeSkillDoesNotReachAMonsterStandingApart()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 60, 64);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 62, 62);
            var refused = alice.Mark();
            var watched = bob.Mark();

            await alice.SendAsync(Cast(0, WorldData.SturdyMonster));

            PacketAssert.AreEqual(AutoAttackStopped(0), await alice.ExpectSinceAsync<CancelPacket>(refused, description: "the refusal"));
            Assert.IsTrue(await bob.NoneSinceAsync(watched, HitBy(alice, WorldData.SturdyMonster), TimeSpan.FromSeconds(1)), "no hit from four cells away");
        }

        [TestMethod]
        public async Task ASkillCostsItsMpAndIsRefusedUntilItHasCooledDown()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 60, 61);
            await Harness.TeachAsync(player, WorldData.SlowSkill);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 62, 62);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var cast = alice.Mark();

            await alice.SendAsync(Cast(WorldData.SlowSkillCastId, WorldData.SturdyMonster));

            var hit = await bob.ExpectAsync(HitBy(alice, WorldData.SturdyMonster), "the hit");
            Assert.AreEqual(WorldData.SlowSkill, hit.SkillVnum);
            Assert.AreEqual(MostMp - WorldData.SlowSkillMp, (await alice.ExpectSinceAsync<StatPacket>(cast, p => p.Mp < MostMp, "the MP it cost")).Mp);
            var again = alice.Mark();
            var watched = bob.Mark();

            await alice.SendAsync(Cast(WorldData.SlowSkillCastId, WorldData.SturdyMonster));

            PacketAssert.AreEqual(CastCancelled(WorldData.SlowSkillCastId), await alice.ExpectSinceAsync<CancelPacket>(again, description: "the refusal"));
            Assert.IsTrue(await bob.NoneSinceAsync(watched, HitBy(alice, WorldData.SturdyMonster), TimeSpan.FromSeconds(1)), "no second hit");
            Assert.IsFalse(alice.Since<StatPacket>(again).Any(p => p.Mp < MostMp - WorldData.SlowSkillMp), "and no MP spent on it");
        }

        [TestMethod]
        public async Task ASkillIsRefusedToSomeoneWithoutTheMpForIt()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 60, 61, c => c.Mp = WorldData.SlowSkillMp - 1);
            await Harness.TeachAsync(player, WorldData.SlowSkill);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 62, 62);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var refused = alice.Mark();
            var watched = bob.Mark();

            await alice.SendAsync(Cast(WorldData.SlowSkillCastId, WorldData.SturdyMonster));

            var cancel = await alice.ExpectSinceAsync<CancelPacket>(refused, description: "the refusal");
            PacketAssert.AreEqual(CastCancelled(WorldData.SlowSkill), cancel);
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = alice.CharacterId,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.NotEnoughMpForSpell,
            }, await alice.ExpectSinceAsync<SayiPacket>(refused, description: "the reason"));
            Assert.IsTrue(await bob.NoneSinceAsync(watched, HitBy(alice, WorldData.SturdyMonster), TimeSpan.FromSeconds(1)), "no hit");
        }

        [TestMethod]
        public async Task ASkillThatNeedsAnItemUsesOneUpEachCast()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 60, 61, c => c.Class = CharacterClassType.Swordsman);
            await Harness.GiveAsync(player, WorldData.Bandage, 2);
            await Harness.TeachAsync(player, WorldData.BandageSkill);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 62, 62);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var cast = alice.Mark();

            await alice.SendAsync(Cast(WorldData.BandageSkillCastId, WorldData.SturdyMonster));

            var hit = await bob.ExpectAsync(HitBy(alice, WorldData.SturdyMonster), "the hit");
            Assert.AreEqual(WorldData.BandageSkill, hit.SkillVnum);
            await alice.ExpectSinceAsync(cast, Bandages(1), "one bandage left in the bag");
        }

        [TestMethod]
        public async Task ASkillThatNeedsAnItemIsRefusedWithoutIt()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 60, 61, c => c.Class = CharacterClassType.Swordsman);
            await Harness.TeachAsync(player, WorldData.BandageSkill);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 62, 62);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var refused = alice.Mark();
            var watched = bob.Mark();

            await alice.SendAsync(Cast(WorldData.BandageSkillCastId, WorldData.SturdyMonster));

            var message = await alice.ExpectSinceAsync<SayiPacket>(refused, p => p.Message == Game18NConstString.MissingItemForSkill, "the missing item");
            Assert.AreEqual((byte)2, message.ArgumentType);
            Assert.AreEqual<object>((long)WorldData.Bandage, message.Game18NArguments[0], "naming the bandage");
            PacketAssert.AreEqual(CastCancelled(WorldData.BandageSkill), await alice.ExpectSinceAsync<CancelPacket>(refused, description: "the refusal"));
            Assert.IsTrue(await bob.NoneSinceAsync(watched, HitBy(alice, WorldData.SturdyMonster), TimeSpan.FromSeconds(1)), "no hit");
        }

        [TestMethod]
        public async Task AnAttackOnAnNpcIsRefusedAndStopsTheAutoAttack()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Town, 84, 119);
            var refused = alice.Mark();

            await alice.SendAsync(new UseSkillPacket { CastId = 0, TargetVisualType = VisualType.Npc, TargetId = WorldData.Shopkeeper });

            PacketAssert.AreEqual(AutoAttackStopped(0), await alice.ExpectSinceAsync<CancelPacket>(refused, description: "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync<SuPacket>(refused, hit => hit.TargetVisualType == VisualType.Npc, TimeSpan.FromSeconds(1)), "no hit on the NPC");
        }

        private static Func<IvnPacket, bool> Bandages(short amount) =>
            packet => packet.Type == PocketType.Etc
                && packet.IvnSubPackets?.Any(item => item.VNum == WorldData.Bandage && item.RareAmount == amount) == true;

        [TestMethod]
        public async Task ATauntTurnsAMonsterFromWhoeverItWasFightingOntoTheCaster()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 80, 79, c =>
            {
                c.Class = CharacterClassType.Swordsman;
                c.JobLevel = WorldData.TauntSkillJobLevel;
            });
            await Harness.TeachAsync(player, WorldData.TauntSkill);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 80, 81);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var provoked = bob.Mark();
            await Steps.HitUntilAsync(bob, bob, WorldData.Brute, hit => hit.Damage != 0);
            await bob.ExpectSinceAsync<SuPacket>(provoked, HitOn(bob, WorldData.Brute), "the brute fighting Bob", TimeSpan.FromSeconds(20));
            var taunted = alice.Mark();

            await alice.SendAsync(Cast(WorldData.TauntSkillCastId, WorldData.Brute));

            var taunt = await alice.ExpectSinceAsync<SuPacket>(taunted, HitBy(alice, WorldData.Brute), "the taunt");
            Assert.AreEqual(WorldData.TauntSkill, taunt.SkillVnum);
            await alice.ExpectSinceAsync<SuPacket>(taunted, HitOn(alice, WorldData.Brute), "the brute turning on Alice",
                TimeSpan.FromSeconds(20));
            var turned = bob.Mark();
            Assert.IsTrue(await bob.NoneSinceAsync(turned, HitOn(bob, WorldData.Brute), TimeSpan.FromSeconds(3)), "and leaving Bob alone");
        }

        [TestMethod]
        public async Task AMonsterThatCannotReachItsTargetTurnsOnWhoeverStrikesItFromBeside()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 80, 74);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 81, 80);
            for (var shot = 0; shot < 10 && !alice.Since<SuPacket>(0).Any(p => HitBy(alice, WorldData.Brute)(p) && p.Damage > 0); shot++)
            {
                await alice.SendAsync(Cast(1, WorldData.Brute));
                await Task.Delay(1500);
            }

            var struck = bob.Mark();
            for (var second = 0; second < 60 && !bob.Since<SuPacket>(struck).Any(HitOn(bob, WorldData.Brute)); second++)
            {
                await bob.SendAsync(Cast(0, WorldData.Brute));
                await Task.Delay(1000);
            }

            Assert.IsTrue(bob.Since<SuPacket>(struck).Any(HitOn(bob, WorldData.Brute)), "the brute striking Bob");
        }

        [TestMethod]
        public async Task AChargeSlidesItsCasterUpToWhatItStrikes()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 60, 66, c => c.Class = CharacterClassType.Swordsman);
            await Harness.TeachAsync(player, WorldData.RushSkill);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 62, 66);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            var watched = bob.Mark();
            await alice.SendAsync(Cast(WorldData.RushSkillCastId, WorldData.SturdyMonster));
            await bob.ExpectSinceAsync<SuPacket>(watched, HitBy(alice, WorldData.SturdyMonster), "the charge");

            var slide = await bob.ExpectSinceAsync<GuriForcedMovePacket>(watched, p => p.VisualId == alice.CharacterId, "Alice sliding");
            PacketAssert.AreEqual(new GuriForcedMovePacket
            {
                VisualType = VisualType.Player,
                VisualId = alice.CharacterId,
                X = 60,
                Y = 61,
                Unknown6 = 2,
                Unknown8 = 13,
                IsPlayer = true,
            }, slide);
            Assert.IsTrue(await bob.NoneSinceAsync<TpPacket>(watched, p => p.VisualId == alice.CharacterId, TimeSpan.FromSeconds(1)),
                "no snap to the cell");
        }

        [TestMethod]
        public async Task APushMovesAnOrdinaryMonsterButNotOneThatCannotBeMoved()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 50, 90);
            await Harness.TeachAsync(player, WorldData.ShoveSkill);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            var anchoredHit = await ShoveUntilItLandsAsync(alice, WorldData.Anchored);
            Assert.IsTrue(await alice.NoneSinceAsync<GuriForcedMovePacket>(anchoredHit, p => p.VisualId == WorldData.Anchored, TimeSpan.FromSeconds(1)),
                "the anchored monster stays where it is");

            var pushableHit = await ShoveUntilItLandsAsync(alice, WorldData.Pushable);
            var slide = await alice.ExpectSinceAsync<GuriForcedMovePacket>(pushableHit, p => p.VisualId == WorldData.Pushable, "the pushable monster sliding");
            Assert.AreEqual(VisualType.Monster, slide.VisualType);
        }

        // Returns the mark taken before the cast whose hit did damage.
        private static async Task<int> ShoveUntilItLandsAsync(TestClient attacker, int monster)
        {
            var tried = Stopwatch.StartNew();
            while (true)
            {
                var cast = attacker.Mark();
                await attacker.SendAsync(Cast(WorldData.ShoveSkillCastId, monster));
                var hit = await attacker.ExpectSinceAsync<SuPacket>(cast, HitBy(attacker, monster), "the shove");
                if (hit.Damage != 0)
                {
                    return cast;
                }

                Assert.IsTrue(tried.Elapsed < TimeSpan.FromSeconds(30), "no shove landed in thirty seconds");
                await attacker.ExpectSinceAsync<SkillResetPacket>(cast, p => p.CastId == WorldData.ShoveSkillCastId, "the skill ready again");
            }
        }

        [TestMethod]
        public async Task AnotherPlayerCannotBeHitOnAnOrdinaryMap()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 84, 40);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 84, 41);
            var struck = bob.Mark();

            await alice.SendAsync(new UseSkillPacket { CastId = 0, TargetVisualType = VisualType.Player, TargetId = bob.CharacterId });

            Assert.IsTrue(await bob.NoneSinceAsync<IPacket>(struck, p => p is SuPacket { VisualType: VisualType.Player, TargetVisualType: VisualType.Player } hit
                && hit.VisualId == alice.CharacterId && hit.TargetId == bob.CharacterId || p is StatPacket { Hp: < MostHp }, TimeSpan.FromSeconds(2)),
                "Bob is not hit");
        }

        [TestMethod]
        public async Task AMonsterStillHittingItsTargetKeepsItWithoutNoticingItAgain()
        {
            const int ownClock = 1;
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 70, 51, c => c.Level = 90);
            await using var alice = Harness.Client(player, channel: ownClock);
            await alice.EnterWorldAsync(player.Slot);
            Func<EffectPacket, bool> noticed = p => p.EffectType == VisualType.Monster && p.VisualEntityId == WorldData.Pester && p.Id == 5000;
            await alice.ExpectSinceAsync(0, noticed, "the pester noticing Alice");
            await alice.ExpectSinceAsync<SuPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Pester
                && p.TargetId == alice.CharacterId, "the pester hitting her");

            for (var second = 0; second < 30; second++)
            {
                await Harness.Stack.AdvanceClockAsync(ownClock, TimeSpan.FromSeconds(1));
                await Task.Delay(TimeSpan.FromMilliseconds(250));
            }

            Assert.AreEqual(1, alice.Received.OfType<EffectPacket>().Count(noticed), "the pester noticed her once");
        }

        [TestMethod]
        public async Task AMonsterNoticesAPlayerBehindAPillarButOnlyStrikesInTheOpen()
        {
            const int ownClock = 1;
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 8, 34, channel: ownClock);
            var casting = WindingUp(WorldData.PillarCaster, alice);
            var hitting = BlowOf(WorldData.PillarCaster, alice);

            await alice.ExpectSinceAsync<EffectPacket>(0, p => p.EffectType == VisualType.Monster
                && p.VisualEntityId == WorldData.PillarCaster && p.Id == 5000, "the caster noticing Alice behind the pillar");
            await AssertSafeAsync(0, MostHp);

            var exposed = alice.Mark();
            await alice.WalkAsync(8, 35);
            await alice.ExpectSinceAsync(exposed, casting, "the caster winding up in the open");
            await Harness.Stack.AdvanceClockAsync(ownClock, TimeSpan.FromSeconds(2));
            var hit = await alice.ExpectSinceAsync(exposed, hitting, "the caster hitting Alice");
            Assert.AreEqual(WorldData.CasterSkill, hit.SkillVnum);
            var stat = await alice.ExpectSinceAsync<StatPacket>(exposed, p => p.Hp < MostHp, "her HP after the hit");
            Assert.AreEqual(MostHp - (int)hit.Damage, stat.Hp);

            var back = alice.Mark();
            await alice.WalkAsync(8, 34);
            await alice.HandledAsync();
            // Let both the basic attack and the skill come off cooldown.
            await Harness.Stack.AdvanceClockAsync(ownClock, TimeSpan.FromSeconds(21));
            await AssertSafeAsync(back, stat.Hp);

            async Task AssertSafeAsync(int since, int hp) =>
                Assert.IsTrue(await alice.NoneSinceAsync<IPacket>(since, p => p is CtPacket cast && casting(cast)
                    || p is SuPacket blow && hitting(blow) || p is StatPacket bars && bars.Hp < hp, TimeSpan.FromSeconds(1)),
                    "no cast, hit or HP loss behind the pillar");
        }

        [TestMethod]
        public async Task AMonstersSkillLandsOnceItsWindUpIsOver()
        {
            const int ownClock = 1;
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 6, 8, c => c.Level = 90);
            await using var alice = Harness.Client(player, channel: ownClock);
            await alice.EnterWorldAsync(player.Slot);
            await alice.ExpectSinceAsync<CtPacket>(0, WindingUp(WorldData.Caster, alice), "the caster winding up its skill");
            var woundUp = alice.Mark();

            await AdvanceAsync(ownClock, TimeSpan.FromSeconds(3));

            await alice.ExpectSinceAsync<SuPacket>(woundUp, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Caster
                && p.SkillVnum == WorldData.CasterSkill && p.TargetId == alice.CharacterId, "the skill landing on her");
        }

        [TestMethod]
        public async Task AMonsterKilledDuringItsWindUpLandsNothing()
        {
            const int ownClock = 1;
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 6, 22, c => c.Level = 90);
            await using var alice = Harness.Client(player, channel: ownClock);
            await alice.EnterWorldAsync(player.Slot);
            await alice.ExpectSinceAsync<CtPacket>(0, WindingUp(WorldData.SecondCaster, alice), "the caster winding up its skill");

            var kill = Steps.KillAsync(alice, WorldData.SecondCaster);
            while (!kill.IsCompleted)
            {
                await Harness.Stack.AdvanceClockAsync(ownClock, TimeSpan.FromMilliseconds(100));
                await Task.Delay(TimeSpan.FromMilliseconds(100));
            }

            await kill;
            var fell = alice.Mark();
            await AdvanceAsync(ownClock, TimeSpan.FromSeconds(3));

            Assert.IsTrue(await alice.NoneSinceAsync<SuPacket>(fell, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.SecondCaster
                && p.SkillVnum == WorldData.CasterSkill, TimeSpan.FromSeconds(1)), "the fallen caster's skill never lands");
        }

        [TestMethod]
        public async Task AMonsterCallsItsHelpersFromACellApartAndStrikesNobodyWithTheCall()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, WorldData.CallerX, WorldData.CallerY + 5, c => c.Level = 90);
            await using var alice = await Harness.EnterAsync(player);

            await alice.ExpectSinceAsync<InPacket>(0, _ => alice.Since<InPacket>(0)
                .Where(p => p.VisualType == VisualType.Monster && p.VNum == WorldData.HelperVNum.ToString())
                .DistinctBy(p => p.VisualId).Count() == WorldData.HelpersCalled, "the helpers");

            Assert.IsTrue(await alice.NoneSinceAsync<SuPacket>(0, p => p.TargetVisualType == VisualType.Player
                && p.TargetId == alice.CharacterId, TimeSpan.FromSeconds(1)), "the call strikes nobody");
        }

        [TestMethod]
        public async Task AnNpcThatStandsAtItsPlaceGoesBackThereAfterAFight()
        {
            // The monster appears two cells left of the game master and one above.
            var master = await Harness.AddPlayerAsync("Gm", WorldData.Meadow, WorldData.GuardX + 7, WorldData.GuardY + 1,
                authority: AuthorityType.GameMaster);
            await using var gm = await Harness.EnterAsync(master);
            var spawning = gm.Mark();

            await gm.SendAsync(new SpawnMonsterPacket { VNum = WorldData.PreyVNum, Count = 1 });

            var prey = await gm.ExpectSinceAsync<InPacket>(spawning, p => p.VisualType == VisualType.Monster
                && p.VNum == WorldData.PreyVNum.ToString(), "the monster near the guard");
            await gm.ExpectSinceAsync<SuPacket>(spawning, p => p.VisualType == VisualType.Npc && p.VisualId == WorldData.Guard
                && p.TargetId == prey.VisualId && !p.TargetIsAlive, "the guard felling it");
            Assert.IsTrue(gm.Since<MovePacket>(spawning).Any(p => p.VisualType == VisualType.Npc && p.VisualEntityId == WorldData.Guard),
                "the guard left its place for it");
            await gm.ExpectSinceAsync<MovePacket>(spawning, p => p.VisualType == VisualType.Npc && p.VisualEntityId == WorldData.Guard
                && p is { MapX: WorldData.GuardX, MapY: WorldData.GuardY }, "the guard back at its place");
        }

        [TestMethod]
        public async Task AMonsterWhoseReachIsCutStrikesOnlyFromCloser()
        {
            await using var alice = await HobbleAsync(WorldData.Archer, WorldData.ArcherX - WorldData.ArcherRange, WorldData.ArcherY);
            var hobbled = alice.Mark();
            Assert.IsTrue(await alice.NoneSinceAsync(hobbled, BlowOf(WorldData.Archer, alice), TimeSpan.FromSeconds(1.5)),
                "she stands past the reach it has left");
            var closer = alice.Mark();

            await Steps.WalkToAsync(alice, WorldData.ArcherX - WorldData.ArcherRange, WorldData.ArcherY,
                WorldData.ArcherX - WorldData.ArcherRange + WorldData.HobbleCells, WorldData.ArcherY);

            await alice.ExpectSinceAsync(closer, BlowOf(WorldData.Archer, alice), "its blow once she is within it");
        }

        [TestMethod]
        public async Task AMonsterPaysMoreMpForItsSkillUnderACardThatMakesSkillsDearer()
        {
            await using var alice = await HobbleAsync(WorldData.SecondArcher, WorldData.ArcherX - 2, 92);
            await alice.ExpectSinceAsync<SuPacket>(0, p => BlowOf(WorldData.SecondArcher, alice)(p) && p.SkillVnum == WorldData.ArcherSkill,
                "its skill");
            var asked = alice.Mark();

            await alice.SendAsync(new NcifPacket { Type = VisualType.Monster, TargetId = WorldData.SecondArcher });

            var state = await alice.ExpectSinceAsync<StPacket>(asked, p => p.VisualId == WorldData.SecondArcher, "its state");
            Assert.AreEqual(WorldData.ArcherMp - 2 * WorldData.ArcherSkillMp, state.CurrentMp);
        }

        private static async Task<TestClient> HobbleAsync(int monster, short x, short y)
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, x, y);
            await Harness.TeachAsync(player, WorldData.HobbleSkill);
            var alice = await Harness.EnterAsync(player);
            await alice.SendAsync(new UseSkillPacket { CastId = WorldData.HobbleSkillCastId, TargetVisualType = VisualType.Monster, TargetId = monster });
            await alice.ExpectAsync<BfPacket>(p => p.VisualType == VisualType.Monster && p.VisualId == monster
                && p.Buff?.BuffId == WorldData.HobbleCard, "the card on the monster");
            return alice;
        }

        private static Func<SuPacket, bool> BlowOf(int monster, TestClient target) => p => p.VisualType == VisualType.Monster
            && p.VisualId == monster && p.TargetVisualType == VisualType.Player && p.TargetId == target.CharacterId;

        private static Func<CtPacket, bool> WindingUp(long caster, TestClient target) => p => p.VisualType == VisualType.Monster
            && p.VisualId == caster && p.SkillId == WorldData.CasterSkill && p.TargetId == target.CharacterId;

        // A wind-up waits on the channel's clock from the moment it starts, which may come after one move.
        private async Task AdvanceAsync(int channel, TimeSpan by)
        {
            for (var moved = TimeSpan.Zero; moved < by; moved += TimeSpan.FromMilliseconds(500))
            {
                await Harness.Stack.AdvanceClockAsync(channel, TimeSpan.FromMilliseconds(500));
                await Task.Delay(TimeSpan.FromMilliseconds(150));
            }
        }

        [TestMethod]
        public async Task AHealingSkillHealsTheFriendItIsAimedAt()
        {
            const int wounded = 100;
            var healer = await Harness.AddPlayerAsync("Alice");
            await Harness.TeachAsync(healer, WorldData.HealingSkill);
            var friend = await Harness.AddPlayerAsync("Bob", x: 82, configure: c => c.Hp = wounded);
            await Harness.GiveBuffAsync(friend, WorldData.NoRestCard, 600);
            await using var alice = await Harness.EnterAsync(healer);
            await using var bob = await Harness.EnterAsync(friend);
            var healed = bob.Mark();

            await alice.SendAsync(new UseSkillPacket
            {
                CastId = WorldData.HealingSkillCastId, TargetVisualType = VisualType.Player, TargetId = bob.CharacterId
            });

            Assert.AreEqual(wounded + WorldData.HealingSkillHp,
                (await bob.ExpectSinceAsync<StatPacket>(healed, p => p.Hp != wounded, "Bob's HP after the healing")).Hp);
        }

        // The client counts a cooldown from its own press, so the next one reaches the server a little early.
        [TestMethod]
        public async Task ASkillPressedJustBeforeItsCooldownEndsIsCast()
        {
            const int attempts = 5;
            for (var attempt = 0; attempt < attempts; attempt++)
            {
                if (await CastsBeforeTheCooldownEndsAsync())
                {
                    return;
                }
            }

            Assert.Fail("No second cast could be shown to start before the cooldown ended.");
        }

        // The channel's clock keeps running, so on a slow machine the second press can come after the cooldown: false then.
        private static async Task<bool> CastsBeforeTheCooldownEndsAsync()
        {
            const int ownClock = 1;
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 60, 61);
            await Harness.TeachAsync(player, WorldData.SlowSkill);
            await using var alice = await Harness.EnterAsync(player, ownClock);
            var cast = alice.Mark();
            var sincePress = Stopwatch.StartNew();
            await alice.SendAsync(Cast(WorldData.SlowSkillCastId, WorldData.SturdyMonster));
            await alice.ExpectSinceAsync(cast, HitBy(alice, WorldData.SturdyMonster), "the first cast");
            await alice.ExpectSinceAsync<StatPacket>(cast, p => p.Mp < MostMp, "the MP it cost");
            var early = alice.Mark();

            var jump = WorldData.SlowSkillCooldown - TimeSpan.FromMilliseconds(300);
            await Harness.Stack.AdvanceClockAsync(ownClock, jump);
            await alice.SendAsync(Cast(WorldData.SlowSkillCastId, WorldData.SturdyMonster));
            await alice.ExpectSinceAsync<CtPacket>(early, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId, "the second cast");

            return sincePress.Elapsed + jump < WorldData.SlowSkillCastTime + WorldData.SlowSkillCooldown;
        }

        [TestMethod]
        public async Task AMonsterForgetsATargetThatGotAwayWhileSomeoneElseKeepsHittingIt()
        {
            const int ownClock = 1;
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 80, 81, channel: ownClock);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 80, 79, channel: ownClock);
            var provoked = alice.Mark();
            await Steps.HitUntilAsync(alice, alice, WorldData.Brute, hit => hit.Damage != 0);
            await alice.ExpectSinceAsync(provoked, HitOn(alice, WorldData.Brute), "the brute hitting her back", TimeSpan.FromSeconds(20));
            await Steps.WalkToAsync(alice, 80, 81, 80, 97);

            var alone = bob.Mark();
            for (var blow = 0; blow < 3; blow++)
            {
                var (_, cast) = await Steps.HitUntilAsync(bob, bob, WorldData.Brute, hit => hit.Damage != 0);
                await bob.ExpectSinceAsync<SkillResetPacket>(cast, p => p.CastId == 0, "the skill ready again");
                await Harness.Stack.AdvanceClockAsync(ownClock, TimeSpan.FromSeconds(10));
            }

            await Steps.HitUntilAsync(bob, bob, WorldData.Brute, hit => hit.Damage != 0);
            await bob.ExpectSinceAsync(alone, HitOn(bob, WorldData.Brute), "the brute turning on who still hits it", TimeSpan.FromSeconds(10));
        }
    }
}
