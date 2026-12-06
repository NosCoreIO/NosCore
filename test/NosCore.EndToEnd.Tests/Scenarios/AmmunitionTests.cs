//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class AmmunitionTests
    {
        private static readonly UseSkillPacket Shoot = new()
        {
            CastId = 0, TargetVisualType = VisualType.Monster, TargetId = WorldData.SturdyMonster
        };

        private static Func<SuPacket, bool> HitBy(TestClient archer) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == archer.CharacterId
                && packet.TargetVisualType == VisualType.Monster && packet.TargetId == WorldData.SturdyMonster;

        private static Func<SayiPacket, bool> Reloaded(TestClient archer) =>
            packet => packet.VisualId == archer.CharacterId && packet.Message == Game18NConstString.ArrowsReloaded;

        // An archer by the sturdy monster, wearing a bow with the given shots left and carrying boxes of arrows.
        private static async Task<Player> ArcherAsync(string name, byte? shotsLeft, short boxes)
        {
            var player = await Harness.AddPlayerAsync(name, WorldData.Meadow, 60, 61);
            await Harness.GiveAsync(player, new WearableInstance { ItemVNum = WorldData.Bow, Amount = 1, Ammo = shotsLeft },
                NoscorePocketType.Wear, (short)EquipmentType.MainWeapon);
            if (boxes > 0)
            {
                await Harness.GiveAsync(player, WorldData.Arrows, boxes, pocket: NoscorePocketType.Main);
            }

            return player;
        }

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

        private static async Task<int> ShootAsync(TestClient archer)
        {
            var shot = archer.Mark();
            await archer.SendAsync(Shoot);
            await archer.ExpectSinceAsync(shot, HitBy(archer), "the shot");
            await archer.ExpectSinceAsync<SkillResetPacket>(shot, p => p.CastId == 0, "the bow ready again");
            return shot;
        }

        [TestMethod]
        public async Task AnEmptyBowWithNoArrowsInTheBagDoesNotShoot()
        {
            await using var alice = await EnterAsync(await ArcherAsync("Alice", 0, 0));
            var shot = alice.Mark();

            await alice.SendAsync(Shoot);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.NoAmmo },
                await alice.ExpectSinceAsync<MsgiPacket>(shot, null, "the empty bow"));
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelAutoAttack, TargetId = 0 },
                await alice.ExpectSinceAsync<CancelPacket>(shot, null, "the shot called off"));
            Assert.IsTrue(await alice.NoneSinceAsync(shot, HitBy(alice), TimeSpan.FromSeconds(1)), "the bow shot anyway");
        }

        [TestMethod]
        public async Task AnEmptyBowOpensABoxOfArrowsBeforeItShoots()
        {
            await using var bob = await EnterAsync(await ArcherAsync("Bob", 0, 2));

            var shot = await ShootAsync(bob);

            await bob.ExpectSinceAsync(shot, Reloaded(bob), "the bow reloaded");
            await bob.ExpectSinceAsync<IvnPacket>(shot, p => p.Type == PocketType.Main
                && p.IvnSubPackets?.Single() is { Slot: 0, VNum: WorldData.Arrows, RareAmount: 1 }, "one box of arrows spent");
        }

        [TestMethod]
        public async Task ABoxOfArrowsLastsAsManyShotsAsTheBowHolds()
        {
            await using var carol = await EnterAsync(await ArcherAsync("Carol", 0, 2));
            var shots = Enumerable.Range(0, WorldData.BowShots + 1).ToList();
            var marks = new int[shots.Count];

            foreach (var shot in shots)
            {
                marks[shot] = await ShootAsync(carol);
            }

            Assert.AreEqual(2, carol.Since<SayiPacket>(marks[0]).Count(Reloaded(carol)),
                "the bow was reloaded on its first shot and once it had fired all it holds");
            Assert.AreEqual(1, carol.Since<SayiPacket>(marks[^1]).Count(Reloaded(carol)), "the last shot came from a second box");
        }

        [TestMethod]
        public async Task ShotsLeftInTheBowAreKeptAcrossSessions()
        {
            var player = await ArcherAsync("Dave", 0, 2);
            await using (var dave = await EnterAsync(player))
            {
                await ShootAsync(dave);
            }

            await using var back = await Harness.ComeBackAsync(player);
            var lastShot = await ShootAsync(back);
            var emptied = await ShootAsync(back);

            Assert.AreEqual(1, back.Since<SayiPacket>(lastShot).Count(Reloaded(back)),
                "the shot left in the bow was fired without a reload, and only the next one reloaded");
            Assert.AreEqual(1, back.Since<SayiPacket>(emptied).Count(Reloaded(back)), "the bow was not reloaded once its last shot was gone");
        }
    }
}
