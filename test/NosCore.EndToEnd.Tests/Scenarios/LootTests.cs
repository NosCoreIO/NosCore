//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Tests.Shared;
using NosCore.Packets;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class LootTests
    {
        private static Func<IvnPacket, bool> InTheBag(short vnum, int amount) =>
            packet => packet.Type == PocketType.Etc
                && packet.IvnSubPackets?.Single() is { Slot: 0 } item && item.VNum == vnum && item.RareAmount == amount;

        private static Func<InPacket, bool> PreyOnTheMap =>
            packet => packet.VisualType == VisualType.Monster && packet.VNum == WorldData.PreyVNum.ToString(CultureInfo.InvariantCulture)
                && packet.VisualId == WorldData.Prey;

        // Kills the prey once it is on the map, however many hits that takes, and returns what it left with a mark
        // taken as it fell, from which its respawn can be awaited. The skill is only spent once the hit has gone
        // out, so the drop can arrive before the pick-up lock starts; its reset shows it has.
        private static async Task<(DropPacket Drop, int Fell)> KillPreyAsync(TestClient killer, int since)
        {
            await killer.ExpectSinceAsync(since, PreyOnTheMap, "the prey on the map");
            var (_, cast) = await Steps.KillAsync(killer, WorldData.Prey);
            var drop = await killer.ExpectSinceAsync<DropPacket>(cast, p => p.VNum == WorldData.Pebble, "what it left");
            var fell = killer.Mark();
            await killer.ExpectSinceAsync<SkillResetPacket>(cast, p => p.CastId == 0, "the skill spent and ready again");
            return (drop, fell);
        }

        // Nothing can be picked up within a second of a skill.
        private static Task WaitOutTheSkillLockAsync() => Harness.Stack.AdvanceClockAsync(0, TimeSpan.FromSeconds(1));

        private static GetPacket PickUp(TestClient picker, DropPacket drop) =>
            new() { PickerType = VisualType.Player, PickerId = picker.CharacterId, VisualId = drop.VisualId, IsDelayed = 0 };

        private static Func<ServerGetPacket, bool> PickedUpBy(TestClient picker) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == picker.CharacterId;

        private static Func<SayiPacket, bool> Refused(TestClient picker, Game18NConstString why = Game18NConstString.UnableToPickUp) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == picker.CharacterId
                && packet.Message == why;

        private static bool IsAnnounced(IPacket packet) => packet is MsgiPacket { Message: Game18NConstString.ShareAsGroupChanged };

        private static bool IsRefused(IPacket packet) => packet is InfoiPacket { Message: Game18NConstString.CanNotChangeGroupMode };

        private static async Task GroupAsync(TestClient inviter, TestClient newcomer)
        {
            await inviter.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Invited, CharacterId = newcomer.CharacterId });
            await newcomer.ExpectAsync<Dlgi2Packet>(p => p.YesPacket is PjoinPacket { RequestType: GroupRequestType.Accepted } yes
                && yes.CharacterId == inviter.CharacterId, "the group invitation");
            var joined = inviter.Mark();
            await newcomer.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Accepted, CharacterId = inviter.CharacterId });
            await inviter.ExpectSinceAsync<PinitPacket>(joined, p => p.GroupSize == 2, "the group of two");
            await newcomer.ExpectAsync<PinitPacket>(p => p.GroupSize == 2, "the group of two");
        }

        [TestMethod]
        public async Task WhatAMonsterLeavesBelongsToItsKillerAtFirst()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 31, 71);

            var (drop, _) = await KillPreyAsync(alice, 0);

            Assert.AreEqual(WorldData.PreyDrop, drop.Amount);
            Assert.AreEqual(alice.CharacterId, drop.OwnerId, "the killer owns it");
            var refused = bob.Mark();
            var watched = alice.Mark();

            await bob.SendAsync(PickUp(bob, drop));

            await bob.ExpectSinceAsync(refused, Refused(bob), "the refusal");
            Assert.IsFalse(bob.Since<IvnPacket>(refused).Any(), "nothing reaches the bystander's bag");
            Assert.IsFalse(alice.Since<ServerGetPacket>(watched).Any(PickedUpBy(bob)), "nothing is picked up");
            await WaitOutTheSkillLockAsync();
            var picked = alice.Mark();

            await alice.SendAsync(PickUp(alice, drop));

            await alice.ExpectSinceAsync(picked, InTheBag(WorldData.Pebble, WorldData.PreyDrop), "the pebbles in the killer's bag");
            await bob.ExpectSinceAsync<ServerGetPacket>(refused, p => PickedUpBy(alice)(p) && p.ItemId == drop.VisualId, "the pick-up");
        }

        [TestMethod]
        public async Task WhatAMonsterLeavesBelongsToWhoeverHitItFirst()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 20, 51);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 21, 50);
            var first = await Steps.HitUntilAsync(alice, alice, WorldData.ContestedMonster, hit => hit.Damage != 0);
            Assert.IsTrue(first.Hit.TargetIsAlive, "the first blow left the monster standing");

            var kill = await Steps.KillAsync(bob, WorldData.ContestedMonster);

            var drop = await bob.ExpectSinceAsync<DropPacket>(kill.Cast, p => p.VNum == WorldData.Seed, "what it left");
            Assert.AreEqual(WorldData.ContestedDrop, drop.Amount);
            Assert.AreEqual(alice.CharacterId, drop.OwnerId, "the first to hit owns it, not the killer");
        }

        [TestMethod]
        public async Task AGroupLootingInTurnHandsEachDropToTheNextMember()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 31, 71);
            await GroupAsync(alice, bob);

            var (first, again) = await KillPreyAsync(alice, 0);
            var (second, _) = await KillPreyAsync(alice, again);

            CollectionAssert.AreEquivalent(new long?[] { alice.CharacterId, bob.CharacterId },
                new[] { first.OwnerId, second.OwnerId }, "one drop each, whoever killed");

            await WaitOutTheSkillLockAsync();
            var owner = second.OwnerId == bob.CharacterId ? bob : alice;
            var other = owner == bob ? alice : bob;
            var refused = other.Mark();
            await other.SendAsync(PickUp(other, second));
            await other.ExpectSinceAsync(refused, Refused(other, Game18NConstString.ItemBelongsToGroup), "the member whose turn it is not, told it is the party's");
            var picked = owner.Mark();
            await owner.SendAsync(PickUp(owner, second));
            await owner.ExpectSinceAsync(picked, InTheBag(WorldData.Pebble, WorldData.PreyDrop), "the pebbles in the bag of the member whose turn it is");
        }

        [TestMethod]
        public async Task WhenAGroupSharesItsLootAnyMemberMayPickUpWhatAnotherKilledFor()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 30, 71);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 31, 71);
            await GroupAsync(alice, bob);
            var shared = bob.Mark();
            var asked = alice.Mark();
            // Whichever of the two leads: the other one is refused, and only one of them asks at a time.
            await alice.SendAsync(new GopPacket { Option = GopPacketType.GroupSharing, IsActive = false });
            var answer = await alice.ExpectSinceAsync<IPacket>(asked, p => IsAnnounced(p) || IsRefused(p), "the answer to the loot mode");
            if (IsRefused(answer))
            {
                await bob.SendAsync(new GopPacket { Option = GopPacketType.GroupSharing, IsActive = false });
            }

            await bob.ExpectSinceAsync<MsgiPacket>(shared, IsAnnounced, "the new way of looting announced");

            var killed = bob.Mark();
            var (drop, _) = await KillPreyAsync(alice, 0);

            Assert.AreEqual(alice.CharacterId, drop.OwnerId, "the killer owns it");
            var told = await bob.ExpectSinceAsync<Sayi2Packet>(killed, p => p.Message == Game18NConstString.GroupPriority, "the drop told to the party");
            PacketAssert.AreEqual(new Sayi2Packet
            {
                VisualType = VisualType.Player,
                VisualId = null,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.GroupPriority,
                ArgumentType = 12,
                Game18NArguments = new Game18NArguments(2) { (int)drop.VNum, (int)Game18NConstString.AllPartyMembers }
            }, told);
            Assert.AreEqual<object>((long)drop.VNum, told.Game18NArguments[0], "naming the dropped item");
            Assert.AreEqual<object>((long)Game18NConstString.AllPartyMembers, told.Game18NArguments[1], "for every member");
            var picked = bob.Mark();
            await bob.SendAsync(PickUp(bob, drop));
            await bob.ExpectSinceAsync(picked, InTheBag(WorldData.Pebble, WorldData.PreyDrop), "the pebbles in the other member's bag");
        }

        [TestMethod]
        public async Task SomethingLyingTooFarAwayCannotBePickedUp()
        {
            var owner = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 20, 85);
            await Harness.GiveAsync(owner, WorldData.Seed, 5);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 32, 85);
            await using var alice = Harness.Client(owner);
            await alice.EnterWorldAsync(owner.Slot);
            await alice.SendAsync(new PutPacket { PocketType = PocketType.Etc, Slot = 0, Amount = 5 });
            var drop = await bob.ExpectAsync<DropPacket>(p => p.VNum == WorldData.Seed, "the drop");
            var reached = bob.Mark();
            var watched = alice.Mark();

            await bob.SendAsync(PickUp(bob, drop));

            Assert.IsTrue(await alice.NoneSinceAsync(watched, PickedUpBy(bob), TimeSpan.FromSeconds(1)),
                "nothing is picked up from eleven cells away");
            Assert.IsFalse(bob.Since<IvnPacket>(reached).Any(), "and nothing reaches his bag");
            var picked = alice.Mark();
            await alice.SendAsync(PickUp(alice, drop));
            await alice.ExpectSinceAsync(picked, InTheBag(WorldData.Seed, 5), "the seeds still there for her");
        }

        [TestMethod]
        public async Task SomethingPutDownShowsNoOwner()
        {
            var owner = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 20, 88);
            await Harness.GiveAsync(owner, WorldData.Seed, 3);
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 22, 88);
            await using var alice = Harness.Client(owner);
            await alice.EnterWorldAsync(owner.Slot);
            var putting = bob.Mark();

            await alice.SendAsync(new PutPacket { PocketType = PocketType.Etc, Slot = 0, Amount = 3 });

            var drop = await bob.ExpectSinceAsync<DropPacket>(putting, p => p.VNum == WorldData.Seed, "the seeds put down");
            PacketAssert.AreEqual(new DropPacket
            {
                VNum = WorldData.Seed, VisualId = drop.VisualId, PositionX = drop.PositionX, PositionY = drop.PositionY, Amount = 3,
                IsQuest = false, OwnerId = 0
            }, drop);
        }
    }
}
