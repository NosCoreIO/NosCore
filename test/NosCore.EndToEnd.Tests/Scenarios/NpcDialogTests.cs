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
using NosCore.Algorithm.HpService;
using NosCore.Algorithm.MpService;
using NosCore.Algorithm.SpeedService;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class NpcDialogTests
    {
        private static NrunPacket ChangeClassTo(CharacterClassType classType) => new()
        {
            Runner = NrunRunnerType.ChangeClass, Type = (short)classType, VisualType = VisualType.Npc, VisualId = WorldData.Broker
        };

        private static Task<Player> ByTheBrokerAsync(string name, Action<Character> configure) =>
            Harness.AddPlayerAsync(name, WorldData.Town, WorldData.BrokerX, (short)(WorldData.BrokerY + 1), configure);

        private static async Task<TestClient> TalkingToTheBrokerAsync(Player player)
        {
            var client = Harness.Client(player);
            try
            {
                await client.EnterWorldAsync(player.Slot);
                await client.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Broker });
                await client.ExpectAsync<NpcReqPacket>(p => p.TargetId == WorldData.Broker, "the broker's dialog");
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }

            return client;
        }

        [TestMethod]
        public async Task AnAdventurerAtTheLevelsChangesClassAndKeepsIt()
        {
            var player = await ByTheBrokerAsync("Alice", c =>
            {
                c.Level = 15;
                c.JobLevel = 20;
            });
            await using (var alice = await TalkingToTheBrokerAsync(player))
            {
                var asked = alice.Mark();

                await alice.SendAsync(ChangeClassTo(CharacterClassType.Swordsman));

                await alice.ExpectSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.ClassChanged, "the class changed");
            }

            await using var back = await Harness.ComeBackAsync(player);
            var stored = await Harness.StoredAsync(player.CharacterId);
            Assert.AreEqual(CharacterClassType.Swordsman, stored.Class);
            Assert.AreEqual(1, stored.JobLevel, "the job level starts again");
            Assert.AreNotEqual(FactionType.Neutral, stored.Faction, "a side was joined");
            await using var context = Harness.Database.CreateContext();
            var given = await context.Set<InventoryItemInstance>().AsNoTracking()
                .Where(i => i.CharacterId == player.CharacterId && (i.Type == NoscorePocketType.Wear || i.Type == NoscorePocketType.Etc))
                .Select(i => i.ItemInstance.ItemVNum).ToListAsync();
            CollectionAssert.AreEquivalent(
                new[] { WorldData.SwordsmanSword, WorldData.SwordsmanCrossbow, WorldData.SwordsmanArmor, WorldData.CrossbowBolts }, given);
        }

        [TestMethod]
        public async Task WhatANewClassIsGivenComesAsAParcelWhenTheBagIsFull()
        {
            var player = await ByTheBrokerAsync("Alice", c =>
            {
                c.Level = 15;
                c.JobLevel = 20;
            });
            for (short slot = 0; slot < WorldData.EtcSlots; slot++)
            {
                await Harness.GiveAsync(player, WorldData.Pebble, 1, slot);
            }

            await using var alice = await TalkingToTheBrokerAsync(player);
            var asked = alice.Mark();

            await alice.SendAsync(ChangeClassTo(CharacterClassType.Swordsman));

            await alice.ExpectSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.ClassChanged, "the class changed");
            await alice.ExpectSinceAsync<ParcelPacket>(asked, p => p.ParcelAttachment is { AttachmentVNum: WorldData.CrossbowBolts },
                "the bolts in the parcel box");
        }

        [TestMethod]
        public async Task ANewClassHasItsOwnHealthManaAndSpeedAtOnce()
        {
            var player = await ByTheBrokerAsync("Dora", c =>
            {
                c.Level = 15;
                c.JobLevel = 20;
                c.Mp = 1;
            });
            await using var dora = await TalkingToTheBrokerAsync(player);
            var asked = dora.Mark();

            await dora.SendAsync(ChangeClassTo(CharacterClassType.Archer));

            var hp = (int)new HpService().GetHp(CharacterClassType.Archer, 15);
            var mp = (int)new MpService().GetMp(CharacterClassType.Archer, 15);
            await dora.ExpectSinceAsync<StatPacket>(asked, p => p.HpMaximum == hp && p.Hp == hp && p.MpMaximum == mp && p.Mp < mp,
                "the archer's maxima, with the health full and the mana as it was");
            await dora.ExpectSinceAsync<CondPacket>(asked, p => p.VisualType == VisualType.Player && p.VisualId == dora.CharacterId
                && p.Speed == new SpeedService().GetSpeed(CharacterClassType.Archer), "the archer's speed");
            await dora.ExpectSinceAsync<ScPacket>(asked, null, "the stats sent again");
        }

        [TestMethod]
        public async Task AnAdventurerBelowTheLevelsIsToldAndStaysAnAdventurer()
        {
            var player = await ByTheBrokerAsync("Bob", c =>
            {
                c.Level = 14;
                c.JobLevel = 20;
            });
            await using (var bob = await TalkingToTheBrokerAsync(player))
            {
                var asked = bob.Mark();

                await bob.SendAsync(ChangeClassTo(CharacterClassType.Archer));

                await bob.ExpectSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.CanNotChangeJobAtThisLevel, "the refusal");
                await bob.ExpectSinceAsync<SayiPacket>(asked, p => p.Type == SayColorType.Yellow
                    && p.Message == Game18NConstString.CanNotChangeJobAtThisJobLevel, "the refusal in the chat");
                Assert.IsTrue(await bob.NoneSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.ClassChanged, TimeSpan.FromSeconds(1)));
            }

            Assert.AreEqual(CharacterClassType.Adventurer, (await Harness.StoredAsync(player.CharacterId)).Class);
        }

        [TestMethod]
        [SilentRequest("n_run", "no dialog is open")]
        public async Task AButtonOfADialogThatIsNotOpenDoesNothing()
        {
            var player = await ByTheBrokerAsync("Carol", c =>
            {
                c.Level = 15;
                c.JobLevel = 20;
            });
            await using var carol = Harness.Client(player);
            await carol.EnterWorldAsync(player.Slot);
            var asked = carol.Mark();

            await carol.SendAsync(ChangeClassTo(CharacterClassType.Mage));

            Assert.IsTrue(await carol.NoneSinceAsync<MsgiPacket>(asked, null, TimeSpan.FromSeconds(1)), "the class changed without a dialog");
            Assert.AreEqual(CharacterClassType.Adventurer, (await Harness.StoredAsync(player.CharacterId)).Class);
        }

        [TestMethod]
        public async Task ThePlaceOfRevivalButtonAsksBeforeMovingIt()
        {
            var player = await ByTheBrokerAsync("Dave", _ => { });
            await using var dave = await TalkingToTheBrokerAsync(player);
            var asked = dave.Mark();
            var button = new NrunPacket
            {
                Runner = NrunRunnerType.SetPlaceOfRevival, Type = 0, VisualType = VisualType.Npc, VisualId = WorldData.Broker
            };

            await dave.SendAsync(button);

            var question = await dave.ExpectSinceAsync<QnaPacket>(asked, null, "the question");
            PacketAssert.AreEqual(button, question.YesPacket as NrunPacket ?? throw new AssertFailedException("the question carries no answer"));
            Assert.IsTrue(await dave.NoneSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.RevivalPlaceChanged, TimeSpan.FromSeconds(1)),
                "the place moved before the answer");
        }
    }
}
