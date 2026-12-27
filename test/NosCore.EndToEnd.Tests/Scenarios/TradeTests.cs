//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Exchanges;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Exchanges;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class TradeTests
    {
        // A portal cannot be taken in the four seconds after arriving on a map.
        private static readonly TimeSpan PortalRest = TimeSpan.FromSeconds(4.2);

        private static ExchangeRequestPacket Request(RequestExchangeType type, TestClient other) =>
            new() { RequestType = type, VisualId = other.CharacterId };

        // Alice and Bob side by side with the trade window open between them.
        private static async Task OpenTradeAsync(TestClient alice, TestClient bob)
        {
            await alice.SendAsync(Request(RequestExchangeType.Requested, bob));
            await bob.ExpectAsync<Dlgi2Packet>();
            await bob.SendAsync(Request(RequestExchangeType.List, alice));
            await alice.ExpectAsync<ServerExcListPacket>();
            await bob.ExpectAsync<ServerExcListPacket>();
        }

        private static ExcListPacket Items(PocketType pocket, short slot, short amount) => new()
        {
            Gold = 0, BankGold = 0, SubPackets = new List<ExcListSubPacket?> { new() { Slot = slot, PocketType = pocket, Amount = amount } }
        };

        private static Func<ServerExcListPacket, bool> Offer(TestClient trader, long gold) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == trader.CharacterId
                && packet.Gold == gold && packet.BankGold == 0;

        [TestMethod]
        public async Task OfferingATradeToYourselfSaysSo()
        {
            await using var alice = await Harness.EnterAsync(await Harness.AddPlayerAsync("Alice", x: 80, y: 122));
            var offering = alice.Mark();

            await alice.SendAsync(Request(RequestExchangeType.Requested, alice));

            await alice.ExpectSinceAsync<InfoiPacket>(offering, p => p.Message == Game18NConstString.WantTradeYourself, "the notice that she asked herself");
            Assert.IsTrue(await alice.NoneSinceAsync<Dlgi2Packet>(offering, null, TimeSpan.FromSeconds(1)), "no trade question");
        }

        [TestMethod]
        public async Task EachSideOfANewTradeIsShownItsOwnBankAndGold()
        {
            var alicePlayer = await Harness.AddPlayerAsync("Alice", x: 80, y: 120, configure: c => c.Gold = 700);
            await using (var context = Harness.Database.CreateContext())
            {
                var account = await context.Set<Account>().SingleAsync(a => a.Name == alicePlayer.Account);
                account.BankMoney = 25_000;
                await context.SaveChangesAsync();
            }

            await using var alice = await Harness.EnterAsync(alicePlayer);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 120, configure: c => c.Gold = 300);
            var hers = alice.Mark();
            var his = bob.Mark();

            await OpenTradeAsync(alice, bob);

            await alice.ExpectSinceAsync<GbexPacket>(hers, p => p is { BankGold: 25, Gold: 700 }, "her bank in thousands and her gold");
            await bob.ExpectSinceAsync<GbexPacket>(his, p => p is { BankGold: 0, Gold: 300 }, "his empty bank and his gold");
        }

        [TestMethod]
        public async Task GoldOfferedInATradeChangesHands()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116, configure: c => c.Gold = 1000);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);

            await alice.SendAsync(Request(RequestExchangeType.Requested, bob));
            await bob.ExpectAsync<Dlgi2Packet>(p => p.YesPacket is ExchangeRequestPacket { RequestType: RequestExchangeType.List } yes
                && yes.VisualId == alice.CharacterId, "the trade invitation");
            await bob.SendAsync(Request(RequestExchangeType.List, alice));
            await alice.ExpectAsync<ServerExcListPacket>();
            await bob.ExpectAsync<ServerExcListPacket>();

            await alice.SendAsync(new ExcListPacket { Gold = 400, BankGold = 0 });
            await bob.ExpectAsync<ServerExcListPacket>(Offer(alice, 400), "Alice's offer");
            await bob.SendAsync(new ExcListPacket { Gold = 0, BankGold = 0 });
            await alice.ExpectAsync<ServerExcListPacket>(Offer(bob, 0), "Bob's offer");

            await alice.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Confirmed });
            await alice.ExpectAsync<InfoiPacket>(p => p.Message == Game18NConstString.TradeWaitingConfirm, "the wait for the other side");
            await bob.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Confirmed });

            await alice.ExpectAsync<GoldPacket>(p => p is { Gold: 600, Unknown: 0 }, "Alice's gold");
            await alice.ExpectAsync<ExcClosePacket>(p => p.Type == ExchangeResultType.Success, "the trade closing");
            await bob.ExpectAsync<GoldPacket>(p => p is { Gold: 400, Unknown: 0 }, "Bob's gold");
            await bob.ExpectAsync<ExcClosePacket>(p => p.Type == ExchangeResultType.Success, "the trade closing");
            Assert.AreEqual(600, (await Harness.StoredAsync(alice.CharacterId)).Gold, "a settled trade is stored at once");
            Assert.AreEqual(400, (await Harness.StoredAsync(bob.CharacterId)).Gold);
        }

        [TestMethod]
        public async Task ADeclinedTradeMovesNothing()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116, configure: c => c.Gold = 1000);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);

            var asked = alice.Mark();
            await alice.SendAsync(Request(RequestExchangeType.Requested, bob));
            await bob.ExpectAsync<Dlgi2Packet>();
            await bob.SendAsync(Request(RequestExchangeType.Declined, alice));

            await alice.ExpectAsync<Sayi2Packet>(p => p.VisualId == alice.CharacterId && p.Type == SayColorType.Yellow
                && p.Message == Game18NConstString.CancelledTrade && p.Game18NArguments.Any(a => $"{a}".StartsWith("Bob", StringComparison.Ordinal)), "the cancelled trade");
            Assert.IsTrue(await alice.NoneSinceAsync<ServerExcListPacket>(asked, null, TimeSpan.FromSeconds(1)), "no trade window opens");
            Assert.IsTrue(await alice.NoneSinceAsync<GoldPacket>(asked, null, TimeSpan.Zero), "no gold moves");
        }

        [TestMethod]
        public async Task ItemsOfferedInATradeChangeHands()
        {
            var seller = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await Harness.GiveAsync(seller, WorldData.Seed, 5);
            await using var alice = await Harness.EnterAsync(seller);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await OpenTradeAsync(alice, bob);

            await alice.SendAsync(Items(PocketType.Etc, 0, 3));
            await bob.ExpectAsync<ServerExcListPacket>(p => p.VisualId == alice.CharacterId
                && p.SubPackets?.Single() is { ExchangeSlot: 0, PocketType: PocketType.Etc, AmountOrRare: 3 } item
                && item.ItemVnum == WorldData.Seed, "Alice's three seeds on offer");
            await bob.SendAsync(new ExcListPacket { Gold = 0, BankGold = 0 });
            await alice.ExpectAsync<ServerExcListPacket>(Offer(bob, 0), "Bob's offer");

            var settled = bob.Mark();
            await alice.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Confirmed });
            await alice.ExpectAsync<InfoiPacket>(p => p.Message == Game18NConstString.TradeWaitingConfirm, "the wait for the other side");
            await bob.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Confirmed });

            await bob.ExpectSinceAsync<IvnPacket>(settled, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Any(i => i.VNum == WorldData.Seed && i.RareAmount == 3) == true, "the three seeds in Bob's bag");
            await alice.ExpectAsync<IvnPacket>(p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Any(i => i.Slot == 0 && i.VNum == WorldData.Seed && i.RareAmount == 2) == true, "the two seeds Alice kept");
            await alice.ExpectAsync<ExcClosePacket>(p => p.Type == ExchangeResultType.Success, "the trade closing");
        }

        [TestMethod]
        public async Task OfferingSomethingThatCannotBeTradedEndsTheTrade()
        {
            var seller = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await Harness.GiveAsync(seller, WorldData.Pebble, 2);
            await using var alice = await Harness.EnterAsync(seller);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await OpenTradeAsync(alice, bob);

            var offered = bob.Mark();
            await alice.SendAsync(Items(PocketType.Etc, 0, 2));

            await alice.ExpectAsync<ExcClosePacket>(p => p.Type == ExchangeResultType.Failure, "the trade ending for Alice");
            await bob.ExpectSinceAsync<ExcClosePacket>(offered, p => p.Type == ExchangeResultType.Failure, "the trade ending for Bob");
            Assert.IsTrue(await bob.NoneSinceAsync<ServerExcListPacket>(offered, null, TimeSpan.Zero), "the pebbles were shown on offer");
        }

        [TestMethod]
        public async Task OfferingATimedItemWhoseTimeHasStartedEndsTheTrade()
        {
            var seller = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await Harness.GiveAsync(seller, new WearableInstance
            {
                ItemVNum = WorldData.Blade, Amount = 1, ItemDeleteTime = SystemClock.Instance.GetCurrentInstant() + Duration.FromHours(1)
            }, NoscorePocketType.Equipment);
            await using var alice = await Harness.EnterAsync(seller);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await OpenTradeAsync(alice, bob);

            var offered = bob.Mark();
            await alice.SendAsync(Items(PocketType.Equipment, 0, 1));

            await alice.ExpectAsync<ExcClosePacket>(p => p.Type == ExchangeResultType.Failure, "the trade ending for Alice");
            await bob.ExpectSinceAsync<ExcClosePacket>(offered, p => p.Type == ExchangeResultType.Failure, "the trade ending for Bob");
            Assert.IsTrue(await bob.NoneSinceAsync<ServerExcListPacket>(offered, null, TimeSpan.Zero), "the blade was shown on offer");
        }

        [TestMethod]
        [SilentRequest("req_exc", "the trade already closed on both sides")]
        public async Task TakingAPortalEndsAnOpenTradeForBothSides()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 89, y: 116, configure: c => c.Gold = 1000);
            await using var bob = await Harness.EnterAsync("Bob", x: 88, y: 116);
            await OpenTradeAsync(alice, bob);
            await alice.SendAsync(new ExcListPacket { Gold = 400, BankGold = 0 });
            await bob.ExpectAsync<ServerExcListPacket>(Offer(alice, 400), "Alice's offer");
            await Task.Delay(PortalRest);
            var left = alice.Mark();
            var bobLeft = bob.Mark();

            await alice.WalkAsync(90, 116);
            await alice.SendAsync(new PreqPacket());

            await alice.ExpectSinceAsync<AtPacket>(left, p => p.MapId == WorldData.Meadow, "Alice on the other map");
            await alice.ExpectSinceAsync<ExcClosePacket>(left, p => p.Type == ExchangeResultType.Failure, "the trade closing for Alice");
            await bob.ExpectSinceAsync<ExcClosePacket>(bobLeft, p => p.Type == ExchangeResultType.Failure, "the trade closing for Bob");
            await bob.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Confirmed });
            Assert.IsTrue(await bob.NoneSinceAsync<GoldPacket>(bobLeft, null, TimeSpan.FromSeconds(1)), "Bob was paid");
            Assert.AreEqual(1000, (await Harness.StoredAsync(alice.CharacterId)).Gold);
        }

        [TestMethod]
        public async Task OfferingMoreThanIsHeldEndsTheTrade()
        {
            var seller = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await Harness.GiveAsync(seller, WorldData.Seed, 2);
            await using var alice = await Harness.EnterAsync(seller);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await OpenTradeAsync(alice, bob);

            var offered = bob.Mark();
            await alice.SendAsync(Items(PocketType.Etc, 0, 5));

            await alice.ExpectAsync<ExcClosePacket>(p => p.Type == ExchangeResultType.Failure, "the trade ending for Alice");
            await bob.ExpectSinceAsync<ExcClosePacket>(offered, p => p.Type == ExchangeResultType.Failure, "the trade ending for Bob");
        }

        // Both sides have offered and the first has confirmed; the second confirming settles it.
        private static async Task ConfirmBothAsync(TestClient first, TestClient second)
        {
            await first.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Confirmed });
            await first.ExpectAsync<InfoiPacket>(p => p.Message == Game18NConstString.TradeWaitingConfirm, "the wait for the other side");
            await second.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Confirmed });
        }

        [TestMethod]
        public async Task ATradeIntoAFullBagMovesNothingAndBothSidesAreTold()
        {
            var seller = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await Harness.GiveAsync(seller, WorldData.Seed, 5);
            var buyer = await Harness.AddPlayerAsync("Bob", x: 81, y: 116);
            for (short slot = 0; slot < WorldData.EtcSlots; slot++)
            {
                await Harness.GiveAsync(buyer, WorldData.Pebble, 1, slot);
            }

            await using var alice = await Harness.EnterAsync(seller);
            await using var bob = await Harness.EnterAsync(buyer);
            await OpenTradeAsync(alice, bob);
            await alice.SendAsync(Items(PocketType.Etc, 0, 3));
            await bob.ExpectAsync<ServerExcListPacket>(p => p.VisualId == alice.CharacterId && p.SubPackets?.Count == 1, "Alice's offer");
            await bob.SendAsync(new ExcListPacket { Gold = 0, BankGold = 0 });
            await alice.ExpectAsync<ServerExcListPacket>(Offer(bob, 0), "Bob's offer");
            var settled = alice.Mark();
            var bobSettled = bob.Mark();

            await ConfirmBothAsync(alice, bob);

            var noRoom = new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.NotEnoughSpaceForTrade };
            PacketAssert.AreEqual(noRoom, await alice.ExpectSinceAsync<MsgiPacket>(settled, null, "Alice told there is no room"));
            PacketAssert.AreEqual(noRoom, await bob.ExpectSinceAsync<MsgiPacket>(bobSettled, null, "Bob told there is no room"));
            await alice.ExpectSinceAsync<ExcClosePacket>(settled, p => p.Type == ExchangeResultType.Failure, "the trade failing for Alice");
            await bob.ExpectSinceAsync<ExcClosePacket>(bobSettled, p => p.Type == ExchangeResultType.Failure, "the trade failing for Bob");
            Assert.IsTrue(await bob.NoneSinceAsync<IvnPacket>(bobSettled, null, TimeSpan.FromSeconds(1)), "Bob's bag changed");
            Assert.AreEqual(5, await SeedsStoredAsync(alice.CharacterId), "Alice kept her seeds");
        }

        [TestMethod]
        [SilentRequest("req_exc", "the trade already closed on both sides")]
        public async Task ATradeCancelledBeforeItIsSettledMovesNothing()
        {
            await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116, configure: c => c.Gold = 1000);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await OpenTradeAsync(alice, bob);
            await alice.SendAsync(new ExcListPacket { Gold = 400, BankGold = 0 });
            await bob.ExpectAsync<ServerExcListPacket>(Offer(alice, 400), "Alice's offer");
            var cancelled = alice.Mark();
            var bobCancelled = bob.Mark();

            await alice.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Cancelled });

            await alice.ExpectSinceAsync<ExcClosePacket>(cancelled, p => p.Type == ExchangeResultType.Failure, "the trade closing for Alice");
            await bob.ExpectSinceAsync<ExcClosePacket>(bobCancelled, p => p.Type == ExchangeResultType.Failure, "the trade closing for Bob");
            await bob.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Confirmed });
            Assert.IsTrue(await alice.NoneSinceAsync<GoldPacket>(cancelled, null, TimeSpan.FromSeconds(1)), "Alice's gold moved");
            Assert.IsTrue(await bob.NoneSinceAsync<GoldPacket>(bobCancelled, null, TimeSpan.Zero), "Bob's gold moved");
            Assert.AreEqual(1000, (await Harness.StoredAsync(alice.CharacterId)).Gold);
            Assert.AreEqual(0, (await Harness.StoredAsync(bob.CharacterId)).Gold);
        }

        [TestMethod]
        public async Task ItemsAndGoldChangeHandsBothWaysInOneTrade()
        {
            var seller = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await Harness.GiveAsync(seller, WorldData.Seed, 5);
            await using var alice = await Harness.EnterAsync(seller);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116, configure: c => c.Gold = 1000);
            await OpenTradeAsync(alice, bob);
            await alice.SendAsync(Items(PocketType.Etc, 0, 5));
            await bob.ExpectAsync<ServerExcListPacket>(p => p.VisualId == alice.CharacterId && p.SubPackets?.Count == 1, "Alice's offer");
            await bob.SendAsync(new ExcListPacket { Gold = 250, BankGold = 0 });
            await alice.ExpectAsync<ServerExcListPacket>(Offer(bob, 250), "Bob's offer");
            var settled = alice.Mark();
            var bobSettled = bob.Mark();

            await ConfirmBothAsync(alice, bob);

            await alice.ExpectSinceAsync<GoldPacket>(settled, p => p.Gold == 250, "Alice paid");
            await alice.ExpectSinceAsync<IvnPacket>(settled, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Single() is { Slot: 0, VNum: 0 }, "Alice's emptied slot");
            await bob.ExpectSinceAsync<GoldPacket>(bobSettled, p => p.Gold == 750, "Bob's gold after paying");
            await bob.ExpectSinceAsync<IvnPacket>(bobSettled, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Any(i => i.VNum == WorldData.Seed && i.RareAmount == 5) == true, "the five seeds in Bob's bag");
            await bob.ExpectSinceAsync<ExcClosePacket>(bobSettled, p => p.Type == ExchangeResultType.Success, "the trade closing");
            Assert.AreEqual(250, (await Harness.StoredAsync(alice.CharacterId)).Gold);
            Assert.AreEqual(750, (await Harness.StoredAsync(bob.CharacterId)).Gold);
            Assert.AreEqual(0, await SeedsStoredAsync(alice.CharacterId));
            Assert.AreEqual(5, await SeedsStoredAsync(bob.CharacterId));
        }

        [TestMethod]
        public async Task ATradedWeaponKeepsItsRarityAndUpgrade()
        {
            var seller = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await Harness.GiveAsync(seller, new WearableInstance { ItemVNum = WorldData.Blade, Amount = 1, Rare = 5, Upgrade = 7 },
                NoscorePocketType.Equipment);
            await using var alice = await Harness.EnterAsync(seller);
            await using var bob = await Harness.EnterAsync("Bob", x: 81, y: 116);
            await OpenTradeAsync(alice, bob);
            await alice.SendAsync(Items(PocketType.Equipment, 0, 1));
            await bob.ExpectAsync<ServerExcListPacket>(p => p.VisualId == alice.CharacterId && p.SubPackets?.Count == 1, "Alice's offer");
            await bob.SendAsync(new ExcListPacket { Gold = 0, BankGold = 0 });
            await alice.ExpectAsync<ServerExcListPacket>(Offer(bob, 0), "Bob's offer");
            var bobSettled = bob.Mark();

            await ConfirmBothAsync(alice, bob);

            await bob.ExpectSinceAsync<IvnPacket>(bobSettled, p => p.Type == PocketType.Equipment
                && p.IvnSubPackets?.Single() is { RareAmount: 5, UpgradeDesign: 7 } item && item.VNum == WorldData.Blade, "the weapon as it was");
            await using var context = Harness.Database.CreateContext();
            var stored = await context.Set<InventoryItemInstance>().AsNoTracking()
                .Where(i => i.ItemInstance.ItemVNum == WorldData.Blade
                    && (i.CharacterId == alice.CharacterId || i.CharacterId == bob.CharacterId))
                .Select(i => new { i.CharacterId, i.ItemInstance })
                .ToListAsync();
            Assert.AreEqual(1, stored.Count, "the weapon exists once");
            Assert.AreEqual(bob.CharacterId, stored[0].CharacterId);
            Assert.IsTrue(stored[0].ItemInstance is WearableInstance { Rare: 5, Upgrade: 7 });
        }

        private static async Task<int> SeedsStoredAsync(long characterId)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<InventoryItemInstance>().AsNoTracking()
                .Where(i => i.CharacterId == characterId && i.ItemInstance.ItemVNum == WorldData.Seed)
                .SumAsync(i => (int)i.ItemInstance.Amount);
        }

        // Nobody in a fight may trade, so the trade opens while the first blow is still being wound up.
        [TestMethod]
        public async Task ABlowOnATraderEndsTheTradeForBothSides()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.Meadow, 6, 11, c =>
            {
                c.Level = 90;
                c.Gold = 1000;
            });
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 7, 11);
            var approached = alice.Mark();
            await alice.WalkAsync(6, 8);
            await alice.ExpectSinceAsync<CtPacket>(approached, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Caster
                && p.TargetId == alice.CharacterId, "the caster winding up its skill");
            await OpenTradeAsync(alice, bob);
            var offered = alice.Mark();
            var bobOffered = bob.Mark();
            await alice.SendAsync(new ExcListPacket { Gold = 400, BankGold = 0 });
            await bob.ExpectAsync<ServerExcListPacket>(Offer(alice, 400), "Alice's offer");

            await alice.ExpectSinceAsync<SuPacket>(offered, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Caster
                && p.TargetId == alice.CharacterId && p.Damage > 0, "the blow");

            await alice.ExpectSinceAsync<ExcClosePacket>(offered, p => p.Type == ExchangeResultType.Failure, "the trade ending for Alice");
            await bob.ExpectSinceAsync<ExcClosePacket>(bobOffered, p => p.Type == ExchangeResultType.Failure, "the trade ending for Bob");
            Assert.AreEqual(1000, (await Harness.StoredAsync(alice.CharacterId)).Gold, "Alice kept her gold");
        }
    }
}
