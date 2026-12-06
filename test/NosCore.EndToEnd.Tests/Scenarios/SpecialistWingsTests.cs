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
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class SpecialistWingsTests
    {
        // The bar the client waits out before it asks to transform.
        private static readonly TimeSpan TransformingTime = TimeSpan.FromSeconds(5.2);

        private static UseItemPacket Use(TestClient user, short mode) => new()
        {
            VisualType = VisualType.Player, VisualId = user.CharacterId, Type = PocketType.Main, Slot = 0, Mode = mode, Parameter = 0
        };

        private static Func<IvnPacket, bool> ChangerUsedUp => packet => packet.Type == PocketType.Main
            && packet.IvnSubPackets?.Single() is { Slot: 0, VNum: 0 or -1 };

        private static async Task<Player> WithCardAsync(string name, byte upgrade)
        {
            var player = await Harness.AddPlayerAsync(name, configure: c => c.SpPoint = 10_000);
            await Harness.GiveAsync(player, new SpecialistInstance { ItemVNum = WorldData.ChefCard, Amount = 1, SpLevel = 1, Upgrade = upgrade },
                NoscorePocketType.Wear, (short)EquipmentType.Sp);
            await Harness.GiveAsync(player, WorldData.WingsChanger, 1, pocket: NoscorePocketType.Main);
            return player;
        }

        private static async Task TransformAsync(TestClient client)
        {
            await client.SendAsync(new SpTransformPacket { Type = SlPacketType.WearSp });
            await client.ExpectAsync<DelayPacket>();
            await Task.Delay(TransformingTime);
            var transformed = client.Mark();
            await client.SendAsync(new SpTransformPacket { Type = SlPacketType.WearSpAndTransform });
            await client.ExpectSinceAsync<CModePacket>(transformed, p => p.VisualId == client.CharacterId && p.Morph == WorldData.ChefLook,
                "the specialist look");
        }

        [TestMethod]
        public async Task NewWingsAreAskedForThenShownToEveryoneAndKeptOnTheCard()
        {
            var player = await WithCardAsync("Alice", upgrade: 1);
            await using (var bob = await Harness.EnterAsync("Bob", x: 82, y: 116))
            await using (var alice = Harness.Client(player))
            {
                await alice.EnterWorldAsync(player.Slot);
                await TransformAsync(alice);
                var asked = alice.Mark();

                await alice.SendAsync(Use(alice, mode: 0));

                var question = await alice.ExpectSinceAsync<QnaiPacket>(asked, null, "the question");
                Assert.AreEqual(Game18NConstString.AskChangeWings, question.Question);
                Assert.IsFalse(alice.Since<IvnPacket>(asked).Any(ChangerUsedUp), "nothing used before the answer");
                var answered = alice.Mark();
                var seen = bob.Mark();

                await alice.SendAsync(Use(alice, mode: 1));

                await bob.ExpectSinceAsync<CModePacket>(seen, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                    && p.Morph == WorldData.ChefLook && p.MorphDesign == WorldData.SpecialistWingsDesign, "Alice with her new wings");
                PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.WingsChanged },
                    await alice.ExpectSinceAsync<MsgiPacket>(answered, null, "the wings changed"));
                await alice.ExpectSinceAsync(answered, ChangerUsedUp, "the wings used up");
                await alice.ExpectSinceAsync<VbPacket>(answered, p => p.CardId == WorldData.SpecialistWingsCard && p.IsActivated,
                    "the card the wings give");

                await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);
                await carol.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                    && p.InCharacterSubPacket?.MorphUpgrade2 == WorldData.SpecialistWingsDesign, "Alice's wings to someone arriving");
            }

            await using var back = await Harness.ComeBackAsync(player);
            await using var context = Harness.Database.CreateContext();
            var card = await context.Set<SpecialistInstance>().AsNoTracking()
                .SingleAsync(i => i.CharacterId == player.CharacterId && i.ItemVNum == WorldData.ChefCard);
            Assert.AreEqual(WorldData.SpecialistWingsDesign, card.Design);
        }

        [TestMethod]
        public async Task WingsNeedATransformedSpecialist()
        {
            var player = await WithCardAsync("Alice", upgrade: 1);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            var used = alice.Mark();

            await alice.SendAsync(Use(alice, mode: 1));

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.TransformToChangeWings },
                await alice.ExpectSinceAsync<MsgiPacket>(used, null, "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync(used, ChangerUsedUp, TimeSpan.FromSeconds(1)), "the wings are kept");
        }

        [TestMethod]
        public async Task WingsNeedASpecialistOfAtLeastPlusOne()
        {
            var player = await WithCardAsync("Alice", upgrade: 0);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await TransformAsync(alice);
            var used = alice.Mark();

            await alice.SendAsync(Use(alice, mode: 1));

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.WingsOnlyFromPlusOne },
                await alice.ExpectSinceAsync<MsgiPacket>(used, null, "the refusal"));
            Assert.IsTrue(await alice.NoneSinceAsync(used, ChangerUsedUp, TimeSpan.FromSeconds(1)), "the wings are kept");
        }
    }
}
