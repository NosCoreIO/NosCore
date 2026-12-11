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
using NosCore.Packets.ClientPackets.Specialists;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class SpecialistHolderTests
    {
        private const short CardSlot = 0;
        private const byte HolderSlot = 1;
        private const byte CardLevel = 37;
        private const sbyte DestroyedCard = -2;

        private static async Task<(Player Player, TestClient Client)> HoldingAsync(BoxInstance holder, SpecialistInstance? card = null)
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GiveAsync(player, holder, NoscorePocketType.Equipment, HolderSlot);
            if (card != null)
            {
                await Harness.GiveAsync(player, card, NoscorePocketType.Equipment, CardSlot);
            }

            var client = Harness.Client(player);
            try
            {
                await client.EnterWorldAsync(player.Slot);
                return (player, client);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }

        private static BoxInstance EmptyHolder() => new() { ItemVNum = WorldData.SpecialistHolder, Amount = 1 };

        private static SpecialistInstance Chef(sbyte rare = 0) =>
            new() { ItemVNum = WorldData.ChefCard, Amount = 1, SpLevel = CardLevel, Rare = rare };

        private static UseItemPacket UseHolder(TestClient client) => new()
        {
            VisualType = VisualType.Player, VisualId = client.CharacterId, Type = PocketType.Equipment, Slot = HolderSlot, Mode = 0, Parameter = 0
        };

        private static Func<IvnPacket, bool> EquipmentSlot(short slot, Func<IvnSubPacket, bool> holds) =>
            packet => packet.Type == PocketType.Equipment && packet.IvnSubPackets?.SingleOrDefault() is { } item && item.Slot == slot && holds(item);

        private static async Task<BoxInstance?> StoredHolderAsync(long characterId)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<InventoryItemInstance>().AsNoTracking()
                .Where(i => i.CharacterId == characterId && i.Slot == HolderSlot && i.Type == NoscorePocketType.Equipment)
                .Select(i => i.ItemInstance).OfType<BoxInstance>().SingleOrDefaultAsync();
        }

        [TestMethod]
        public async Task UsingAnEmptyHolderOpensItsWindow()
        {
            var (_, client) = await HoldingAsync(EmptyHolder());
            await using var alice = client;

            await alice.SendAsync(UseHolder(alice));

            PacketAssert.AreEqual(new WopenPacket { Type = WindowType.GoldenSPCardHolder, Argument = HolderSlot },
                await alice.ExpectAsync<WopenPacket>());
        }

        [TestMethod]
        public async Task ACardPutInTheHolderLeavesTheBagAndIsKeptWithItsLevel()
        {
            var (player, client) = await HoldingAsync(EmptyHolder(), Chef());
            await using (var alice = client)
            {
                var stored = alice.Mark();

                await alice.SendAsync(new SCarrierPacket { Slot = CardSlot, HolderSlot = HolderSlot, HolderType = (byte)PocketType.Equipment });

                PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.SpecialistInTheHolder },
                    await alice.ExpectSinceAsync<MsgiPacket>(stored));
                await alice.ExpectSinceAsync(stored, EquipmentSlot(CardSlot, item => item.VNum is 0 or -1), "the card's slot emptied");
            }

            var waited = System.Diagnostics.Stopwatch.StartNew();
            BoxInstance? holder;
            while ((holder = await StoredHolderAsync(player.CharacterId))?.HoldingVNum != WorldData.ChefCard && waited.Elapsed < TimeSpan.FromSeconds(15))
            {
                await Task.Delay(250);
            }

            Assert.AreEqual((WorldData.ChefCard, CardLevel), (holder?.HoldingVNum, holder?.SpLevel), "the holder keeps the card and its level");
        }

        [TestMethod]
        public async Task ADestroyedCardCannotBePutInTheHolder()
        {
            var (_, client) = await HoldingAsync(EmptyHolder(), Chef(DestroyedCard));
            await using var alice = client;

            await alice.SendAsync(new SCarrierPacket { Slot = CardSlot, HolderSlot = HolderSlot, HolderType = (byte)PocketType.Equipment });

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.NotBeAbleToPutTheSelectedSpecialistCardIntoCardHolder },
                await alice.ExpectAsync<MsgiPacket>());
        }

        [TestMethod]
        public async Task UsingAFullHolderGivesTheCardBack()
        {
            var full = EmptyHolder();
            full.HoldingVNum = WorldData.ChefCard;
            full.SpLevel = CardLevel;
            var (_, client) = await HoldingAsync(full);
            await using var alice = client;
            var used = alice.Mark();

            await alice.SendAsync(UseHolder(alice));

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.SpecialistOutOfHolder },
                await alice.ExpectSinceAsync<MsgiPacket>(used));
            await alice.ExpectSinceAsync<IvnPacket>(used, p => p.Type == PocketType.Equipment
                && p.IvnSubPackets?.Any(item => item.VNum == WorldData.ChefCard) == true, "the card back in the bag");
            await alice.ExpectSinceAsync(used, EquipmentSlot(HolderSlot, item => item.VNum != WorldData.SpecialistHolder), "the holder used up");
        }
    }
}
