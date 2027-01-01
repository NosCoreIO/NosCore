//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class CostumeTests
    {
        private static Func<EqPacket, bool> LookOf(TestClient who) => packet => packet.VisualId == who.CharacterId;

        private static Func<EqPacket, bool> Wearing(TestClient who) =>
            packet => packet.VisualId == who.CharacterId && packet.EqSubPacket?.CostumeHat == WorldData.CostumeHat;

        private static Func<IvnPacket, bool> EmptyBagSlot => packet => packet.Type == PocketType.Equipment
            && packet.IvnSubPackets?.Single() is { Slot: 0, VNum: 0 or -1 };

        private static async Task<Player> WithCostumeHatAsync(string name)
        {
            var player = await Harness.AddPlayerAsync(name);
            await Harness.GiveAsync(player, new WearableInstance { ItemVNum = WorldData.CostumeHat, Amount = 1 }, NoscorePocketType.Equipment);
            return player;
        }

        [TestMethod]
        public async Task ACostumeHatPutOnIsSeenByBystandersAndComesOffAgain()
        {
            var player = await WithCostumeHatAsync("Alice");
            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var worn = alice.Mark();

            await alice.SendAsync(new WearPacket { InventorySlot = 0, PartnerSlot = 0 });

            await alice.ExpectSinceAsync(worn, EmptyBagSlot, "the emptied bag slot");
            var seen = await bob.ExpectAsync(LookOf(alice), "Alice's look");
            Assert.AreEqual(WorldData.CostumeHat, seen.EqSubPacket?.CostumeHat, "the costume hat on her head");
            Assert.IsNull(seen.EqSubPacket?.Hat, "no hat under it");

            await alice.SendAsync(new RemovePacket { InventorySlot = EquipmentType.CostumeHat, Type = 0 });

            seen = await bob.ExpectAsync(LookOf(alice), "Alice's look");
            Assert.IsNull(seen.EqSubPacket?.CostumeHat, "the bare head");
        }

        [TestMethod]
        public async Task OnlyTheWearerHidesTheirHatsAndTheyStayHiddenOnTheCharacterList()
        {
            var player = await WithCostumeHatAsync("Alice");
            await Harness.GiveAsync(player, new WearableInstance { ItemVNum = WorldData.Hat, Amount = 1 },
                NoscorePocketType.Wear, (short)EquipmentType.Hat);
            await using var bob = await Harness.EnterAsync("Bob");
            await using (var alice = await Harness.EnterAsync(player))
            {
                await alice.SendAsync(new GopPacket { Option = GopPacketType.HatInVisible, IsActive = false });
                var hidden = await alice.ExpectAsync(LookOf(alice), "the hat hidden at once");
                Assert.AreEqual((short)0, hidden.EqSubPacket?.Hat);
                Assert.AreEqual((short)0, hidden.EqSubPacket?.CostumeHat);

                await alice.SendAsync(new WearPacket { InventorySlot = 0, PartnerSlot = 0 });
                var seen = await bob.ExpectAsync(LookOf(alice), "both hats still shown to Bob");
                Assert.AreEqual(WorldData.Hat, seen.EqSubPacket?.Hat);
                Assert.AreEqual(WorldData.CostumeHat, seen.EqSubPacket?.CostumeHat);
                var own = await alice.ExpectAsync(LookOf(alice), "both hats hidden from Alice");
                Assert.AreEqual((short)0, own.EqSubPacket?.CostumeHat);
            }

            await using var back = await Harness.ComeBackAsync(player);
            var listed = back.Received.OfType<ClistPacket>().Single();
            Assert.AreEqual((short)0, listed.Equipments?[0]);
            Assert.AreEqual((short)0, listed.Equipments?[7]);
            var onMap = back.Received.OfType<EqPacket>().Single(LookOf(back));
            Assert.AreEqual((short)0, onMap.EqSubPacket?.Hat);
            Assert.AreEqual((short)0, onMap.EqSubPacket?.CostumeHat);

            await back.SendAsync(new GopPacket { Option = GopPacketType.HatInVisible, IsActive = true });
            var shown = await back.ExpectAsync(LookOf(back), "both hats shown again");
            Assert.AreEqual(WorldData.Hat, shown.EqSubPacket?.Hat);
            Assert.AreEqual(WorldData.CostumeHat, shown.EqSubPacket?.CostumeHat);
        }

        [TestMethod]
        public async Task AWornCostumeHatIsStillWornAfterComingBack()
        {
            var player = await WithCostumeHatAsync("Alice");
            await using (var alice = Harness.Client(player))
            {
                await alice.EnterWorldAsync(player.Slot);
                var worn = alice.Mark();
                await alice.SendAsync(new WearPacket { InventorySlot = 0, PartnerSlot = 0 });
                await alice.ExpectSinceAsync(worn, Wearing(alice), "the costume hat worn");
            }

            await using var back = await Harness.ComeBackAsync(player);

            Assert.IsTrue(back.Received.OfType<EqPacket>().Any(Wearing(back)), "the costume hat still worn");
        }

        [TestMethod]
        public async Task SomeoneArrivingSeesTheCostumeHat()
        {
            var player = await WithCostumeHatAsync("Alice");
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var worn = alice.Mark();
            await alice.SendAsync(new WearPacket { InventorySlot = 0, PartnerSlot = 0 });
            await alice.ExpectSinceAsync(worn, Wearing(alice), "the costume hat worn");

            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);

            await carol.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.InCharacterSubPacket?.Equipment?.CostumeHat == WorldData.CostumeHat, "Alice in her costume hat");
        }

        [TestMethod]
        public async Task ARobeThatSpeedsUpTheHiddenOnlyDoesSoWhileHidden()
        {
            var robed = await Harness.AddPlayerAsync("Alice");
            await Harness.GiveAsync(robed, new WearableInstance { ItemVNum = WorldData.DesertRobe, Amount = 1 }, NoscorePocketType.Wear,
                (short)EquipmentType.CostumeSuit);
            await Harness.GiveBuffAsync(robed, WorldData.HideCard, 600);
            var plain = await Harness.AddPlayerAsync("Bob");
            await Harness.GiveBuffAsync(plain, WorldData.HideCard, 600);
            var visible = await Harness.AddPlayerAsync("Carol");
            await Harness.GiveAsync(visible, new WearableInstance { ItemVNum = WorldData.DesertRobe, Amount = 1 }, NoscorePocketType.Wear,
                (short)EquipmentType.CostumeSuit);

            await using var alice = await Harness.EnterAsync(robed);
            await using var bob = await Harness.EnterAsync(plain);
            await using var carol = await Harness.EnterAsync(visible);

            Assert.AreEqual(bob.Speed + WorldData.DesertRobeSpeed, alice.Speed, "the robe speeds up its hidden wearer");
            Assert.AreEqual(bob.Speed, carol.Speed, "the robe does nothing while its wearer is seen");
        }
    }
}
