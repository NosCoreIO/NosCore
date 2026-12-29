//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Parcel;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class QuestCompletionTests
    {
        [TestMethod]
        public async Task BothDrawsOfQuest219NeedAParcelBeforeEitherIsPaid()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 30, 71);
            await Harness.GiveQuestAsync(player, WorldData.TwoPrizeQuest);
            var master = await Harness.AddPlayerAsync("Gm", authority: AuthorityType.GameMaster);
            for (short slot = 0; slot < WorldData.EtcSlots; slot++)
            {
                await Harness.GiveAsync(player, WorldData.Pebble, 1, slot);
            }

            await using var alice = await Harness.EnterAsync(player);
            var list = await alice.ExpectSinceAsync<QstlistPacket>(0, p => p.QuestSubPackets.Count > 0, "the quest");
            var claim = new QtPacket { Type = QuestActionType.Validate, Data = list.QuestSubPackets.Single().QuestSlot };
            await using var gm = await Harness.EnterAsync(master);
            short last = 0;
            for (var i = 1; i < WorldData.ParcelBoxSize; i++)
            {
                var sent = alice.Mark();
                await gm.SendAsync(new GiftPacket { VNum = WorldData.Pebble, Amount = 1, Rare = 0, Upgrade = 0, CharacterName = player.Name });
                var parcel = await alice.ExpectSinceAsync<ParcelPacket>(sent, p => p.Type == ParcelPacketType.Listed, "a parcel");
                last = parcel.Id;
            }

            await Steps.KillAsync(alice, WorldData.Prey);
            await alice.ExpectAsync<MsgiPacket>(p => p.Message == Game18NConstString.QuestComplete, "the quest done");
            var refused = alice.Mark();
            await alice.SendAsync(claim);
            await alice.ExpectSinceAsync<InfoiPacket>(refused, p => p.Message == Game18NConstString.NoSpaceForQuestReward,
                "one parcel slot cannot hold both prizes");
            Assert.IsEmpty(alice.Since<QrPacket>(refused));

            await using var context = Harness.Database.CreateContext();
            Assert.AreEqual(WorldData.ParcelBoxSize - 1, await context.Set<Mail>().CountAsync(m => m.ReceiverId == player.CharacterId && !m.IsSenderCopy),
                "neither prize was sent");
            await alice.SendAsync(new PclPacket { Type = 4, GiftId = last });
            await alice.ExpectSinceAsync<ParcelPacket>(refused, p => p.Type == ParcelPacketType.Received && p.Id == last,
                "one parcel taken into an existing stack");
            var paid = alice.Mark();
            await alice.SendAsync(claim);
            var window = await alice.ExpectSinceAsync<QrPacket>(paid, p => p.QuestId == WorldData.TwoPrizeQuest, "both prizes");
            Assert.IsTrue(window.Reward1Data is WorldData.Seed or WorldData.Gem);
            Assert.IsTrue(window.Reward2Data is WorldData.Trinket or WorldData.InstantCombatPrize);
            var items = await (from mail in context.Set<Mail>()
                               join item in context.Set<ItemInstance>() on mail.ItemInstanceId equals item.Id
                               where mail.ReceiverId == player.CharacterId && !mail.IsSenderCopy && item.ItemVNum != WorldData.Pebble
                               orderby item.Amount
                               select item.ItemVNum).ToArrayAsync();
            CollectionAssert.AreEqual(new[] { (short)window.Reward1Data, (short)window.Reward2Data }, items);
        }

        [TestMethod]
        public async Task KillingTheQuarryCompletesTheHuntQuestAndItStaysDone()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 30, 71);
            await Harness.GiveQuestAsync(player, WorldData.PreyQuest);
            await using (var alice = Harness.Client(player))
            {
                await alice.EnterWorldAsync(player.Slot);
                await alice.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Prey
                    && p.VNum == WorldData.PreyVNum.ToString(CultureInfo.InvariantCulture), "the prey on the map");

                var (_, cast) = await Steps.KillAsync(alice, WorldData.Prey);

                await alice.ExpectSinceAsync<MsgiPacket>(cast, p => p.Message == Game18NConstString.QuestComplete, "the quest complete",
                    TimeSpan.FromSeconds(10));
                await alice.ExpectSinceAsync<QstiPacket>(cast, p => p.QuestSubPacket.QuestId == WorldData.PreyQuest, "the quest window updated");
            }

            await using var back = await Harness.ComeBackAsync(player);
            await using var context = Harness.Database.CreateContext();
            var held = await context.Set<CharacterQuest>().AsNoTracking()
                .Where(q => q.CharacterId == player.CharacterId && q.QuestId == WorldData.PreyQuest)
                .ToListAsync();
            Assert.AreEqual(1, held.Count);
            Assert.IsNotNull(held.Single().CompletedOn, "the quest is kept as done");
        }

        [TestMethod]
        public async Task ShowingAnNpcTheItemsItNeedsCompletesTheQuestAndTakesNothing()
        {
            var player = await Harness.AddPlayerAsync("Alice", x: WorldData.FishermanX, y: WorldData.FishermanY + 1);
            await Harness.GiveAsync(player, WorldData.Seed, WorldData.FishermanNeededSeeds);
            await Harness.GiveQuestAsync(player, WorldData.FishermanNeededQuest);
            await using var alice = await Harness.EnterAsync(player);
            var talked = alice.Mark();

            await alice.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Fisherman });

            await alice.ExpectSinceAsync<MsgiPacket>(talked, p => p.Message == Game18NConstString.QuestComplete, "the quest complete");
            Assert.IsTrue(await alice.NoneSinceAsync<IvnPacket>(talked, null, TimeSpan.FromSeconds(1)), "the seeds were taken");
        }

        [TestMethod]
        public async Task ATalkQuestHandedOutByAHandInWaitsForItsOwnTalk()
        {
            var player = await Harness.AddPlayerAsync("Bob", x: WorldData.FishermanX, y: WorldData.FishermanY + 1);
            await Harness.GiveAsync(player, WorldData.Seed, 1);
            await Harness.GiveQuestAsync(player, WorldData.FishermanHandInQuest);
            await using var bob = await Harness.EnterAsync(player);
            var talk = new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Fisherman };
            var handedIn = bob.Mark();

            await bob.SendAsync(talk);

            await bob.ExpectSinceAsync<QstlistPacket>(handedIn,
                p => p.QuestSubPackets.Any(q => q.QuestId == WorldData.FishermanTalkQuest), "the talk quest in the quest window");
            Assert.IsTrue(await bob.NoneSinceAsync<QstiPacket>(handedIn,
                p => p.QuestSubPacket?.QuestId == WorldData.FishermanTalkQuest, TimeSpan.FromSeconds(1)), "one talk ended both quests");
            var talked = bob.Mark();

            await bob.SendAsync(talk);

            await bob.ExpectSinceAsync<QstiPacket>(talked,
                p => p.QuestSubPacket?.QuestId == WorldData.FishermanTalkQuest, "the talk quest ended by its own talk");
        }
    }
}
