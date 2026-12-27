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
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using StoredTitle = NosCore.Database.Entities.Title;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class TitleTests
    {
        private static Func<TitleInfoPacket, bool> TitlesOf(TestClient who) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == who.CharacterId;

        private static async Task<StoredTitle[]> StoredAsync(long characterId)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<StoredTitle>().AsNoTracking().Where(t => t.CharacterId == characterId).ToArrayAsync();
        }

        private static async Task<TestClient> WithTitlesAsync(Player player, params short[] titles)
        {
            for (var slot = 0; slot < titles.Length; slot++)
            {
                await Harness.GiveAsync(player, titles[slot], 1, (short)slot, NoscorePocketType.Main);
            }

            var client = Harness.Client(player);
            try
            {
                await client.EnterWorldAsync(player.Slot);
                for (var slot = 0; slot < titles.Length; slot++)
                {
                    var learnt = client.Mark();
                    await client.SendAsync(new UseItemPacket
                    {
                        VisualType = VisualType.Player, VisualId = client.CharacterId, Type = PocketType.Main, Slot = (short)slot
                    });
                    var asked = await client.ExpectSinceAsync<QnaiPacket>(learnt, p => p.Question == Game18NConstString.AskAddTitle, "the add-title question");
                    await client.SendAsync(asked.YesPacket ?? throw new AssertFailedException("the question carries no answer"));
                    await client.ExpectSinceAsync<TitlePacket>(learnt, p => p.Data?.Count == slot + 1, "the learnt title");
                    await client.ExpectSinceAsync<IvnPacket>(learnt, p => p.IvnSubPackets?.Any(i => i.Slot == slot && i.VNum == 0) == true,
                        "the used title gone from the bag");
                }
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }

            return client;
        }

        [TestMethod]
        public async Task UsingATitleTeachesIt()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var alice = await WithTitlesAsync(player, WorldData.Title);

            await alice.ExpectAsync<InfoiPacket>(p => p.Message == Game18NConstString.AddedNewTitle, "the new title notice");
        }

        [TestMethod]
        public async Task AShownTitleIsSeenByOthersAndKept()
        {
            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);
            var player = await Harness.AddPlayerAsync("Alice", x: 80, y: 116);
            await using (var alice = await WithTitlesAsync(player, WorldData.Title))
            {
                var shown = bob.Mark();
                await alice.SendAsync(new TitEqPacket { Mode = TitEqPacketType.ToggleVisibility, TitleId = WorldData.Title });

                var seen = await bob.ExpectSinceAsync(shown, TitlesOf(alice), "Alice's titles");
                Assert.AreEqual((WorldData.Title, (short)0), (seen.VisibleTitle, seen.EffectiveTitle));
            }

            await using var back = await Harness.ComeBackAsync(player);
            var stored = (await StoredAsync(player.CharacterId)).Single();
            Assert.AreEqual((WorldData.Title, true, false), (stored.TitleType, stored.Visible, stored.Active));
        }

        [TestMethod]
        public async Task ShowingAnotherTitleHidesTheFirst()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var alice = await WithTitlesAsync(player, WorldData.Title, WorldData.OtherTitle);
            await alice.SendAsync(new TitEqPacket { Mode = TitEqPacketType.ToggleVisibility, TitleId = WorldData.Title });
            await alice.ExpectAsync<TitleInfoPacket>(p => p.VisibleTitle == WorldData.Title, "the first title shown");

            await alice.SendAsync(new TitEqPacket { Mode = TitEqPacketType.ToggleVisibility, TitleId = WorldData.OtherTitle });
            await alice.ExpectAsync<TitleInfoPacket>(p => p.VisibleTitle == WorldData.OtherTitle, "the other title shown instead");

            await alice.SendAsync(new TitEqPacket { Mode = TitEqPacketType.ToggleVisibility, TitleId = WorldData.OtherTitle });
            await alice.ExpectAsync<TitleInfoPacket>(p => p.VisibleTitle == 0, "no title shown");
        }

        [TestMethod]
        public async Task ATitlesEffectIsSwitchedOnApartFromWhatIsShown()
        {
            var player = await Harness.AddPlayerAsync("Alice");
            await using var alice = await WithTitlesAsync(player, WorldData.Title, WorldData.OtherTitle);
            await alice.SendAsync(new TitEqPacket { Mode = TitEqPacketType.ToggleVisibility, TitleId = WorldData.Title });
            await alice.ExpectAsync<TitleInfoPacket>(p => p.VisibleTitle == WorldData.Title, "the first title shown");
            var switched = alice.Mark();

            await alice.SendAsync(new TitEqPacket { Mode = TitEqPacketType.ToggleEffect, TitleId = WorldData.OtherTitle });

            await alice.ExpectSinceAsync<InfoiPacket>(switched, p => p.Message == Game18NConstString.TitleEffectChangedOrDeactivated, "the effect notice");
            var titles = await alice.ExpectSinceAsync(switched, TitlesOf(alice), "Alice's titles");
            Assert.AreEqual((WorldData.Title, WorldData.OtherTitle), (titles.VisibleTitle, titles.EffectiveTitle));
        }

        [TestMethod]
        [SilentRequest("tit_eq", "the window does not list the title")]
        public async Task ATitleNotLearntCannotBeShown()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            var shown = alice.Mark();

            await alice.SendAsync(new TitEqPacket { Mode = TitEqPacketType.ToggleVisibility, TitleId = WorldData.Title });

            Assert.IsTrue(await alice.NoneSinceAsync<TitleInfoPacket>(shown, null, TimeSpan.FromSeconds(1)));
        }
    }
}
