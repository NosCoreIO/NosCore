//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class ExpiredItemTests
    {
        // Expired items are swept once a minute; this channel's clock is moved past that.
        private const int OwnClock = 1;

        private static async Task ExpectDisappearedAsync(TestClient client, int since, short vnum) =>
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player, VisualId = client.CharacterId, Type = SayColorType.Yellow,
                Message = Game18NConstString.ItemDisappeared, ArgumentType = 2, Game18NArguments = { (long)vnum }
            }, await client.ExpectSinceAsync<SayiPacket>(since, p => p.Message == Game18NConstString.ItemDisappeared, "the item gone"));

        [TestMethod]
        public async Task AnItemWhoseTimeRanOutWhileAwayIsGoneOnComingBack()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GiveAsync(player, new WearableInstance
            {
                ItemVNum = WorldData.Amulet, Amount = 1, ItemDeleteTime = SystemClock.Instance.GetCurrentInstant() - Duration.FromHours(1)
            }, NoscorePocketType.Equipment);

            await using var alice = await Harness.EnterAsync(player);

            await ExpectDisappearedAsync(alice, 0, WorldData.Amulet);
            await alice.ExpectSinceAsync<IvnPacket>(0, p => p.Type == PocketType.Equipment
                && p.IvnSubPackets?.Single() is { Slot: 0, VNum: 0 }, "the amulet's slot emptied");
        }

        [TestMethod]
        public async Task ABonusWhoseTimeRanOutWhileAwayIsOverOnComingBack()
        {
            var player = await Harness.AddPlayerAsync("Carol");
            await using (var context = Harness.Database.CreateContext())
            {
                context.Add(new StaticBonus
                {
                    CharacterId = player.CharacterId, StaticBonusType = StaticBonusType.PetBasket,
                    DateEnd = SystemClock.Instance.GetCurrentInstant() - Duration.FromHours(1)
                });
                await context.SaveChangesAsync();
            }

            await using var carol = await Harness.EnterAsync(player);

            // The sweep of every minute ends it too, so it has to be over by the time she is in.
            await carol.HandledAsync();
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.MagicItemExpired },
                carol.Received.OfType<MsgiPacket>().Single(p => p.Message == Game18NConstString.MagicItemExpired));
        }

        [TestMethod]
        public async Task ThePetBasketsButtonGoesWhenItsTimeRunsOutWhilePlaying()
        {
            var now = await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.Zero);
            var player = await Harness.AddPlayerAsync("Dave");
            await using (var context = Harness.Database.CreateContext())
            {
                context.Add(new StaticBonus
                {
                    CharacterId = player.CharacterId, StaticBonusType = StaticBonusType.PetBasket,
                    DateEnd = Instant.FromDateTimeOffset(now) + Duration.FromMinutes(2)
                });
                await context.SaveChangesAsync();
            }

            await using var dave = await Harness.EnterAsync(player, OwnClock);
            await dave.ExpectSinceAsync<IbPacket>(0, p => p is { Storage: CarriedStorageType.PetBasket, IsAvailable: true }, "the basket's button");
            var carried = dave.Mark();

            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(3));

            await dave.ExpectSinceAsync<IbPacket>(carried, p => p is { Storage: CarriedStorageType.PetBasket, IsAvailable: false }, "the button gone");
        }

        [TestMethod]
        public async Task AWornItemWhoseTimeRunsOutIsTakenOffWhilePlaying()
        {
            var now = await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.Zero);
            var player = await Harness.AddPlayerAsync("Bob");
            await Harness.GiveAsync(player, new WearableInstance
            {
                ItemVNum = WorldData.Amulet, Amount = 1, ItemDeleteTime = Instant.FromDateTimeOffset(now) + Duration.FromMinutes(2)
            }, NoscorePocketType.Wear, (short)EquipmentType.Amulet);
            await using var bob = await Harness.EnterAsync(player, OwnClock);
            Assert.IsFalse(bob.Since<SayiPacket>(0).Any(p => p.Message == Game18NConstString.ItemDisappeared), "the amulet was gone at once");
            var worn = bob.Mark();

            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(3));

            await ExpectDisappearedAsync(bob, worn, WorldData.Amulet);
            await bob.ExpectSinceAsync<EquipPacket>(worn, null, "the equipment without the amulet");
        }
    }
}
