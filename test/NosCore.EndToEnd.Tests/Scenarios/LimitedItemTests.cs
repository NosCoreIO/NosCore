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
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class LimitedItemTests
    {
        private static async Task<TestClient> EnterAsync(Player player)
        {
            var client = Harness.Client(player);
            try
            {
                await client.EnterWorldAsync(player.Slot);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }

            return client;
        }

        private static IEnumerable<IvnSubPacket?> Listed(TestClient client, PocketType pocket) =>
            client.Received.OfType<InvPacket>().Where(p => p.Type == pocket).SelectMany(p => p.IvnSubPackets ?? []);

        private static Task GiveSeedsAsync(Player player, short amount, bool limited, short slot = 0) =>
            Harness.GiveAsync(player, new ItemInstance { ItemVNum = WorldData.Seed, Amount = amount, IsLimited = limited },
                NoscorePocketType.Etc, slot);

        [TestMethod]
        public async Task LimitedItemsCarryTheirMarkInTheBagAndWhenWorn()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await GiveSeedsAsync(player, 5, limited: true);
            await GiveSeedsAsync(player, 7, limited: false, slot: 1);
            await Harness.GiveAsync(player, new WearableInstance { ItemVNum = WorldData.Hat, Amount = 1, IsLimited = true },
                NoscorePocketType.Wear, (short)EquipmentType.Hat);

            await using var alice = await EnterAsync(player);

            var bag = Listed(alice, PocketType.Etc).ToList();
            Assert.IsTrue(bag.Single(i => i?.Slot == 0)?.IsLimited, "the limited seeds carry the mark");
            Assert.IsFalse(bag.Single(i => i?.Slot == 1)?.IsLimited, "the plain seeds do not");
            var equipment = await alice.ExpectSinceAsync<EquipPacket>(0, null, "the worn equipment");
            // equip is read back by position rather than by slot type (NosCore.Packets#717), so the hat is found by its number.
            var hat = new[]
            {
                equipment.MainWeapon, equipment.Armor, equipment.Hat, equipment.Gloves, equipment.Boots, equipment.SecondaryWeapon,
                equipment.Necklace, equipment.Ring, equipment.Bracelet, equipment.Mask, equipment.Fairy, equipment.Amulet, equipment.Sp,
                equipment.CostumeSuit, equipment.CostumeHat, equipment.WeaponSkin, equipment.WingSkin
            }.Single(e => e?.VNum == WorldData.Hat);
            Assert.IsTrue(hat?.IsLimited, "the worn hat carries the mark");
        }

        [TestMethod]
        public async Task AStackSplitOffALimitedOneKeepsTheMark()
        {
            var player = await Harness.AddPlayerAsync("Bob");
            await GiveSeedsAsync(player, 5, limited: true);
            await using (var bob = await EnterAsync(player))
            {
                var moved = bob.Mark();
                await bob.SendAsync(new MviPacket { InventoryType = PocketType.Etc, Slot = 0, Amount = 2, DestinationSlot = 1 });

                await bob.ExpectSinceAsync<IvnPacket>(moved, p => p.Type == PocketType.Etc
                    && p.IvnSubPackets?.Any(i => i is { Slot: 1, VNum: WorldData.Seed, RareAmount: 2, IsLimited: true }) == true,
                    "the two split off, still limited");
            }

            await using var back = await Harness.ComeBackAsync(player);
            Assert.IsTrue(Listed(back, PocketType.Etc).Where(i => i?.VNum == WorldData.Seed).All(i => i?.IsLimited == true),
                "both stacks are still limited after coming back");
        }

        [TestMethod]
        public async Task ALimitedStackDoesNotMergeIntoAPlainOne()
        {
            var player = await Harness.AddPlayerAsync("Carol");
            await GiveSeedsAsync(player, 5, limited: true);
            await GiveSeedsAsync(player, 7, limited: false, slot: 1);
            await using var carol = await EnterAsync(player);
            var moved = carol.Mark();

            await carol.SendAsync(new MviPacket { InventoryType = PocketType.Etc, Slot = 0, Amount = 5, DestinationSlot = 1 });

            Assert.IsTrue(await carol.NoneSinceAsync<IvnPacket>(moved, p => p.IvnSubPackets?.Any(i => i?.RareAmount == 12) == true,
                TimeSpan.FromSeconds(1)), "the limited seeds were merged into the plain ones");
        }
    }
}
