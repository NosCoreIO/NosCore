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
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Packets.ClientPackets.Movement;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class MountTests
    {
        private const int Boosted = WorldData.SteedSpeed + WorldData.SteedBoost;

        // The bar the client waits out before it asks to be put on the mount.
        private static readonly TimeSpan MountingTime = TimeSpan.FromSeconds(3.2);

        private static Func<BfPacket, bool> Buff(TestClient rider, short card, int deciseconds) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == rider.CharacterId
                && packet.Buff is { ChargeValue: 0 } buff && buff.BuffId == card && buff.Duration == deciseconds;

        private static Func<CondPacket, bool> Riding(TestClient rider, int speed) =>
            packet => packet.VisualType == VisualType.Player && packet.VisualId == rider.CharacterId
                && !packet.NoAttack && !packet.NoMove && packet.Speed == speed;

        private static UseItemPacket Use(TestClient user, PocketType pocket, short mode = 0) => new()
        {
            VisualType = VisualType.Player,
            VisualId = user.CharacterId,
            Type = pocket,
            Slot = 0,
            Mode = mode,
            Parameter = 0,
        };

        [TestMethod]
        public async Task ABoosterGivesTheMountsBuffAtOnceAndItsOtherOneWhenTheBoostRunsOut()
        {
            await using var alice = await RiderAsync("Alice", boosters: 2);
            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);
            await MountAsync(alice);
            await bob.ExpectAsync<CModePacket>(p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.Morph == WorldData.SteedLook, "Alice on her mount");

            var used = alice.Mark();
            var seen = bob.Mark();
            await alice.SendAsync(Use(alice, PocketType.Main));

            await bob.ExpectSinceAsync(seen, Buff(alice, WorldData.BoostCard, WorldData.SteedBoostSeconds * 10), "the boost");
            await bob.ExpectSinceAsync(seen, Buff(alice, WorldData.SteedStartCard, WorldData.SteedCardTime), "the buff a booster gives on this mount");
            await alice.ExpectSinceAsync(used, Riding(alice, Boosted), "the boosted speed");
            await alice.ExpectSinceAsync<IvnPacket>(used, p => p.Type == PocketType.Main
                && p.IvnSubPackets?.Single() is { Slot: 0 } item && item.VNum == WorldData.Booster && item.RareAmount == 1, "one booster left");
            Assert.IsTrue(await bob.NoneSinceAsync(seen, Buff(alice, WorldData.SteedEndCard, WorldData.SteedCardTime), TimeSpan.FromSeconds(1)),
                "nothing more while the boost lasts");

            await bob.ExpectSinceAsync(seen, Buff(alice, WorldData.BoostCard, 0), "the boost running out");
            await bob.ExpectSinceAsync(seen, Buff(alice, WorldData.SteedEndCard, WorldData.SteedCardTime), "the buff the boost leaves behind");
            await alice.ExpectSinceAsync(used, Riding(alice, WorldData.SteedSpeed), "the mount's own speed again");
        }

        [TestMethod]
        public async Task ABoosterOnAMountThatRestoresHpHealsItsRiderByTheLevel()
        {
            await using var alice = await RiderAsync("Alice", boosters: 1, configure: c => c.Hp = 100);
            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);
            await MountAsync(alice);

            var seen = bob.Mark();
            await alice.SendAsync(Use(alice, PocketType.Main));

            await bob.ExpectSinceAsync<RcPacket>(seen, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.HealAmount == WorldData.SteedHpPerLevel && p.Unknown == 0, "the HP given back");
        }

        [TestMethod]
        public async Task BystandersSeeTheRiderGetOnAndOffTheMount()
        {
            await using var alice = await RiderAsync("Alice", boosters: 0);
            await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);
            var walking = alice.Received.OfType<CondPacket>().Last().Speed;

            var seen = bob.Mark();
            await MountAsync(alice);

            await bob.ExpectSinceAsync<CModePacket>(seen, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.Morph == WorldData.SteedLook, "Alice on her mount");
            var off = alice.Mark();
            seen = bob.Mark();

            await alice.SendAsync(Use(alice, PocketType.Mount));

            await bob.ExpectSinceAsync<CModePacket>(seen, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.Morph == 0, "Alice on foot");
            await alice.ExpectSinceAsync(off, Riding(alice, walking), "the walking speed again");
        }

        [TestMethod]
        public async Task SomeoneArrivingSeesTheRiderOnTheMount()
        {
            await using var alice = await RiderAsync("Alice", boosters: 0);
            await MountAsync(alice);

            await using var carol = await Harness.EnterAsync("Carol", x: 82, y: 116);

            await carol.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.InCharacterSubPacket?.Morph == WorldData.SteedLook, "Alice on her mount");
        }

        [TestMethod]
        public async Task AskingToRideBeforeTheBarRunsOutLeavesTheRiderOnFoot()
        {
            await using var alice = await RiderAsync("Alice", boosters: 0);
            var asked = alice.Mark();

            await alice.SendAsync(Use(alice, PocketType.Mount));
            await alice.ExpectSinceAsync<DelayPacket>(asked, null, "the mounting bar");
            await alice.SendAsync(Use(alice, PocketType.Mount, mode: 2));

            Assert.IsTrue(await alice.NoneSinceAsync(asked, Riding(alice, WorldData.SteedSpeed), TimeSpan.FromSeconds(1)),
                "still on foot");
        }

        [TestMethod]
        public async Task AMealIsRefusedOnAMountAndKeptInTheBag()
        {
            await using var alice = await RiderAsync("Alice", boosters: 0, meals: 2);
            await MountAsync(alice);
            var eaten = alice.Mark();

            await alice.SendAsync(Use(alice, PocketType.Etc));

            await alice.ExpectSinceAsync<MsgiPacket>(eaten, p => p.Type == MessageType.Default
                && p.Message == Game18NConstString.CantUseInVehicle, "the line saying it can't be done on a mount");
            Assert.IsTrue(await alice.NoneSinceAsync<RestPacket>(eaten, null, TimeSpan.FromSeconds(1)), "the rider does not sit down");
            Assert.IsTrue(await alice.NoneSinceAsync<IvnPacket>(eaten, p => p.Type == PocketType.Etc, TimeSpan.Zero), "the meal stays in the bag");
        }

        [TestMethod]
        public async Task AMealOnFootSitsTheCharacterDownAndIsEaten()
        {
            await using var alice = await RiderAsync("Alice", boosters: 0, meals: 2);
            var eaten = alice.Mark();

            await alice.SendAsync(Use(alice, PocketType.Etc));

            await alice.ExpectSinceAsync<RestPacket>(eaten, p => p.VisualType == VisualType.Player && p.VisualId == alice.CharacterId
                && p.IsSitting, "Alice sitting down to eat");
            await alice.ExpectSinceAsync<IvnPacket>(eaten, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Single() is { Slot: 0 } item && item.VNum == WorldData.Kebab && item.RareAmount == 1, "one meal left");
        }

        private static async Task<TestClient> RiderAsync(string name, short boosters, Action<Character>? configure = null, short meals = 0)
        {
            var player = await Harness.AddPlayerAsync(name, configure: configure);
            await Harness.GiveAsync(player, WorldData.Steed, 1, pocket: NoscorePocketType.Mount);
            if (boosters > 0)
            {
                await Harness.GiveAsync(player, WorldData.Booster, boosters, pocket: NoscorePocketType.Main);
            }

            if (meals > 0)
            {
                await Harness.GiveAsync(player, WorldData.Kebab, meals, pocket: NoscorePocketType.Etc);
            }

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

        private static async Task MountAsync(TestClient rider)
        {
            await rider.SendAsync(Use(rider, PocketType.Mount));
            await rider.ExpectAsync<DelayPacket>();
            await Task.Delay(MountingTime);
            await rider.SendAsync(Use(rider, PocketType.Mount, mode: 2));
            await rider.ExpectAsync(Riding(rider, WorldData.SteedSpeed), "the mount's speed");
        }

        [TestMethod]
        public async Task AWalkSentAtTheMountsSpeedJustAfterGettingOffIsAccepted()
        {
            await using var alice = await RiderAsync("Alice", boosters: 0);
            await MountAsync(alice);
            var walked = alice.Mark();

            await alice.SendAsync(AtSpeed(81, 116, WorldData.SteedSpeed));
            await alice.SendAsync(Use(alice, PocketType.Mount));
            await alice.ExpectSinceAsync<CondPacket>(walked, p => p.VisualId == alice.CharacterId && p.Speed < WorldData.SteedSpeed,
                "the walking speed again");
            await alice.SendAsync(AtSpeed(82, 116, WorldData.SteedSpeed));
            await alice.HandledAsync();

            Assert.IsTrue(await alice.NoneSinceAsync<TpPacket>(walked, p => p.VisualId == alice.CharacterId, TimeSpan.FromSeconds(1)),
                "neither walk is sent back");
        }

        private static WalkPacket AtSpeed(short x, short y, short speed) => new()
        {
            XCoordinate = x, YCoordinate = y, CheckSum = (byte)((x + y) % 3 % 2), Speed = speed,
        };
    }
}
