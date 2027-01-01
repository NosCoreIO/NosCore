//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Production;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class ProductionTests
    {
        private static Task<Player> CrafterAsync(string name, short x = WorldData.CrafterX + 1) =>
            Harness.AddPlayerAsync(name, WorldData.Market, x, WorldData.CrafterY);

        private static PdtsePacket Produce(PdtsePacketType type) => new() { Type = type, VNum = WorldData.Charm };

        private static bool Answered(IPacket packet) => packet is MlistMaterialsPacket or PdtiPacket or MsgiPacket or SayiPacket;

        private static async Task<int> StoredAsync(long characterId, short vnum)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<InventoryItemInstance>().AsNoTracking()
                .Where(i => i.CharacterId == characterId && i.ItemInstance.ItemVNum == vnum)
                .SumAsync(i => (int)i.ItemInstance.Amount);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task CookingOnlySpendsTheIngredientsIfTheCampfireIsStillThere(bool letItGoOut)
        {
            var player = await CrafterAsync("Alice");
            await Harness.GiveAsync(player, WorldData.CampfireWood, 1, pocket: NoscorePocketType.Main);
            await Harness.GiveAsync(player, WorldData.FirstIngredient, 3);
            await Harness.GiveAsync(player, WorldData.SecondIngredient, 10, slot: 1);
            await using var alice = await Harness.EnterAsync(player, channel: ArenaTests.OwnClock);
            var placed = alice.Mark();
            await alice.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = PocketType.Main, Slot = 0
            });
            var fire = await alice.ExpectSinceAsync<InPacket>(placed,
                p => p.VisualType == VisualType.Npc && p.VNum == WorldData.SmallCampfire.ToString(), "the campfire");
            await alice.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = fire.VisualId });
            var list = await alice.ExpectAsync<MlistPacket>();
            Assert.AreEqual(PdtsePacket.CookingMarker, list.EndOfList);
            Assert.AreEqual(WindowType.Production2, (await alice.ExpectAsync<WopenPacket>()).Type);

            if (letItGoOut)
            {
                await Harness.Stack.AdvanceClockAsync(ArenaTests.OwnClock, TimeSpan.FromSeconds(182));
                await alice.ExpectAsync<DiePacket>(p => p.VisualType == VisualType.Npc && p.VisualId == fire.VisualId, "the fire dying");
                await alice.ExpectAsync<OutPacket>(p => p.VisualType == VisualType.Npc && p.VisualId == fire.VisualId, "the fire going out");
            }

            await alice.SendAsync(new PdtsePacket { Type = PdtsePacketType.ShowRecipe, VNum = WorldData.CampfireDish });
            Assert.AreEqual(50, (await alice.ExpectAsync<MlistMaterialsPacket>()).Amount);
            await alice.SendAsync(new PdtsePacket
            {
                Type = PdtsePacketType.Produce, VNum = WorldData.CampfireDish, PocketOrMarker = PdtsePacket.CookingMarker
            });
            var bar = await alice.ExpectAsync<DelayPacket>();
            Assert.AreEqual((3000, DelayPacketType.Cooking), (bar.Delay, bar.Type));
            var finish = PdtsePacket.FinishCooking(WorldData.CampfireDish, fire.VisualId);
            PacketAssert.AreEqual(finish, bar.Packet);
            await Harness.Stack.AdvanceClockAsync(ArenaTests.OwnClock, TimeSpan.FromSeconds(3));
            var finished = alice.Mark();
            await alice.SendAsync(finish);
            if (letItGoOut)
            {
                await alice.ExpectAsync<ShopEndPacket>();
                Assert.IsTrue(await alice.NoneSinceAsync<IPacket>(finished, p => p is PdtiPacket or IvnPacket or SayiPacket, TimeSpan.FromSeconds(1)));
                return;
            }

            var produced = await alice.ExpectAsync<PdtiPacket>();
            Assert.AreEqual(((long)WorldData.CampfireDish, (short)50), (produced.Vnum, produced.RecipeAmount));
            await alice.ExpectSinceAsync<IvnPacket>(finished,
                p => p.IvnSubPackets?.Any(i => i.VNum == WorldData.CampfireDish && i.RareAmount == 50) == true, "the food in the bag");
        }

        [TestMethod]
        public async Task TheCrafterShowsWhatACharmIsMadeOf()
        {
            var player = await CrafterAsync("Alice");
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);

            await alice.SendAsync(Produce(PdtsePacketType.ShowRecipe));

            PacketAssert.AreEqual(new MlistMaterialsPacket
            {
                Amount = 1,
                Materials = [new MlistMaterialSubPacket { VNum = WorldData.Gem, Amount = WorldData.GemsPerCharm }]
            }, await alice.ExpectAsync<MlistMaterialsPacket>());
        }

        [TestMethod]
        public async Task ACharmIsMadeOutOfTwoGems()
        {
            var player = await CrafterAsync("Alice");
            await Harness.GiveAsync(player, WorldData.Gem, (short)(WorldData.GemsPerCharm + 1));
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var made = alice.Mark();

            await alice.SendAsync(Produce(PdtsePacketType.Produce));

            var produced = await alice.ExpectSinceAsync<PdtiPacket>(made, null, "the produced charm");
            Assert.AreEqual((PdtiPacketType.Produced, (long)WorldData.Charm, (short)1), (produced.Type, produced.Vnum, produced.RecipeAmount));
            await alice.ExpectSinceAsync<MsgiPacket>(made, p => p.Message == Game18NConstString.ItemProduced, "the produced notice");
            await alice.ExpectSinceAsync<IvnPacket>(made, p => p.IvnSubPackets?.Any(i => i.VNum == WorldData.Charm && i.RareAmount == 1) == true,
                "the charm in the bag");
            await alice.ExpectSinceAsync<IvnPacket>(made, p => p.IvnSubPackets?.Any(i => i.VNum == WorldData.Gem && i.RareAmount == 1) == true,
                "one gem left");

            var again = alice.Mark();
            await alice.SendAsync(Produce(PdtsePacketType.Produce));
            await alice.ExpectSinceAsync<SayiPacket>(again, p => p.Message == Game18NConstString.NotEnoughIngredients, "one gem is not enough");
        }

        [TestMethod]
        public async Task WhatWasMadeIsKeptAfterLeaving()
        {
            var player = await CrafterAsync("Alice");
            await Harness.GiveAsync(player, WorldData.Gem, WorldData.GemsPerCharm);
            await using (var alice = Harness.Client(player))
            {
                await alice.EnterWorldAsync(player.Slot);
                await alice.SendAsync(Produce(PdtsePacketType.Produce));
                await alice.ExpectAsync<PdtiPacket>();
            }

            await using var back = await Harness.ComeBackAsync(player);

            Assert.AreEqual(1, await StoredAsync(player.CharacterId, WorldData.Charm));
            Assert.AreEqual(0, await StoredAsync(player.CharacterId, WorldData.Gem));
        }

        [TestMethod]
        public async Task NothingIsMadeWithoutTheMaterials()
        {
            var player = await CrafterAsync("Alice");
            await Harness.GiveAsync(player, WorldData.Gem, 1);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var made = alice.Mark();

            await alice.SendAsync(Produce(PdtsePacketType.Produce));

            await alice.ExpectSinceAsync<SayiPacket>(made, p => p.Message == Game18NConstString.NotEnoughIngredients, "the missing materials notice");
            Assert.IsTrue(await alice.NoneSinceAsync<PdtiPacket>(made, null, TimeSpan.FromSeconds(1)), "no charm");
        }

        [TestMethod]
        [SilentRequest("pdtse", "the window closes away from the crafter")]
        public async Task NothingIsMadeAwayFromTheCrafter()
        {
            var player = await CrafterAsync("Alice", x: WorldData.CrafterX + 10);
            await Harness.GiveAsync(player, WorldData.Gem, WorldData.GemsPerCharm);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var made = alice.Mark();

            await alice.SendAsync(Produce(PdtsePacketType.ShowRecipe));
            await alice.SendAsync(Produce(PdtsePacketType.Produce));

            Assert.IsTrue(await alice.NoneSinceAsync<IPacket>(made, Answered, TimeSpan.FromSeconds(1)), "the crafter is out of reach");
        }

        [TestMethod]
        public async Task NothingIsMadeIntoAFullBagAndTheMaterialsStay()
        {
            var player = await CrafterAsync("Alice");
            await Harness.GiveAsync(player, WorldData.Gem, (short)(WorldData.GemsPerCharm + 1));
            for (short slot = 1; slot < WorldData.EtcSlots; slot++)
            {
                await Harness.GiveAsync(player, WorldData.Pebble, 1, slot);
            }

            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var made = alice.Mark();

            await alice.SendAsync(Produce(PdtsePacketType.Produce));

            await alice.ExpectSinceAsync<SayiPacket>(made, p => p is { Type: SayColorType.Yellow, Message: Game18NConstString.FullInventory }, "the full bag notice");
            await alice.ExpectSinceAsync<ShopEndPacket>(made, null, "the production window closing");
            Assert.IsTrue(await alice.NoneSinceAsync<PdtiPacket>(made, null, TimeSpan.FromSeconds(1)), "a charm was made");
            Assert.IsTrue(await alice.NoneSinceAsync<IvnPacket>(made, null, TimeSpan.Zero), "the bag changed");
            Assert.AreEqual(WorldData.GemsPerCharm + 1, await StoredAsync(player.CharacterId, WorldData.Gem));
            Assert.AreEqual(0, await StoredAsync(player.CharacterId, WorldData.Charm));
        }

        [TestMethod]
        public async Task TheCharmTakesTheSlotItsGemsFreed()
        {
            var player = await CrafterAsync("Alice");
            await Harness.GiveAsync(player, WorldData.Gem, WorldData.GemsPerCharm);
            for (short slot = 1; slot < WorldData.EtcSlots; slot++)
            {
                await Harness.GiveAsync(player, WorldData.Pebble, 1, slot);
            }

            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var made = alice.Mark();

            await alice.SendAsync(Produce(PdtsePacketType.Produce));

            await alice.ExpectSinceAsync<PdtiPacket>(made, null, "the charm being made");
            await alice.ExpectSinceAsync<IvnPacket>(made, p => p.IvnSubPackets?.Any(i => i.Slot == 0 && i.VNum == WorldData.Charm && i.RareAmount == 1) == true,
                "the charm in the gems' slot");
        }

        [TestMethod]
        [SilentRequest("pdtse", "the window does not list it")]
        public async Task TheCrafterMakesOnlyWhatHasARecipe()
        {
            var player = await CrafterAsync("Alice");
            await Harness.GiveAsync(player, WorldData.Gem, WorldData.GemsPerCharm);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var made = alice.Mark();

            await alice.SendAsync(new PdtsePacket { Type = PdtsePacketType.ShowRecipe, VNum = WorldData.Seed });
            await alice.SendAsync(new PdtsePacket { Type = PdtsePacketType.Produce, VNum = WorldData.Seed });

            Assert.IsTrue(await alice.NoneSinceAsync<IPacket>(made, Answered, TimeSpan.FromSeconds(1)), "something without a recipe was answered");
            Assert.AreEqual(WorldData.GemsPerCharm, await StoredAsync(player.CharacterId, WorldData.Gem));
            Assert.AreEqual(0, await StoredAsync(player.CharacterId, WorldData.Seed));
        }
    }
}
