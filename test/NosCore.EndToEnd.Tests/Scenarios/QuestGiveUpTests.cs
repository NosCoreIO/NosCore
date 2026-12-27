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
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class QuestGiveUpTests
    {
        private static Func<QstlistPacket, bool> Listing(short questId) =>
            packet => packet.QuestSubPackets.Any(q => q.QuestId == questId);

        private static async Task<bool> StoredAsync(long characterId, short questId)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<CharacterQuest>().AsNoTracking().AnyAsync(q => q.CharacterId == characterId && q.QuestId == questId);
        }

        [TestMethod]
        public async Task AQuestGivenUpIsGoneAfterComingBack()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GiveQuestAsync(player, WorldData.PreyQuest);
            var alice = Harness.Client(player);
            QuestSubPacket held;
            try
            {
                await alice.EnterWorldAsync(player.Slot);
                var list = await alice.ExpectSinceAsync(0, Listing(WorldData.PreyQuest), "the quest in the quest window");
                held = list.QuestSubPackets.Single(q => q.QuestId == WorldData.PreyQuest);

                await alice.SendAsync(new QtPacket { Type = QuestActionType.GiveUp, Data = held.QuestSlot });
                await alice.ExpectAsync<MsgiPacket>(p => p.Message == Game18NConstString.QuestCancelled, "the quest given up");
                var after = await alice.ExpectAsync<QstlistPacket>(null, "the quest window without it");
                Assert.IsFalse(after.QuestSubPackets.Any(q => q.QuestId == WorldData.PreyQuest));
            }
            finally
            {
                await alice.DisposeAsync();
            }

            await using var back = await Harness.ComeBackAsync(player);
            var listed = await back.ExpectSinceAsync<QstlistPacket>(0, null, "the quest window");
            Assert.IsFalse(listed.QuestSubPackets.Any(q => q.QuestId == WorldData.PreyQuest), "the quest is no longer listed");
            Assert.IsFalse(await StoredAsync(player.CharacterId, WorldData.PreyQuest), "nor kept");
        }

        [TestMethod]
        [SilentRequest("qt", "the quest window has nothing in the slot")]
        public async Task GivingUpAnEmptySlotKeepsTheQuest()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await Harness.GiveQuestAsync(player, WorldData.PreyQuest);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var list = await alice.ExpectSinceAsync(0, Listing(WorldData.PreyQuest), "the quest in the quest window");
            var slot = list.QuestSubPackets.Single(q => q.QuestId == WorldData.PreyQuest).QuestSlot;
            var mark = alice.Mark();

            await alice.SendAsync(new QtPacket { Type = QuestActionType.GiveUp, Data = slot + 1 });

            Assert.IsTrue(await alice.NoneSinceAsync<MsgiPacket>(mark, p => p.Message == Game18NConstString.QuestCancelled, TimeSpan.FromSeconds(1)), "nothing is given up");
            Assert.IsTrue(await StoredAsync(player.CharacterId, WorldData.PreyQuest));
        }
    }
}
