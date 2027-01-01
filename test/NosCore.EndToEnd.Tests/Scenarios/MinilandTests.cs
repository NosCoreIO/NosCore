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
using NodaTime;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using MapType = NosCore.Packets.Enumerations.MapType;
using UseObjPacket = NosCore.Packets.ClientPackets.Miniland.UseObjPacket;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Packets.ServerPackets.Warehouse;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class MinilandTests
    {
        private const short JoinTeam = 2;

        // A portal is refused for four seconds after arriving on a map.
        private static readonly TimeSpan PortalRest = TimeSpan.FromSeconds(4.2);

        private static Func<InfoiPacket, bool> Told(Game18NConstString message) => packet => packet.Message == message;

        private static Func<MsgiPacket, bool> Announced(Game18NConstString message) => packet => packet.Message == message;

        private static Func<AtPacket, bool> InTheMiniland(TestClient who) =>
            packet => packet is { MapId: WorldData.MinilandMap, PositionX: 5, PositionY: 8, MapType: MapType.Miniland } && packet.CharacterId == who.CharacterId;

        private static Func<AtPacket, bool> BackInTown(TestClient who) =>
            packet => packet is { MapId: WorldData.Town, PositionX: 72, PositionY: 116, MapType: MapType.Normal } && packet.CharacterId == who.CharacterId;

        private static bool IsAMove(IPacket packet) => packet is AtPacket or CMapPacket;

        private static MJoinPacket Visit(VisualType type, TestClient owner) => new() { Type = type, VisualId = owner.CharacterId };

        private static MLEditPacket SetState(MinilandState state) => new() { Type = MinilandEditType.State, Value = ((byte)state).ToString(CultureInfo.InvariantCulture) };

        private static readonly AddobjPacket StandTheBench = new() { Slot = 0, PositionX = 10, PositionY = 12 };

        private static readonly RmvobjPacket TakeTheBenchAway = new() { Slot = 0 };

        private static Func<MlobjPacket, bool> BenchStood => packet => packet is { InUse: true, Slot: 0, MlobjSubPacket: { MapX: 10, MapY: 12 } };

        private static Func<MlobjPacket, bool> BenchTakenAway => packet => packet is { InUse: false, Slot: 0 };

        private static MlobjlstSubPacket? FirstObjectIn(TestClient client, int mark) =>
            client.Since<MlobjlstPacket>(mark).Last().MlobjlstSubPacket?.FirstOrDefault();

        private static string NameOf(TestClient client) => client.Received.OfType<CInfoPacket>().First().Name ?? string.Empty;

        private static Task<Player> OwnerAsync() => Harness.AddPlayerAsync("Alice", x: 71, y: 116);

        // Minigames need a running clock to finish, and that clock is moved on its own channel.
        private const int ClockedChannel = 1;

        private static readonly TimeSpan LongEnoughToPlay = TimeSpan.FromSeconds(11);

        private static readonly AddobjPacket StandTheQuarry = new() { Slot = 0, PositionX = 10, PositionY = 12 };

        private static MinigamePacket Minigame(MinigamePacketType type, int? point = null) =>
            new() { Type = type, Id = 0, MinigameVNum = WorldData.Quarry, Point = point };

        // A quarry in the miniland pocket, and production points that no daily refresh tops up mid-scenario.
        private static async Task<Player> QuarryOwnerAsync(short durability = WorldData.QuarryDurability, Action<Character>? configure = null)
        {
            var owner = await Harness.AddPlayerAsync("Alice", x: 71, y: 116, configure: configure);
            await Harness.GiveAsync(owner, new ItemInstance { ItemVNum = WorldData.Quarry, Amount = 1, DurabilityPoint = durability },
                NoscorePocketType.Miniland);
            await GiveProductionPointsAsync(owner);
            return owner;
        }

        private static async Task GiveProductionPointsAsync(Player player)
        {
            await using var context = Harness.Database.CreateContext();
            context.Add(new Miniland
            {
                MinilandId = Guid.NewGuid(), OwnerId = player.CharacterId, State = MinilandState.Open,
                MinilandPoint = MinilandPoints, MinilandPointRefreshedAt = Instant.FromUtc(2100, 1, 1, 0, 0)
            });
            await context.SaveChangesAsync();
        }

        private const long MinilandPoints = 2000;

        private static async Task StandTheQuarryAsync(TestClient owner)
        {
            await SetStateAsync(owner, MinilandState.Lock, Game18NConstString.MinilandLocked);
            await owner.SendAsync(StandTheQuarry);
            await owner.ExpectAsync<MlobjPacket>(p => p is { InUse: true, Slot: 0 }, "the quarry where she stood it");
            await SetStateAsync(owner, MinilandState.Open, Game18NConstString.MinilandPublic);
        }

        // Starts a game on the quarry, lets it run long enough to count, and hands in the score.
        private static async Task<int> PlayAsync(TestClient player, int score)
        {
            var started = player.Mark();
            await player.SendAsync(Minigame(MinigamePacketType.Play));
            PacketAssert.AreEqual(new MloStPacket { Game = (short)MinigameType.Quarry },
                await player.ExpectSinceAsync<MloStPacket>(started, null, "the game starting"));
            await Harness.Stack.AdvanceClockAsync(ClockedChannel, LongEnoughToPlay);
            var finished = player.Mark();
            await player.SendAsync(Minigame(MinigamePacketType.ShowBoxLevels, score));
            return finished;
        }

        // The owner walks into the miniland through its portal: a portal only takes someone who
        // has moved since arriving, so she steps onto it or, standing on it already, beside it.
        private static async Task<int> GoHomeAsync(TestClient owner, short x = 70)
        {
            await Task.Delay(PortalRest);
            await owner.WalkAsync(x, 116);
            var entered = owner.Mark();
            await owner.SendAsync(new PreqPacket());
            await owner.ExpectSinceAsync(entered, InTheMiniland(owner), "the miniland");
            await owner.ExpectSinceAsync<MlobjlstPacket>(entered, null, "what stands in it");
            return entered;
        }

        private static async Task BefriendAsync(TestClient one, TestClient other)
        {
            await one.SendAsync(new FinsPacket { Type = FinsPacketType.Requested, CharacterId = other.CharacterId });
            await other.ExpectAsync<Dlgi2Packet>(p => p.YesPacket is FinsPacket { Type: FinsPacketType.Accepted } yes && yes.CharacterId == one.CharacterId,
                "the friend request");
            var accepted = one.Mark();
            await other.SendAsync(new FinsPacket { Type = FinsPacketType.Accepted, CharacterId = one.CharacterId });
            await one.ExpectSinceAsync<FinitPacket>(accepted, p => p.SubPackets?.Any(f => f?.CharacterId == other.CharacterId) == true, "the new friend");
        }

        private static async Task SetStateAsync(TestClient owner, MinilandState state, Game18NConstString announcement)
        {
            var changed = owner.Mark();
            await owner.SendAsync(SetState(state));
            await owner.ExpectSinceAsync(changed, Announced(announcement), "the state of the miniland announced");
        }

        [TestMethod]
        public async Task TheOwnerWalksIntoTheMinilandAndIsShownItsState()
        {
            await using var alice = await Harness.EnterAsync(await OwnerAsync());
            await Task.Delay(PortalRest);
            await alice.WalkAsync(70, 116);
            var entered = alice.Mark();

            await alice.SendAsync(new PreqPacket());

            await alice.ExpectSinceAsync(entered, InTheMiniland(alice), "the miniland");
            var info = await alice.ExpectSinceAsync<MlinfoPacket>(entered, null, "the miniland's state");
            Assert.AreEqual((0, 0), (info.DailyVisitCount, info.VisitCount), "the owner is no visitor");
            Assert.AreEqual(MinilandState.Open, info.MinilandState, "a new miniland is open");
        }

        [TestMethod]
        public async Task AVisitorIsShownTheOwnersMessageAsItWasWritten()
        {
            var owner = await OwnerAsync();
            await using (var context = Harness.Database.CreateContext())
            {
                context.Add(new Miniland
                {
                    MinilandId = Guid.NewGuid(), OwnerId = owner.CharacterId, State = MinilandState.Open,
                    MinilandMessage = "Come in and rest", WelcomeMusicInfo = 3800
                });
                await context.SaveChangesAsync();
            }

            await using var alice = await Harness.EnterAsync(owner);
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            await BefriendAsync(alice, bob);
            await GoHomeAsync(alice);
            var visited = bob.Mark();

            await bob.SendAsync(Visit(VisualType.Player, alice));

#pragma warning disable CS0618 // The owner's own words have no client text to send instead.
            await bob.ExpectSinceAsync<MsgPacket>(visited, p => p is { Type: MessageType.Default, Message: "Come in and rest" }, "the owner's message, spaces and all");
#pragma warning restore CS0618
        }

        [TestMethod]
        public async Task AFriendWalksIntoAnOpenMinilandAndIsCountedAsAVisitor()
        {
            await using var alice = await Harness.EnterAsync(await OwnerAsync());
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            await BefriendAsync(alice, bob);
            await GoHomeAsync(alice);
            var visited = bob.Mark();
            var seen = alice.Mark();

            await bob.SendAsync(Visit(VisualType.Player, alice));

            await bob.ExpectSinceAsync(visited, InTheMiniland(bob), "the miniland");
            var info = await bob.ExpectSinceAsync<MlInfoBrPacket>(visited, null, "whose miniland it is");
            StringAssert.StartsWith(info.Name, "Alice");
            Assert.AreEqual((1, 1), (info.DailyVisitCount, info.VisitCount), "the first visitor of the day");
            await alice.ExpectSinceAsync<InPacket>(seen, p => p.VisualType == VisualType.Player && p.VisualId == bob.CharacterId, "the visitor arriving");
        }

        [TestMethod]
        public async Task AVisitorWalksBackOutThroughThePortal()
        {
            await using var alice = await Harness.EnterAsync(await OwnerAsync());
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            await BefriendAsync(alice, bob);
            var visited = bob.Mark();
            await bob.SendAsync(Visit(VisualType.Player, alice));
            await bob.ExpectSinceAsync(visited, InTheMiniland(bob), "the miniland");
            await bob.ExpectSinceAsync<GpPacket>(visited, p => p is { SourceX: 3, SourceY: 8, PortalType: PortalType.MapPortal, IsDisabled: false }, "the way out");
            await Task.Delay(PortalRest);
            await bob.WalkAsync(4, 8);
            var left = bob.Mark();

            await bob.SendAsync(new PreqPacket());

            await bob.ExpectSinceAsync(left, BackInTown(bob), "the town he came from");
        }

        [TestMethod]
        [SilentRequest("mjoin", "the client only offers the minilands of friends")]
        public async Task AStrangerIsNotLetIntoAMiniland()
        {
            await using var alice = await Harness.EnterAsync(await OwnerAsync());
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            await GoHomeAsync(alice);
            var refused = bob.Mark();

            await bob.SendAsync(Visit(VisualType.Player, alice));

            Assert.IsTrue(await bob.NoneSinceAsync<IPacket>(refused, IsAMove, TimeSpan.FromSeconds(1)),
                "he stays where he is");
        }

        [TestMethod]
        public async Task ALockedMinilandRefusesEvenAFriend()
        {
            await using var alice = await Harness.EnterAsync(await OwnerAsync());
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            await BefriendAsync(alice, bob);
            await GoHomeAsync(alice);
            await SetStateAsync(alice, MinilandState.Lock, Game18NConstString.MinilandLocked);
            var refused = bob.Mark();

            await bob.SendAsync(Visit(VisualType.Player, alice));

            await bob.ExpectSinceAsync(refused, Told(Game18NConstString.MinilandLocked), "the refusal");
            Assert.IsFalse(bob.Since(refused).Any(IsAMove), "he stays where he is");

            await SetStateAsync(alice, MinilandState.Open, Game18NConstString.MinilandPublic);
            var visited = bob.Mark();
            await bob.SendAsync(Visit(VisualType.Player, alice));
            await bob.ExpectSinceAsync(visited, InTheMiniland(bob), "the miniland, once it is open again");
        }

        [TestMethod]
        public async Task LockingAMinilandSendsItsVisitorsBackWhereTheyCameFrom()
        {
            await using var alice = await Harness.EnterAsync(await OwnerAsync());
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            await BefriendAsync(alice, bob);
            await GoHomeAsync(alice);
            await bob.SendAsync(Visit(VisualType.Player, alice));
            await bob.ExpectAsync(InTheMiniland(bob), "the miniland");
            var sentOut = bob.Mark();

            await alice.SendAsync(SetState(MinilandState.Lock));

            await bob.ExpectSinceAsync(sentOut, BackInTown(bob), "the town he came from");
        }

        [TestMethod]
        public async Task AVisitorFromAnotherMapIsSentBackToThatMap()
        {
            await using var alice = await Harness.EnterAsync(await OwnerAsync());
            await using var bob = await Harness.EnterAsync("Bob", WorldData.Meadow, 20, 20);
            await BefriendAsync(alice, bob);
            await GoHomeAsync(alice);
            await bob.SendAsync(Visit(VisualType.Player, alice));
            await bob.ExpectAsync(InTheMiniland(bob), "the miniland");
            var sentOut = bob.Mark();

            await alice.SendAsync(SetState(MinilandState.Lock));

            await bob.ExpectSinceAsync<AtPacket>(sentOut, p => p is { MapId: WorldData.Meadow, PositionX: 20, PositionY: 20 } && p.CharacterId == bob.CharacterId,
                "the meadow he came from");
        }

        [TestMethod]
        public async Task AVisitorIsSentBackWhenTheOwnerLeavesTheWorld()
        {
            var owner = await OwnerAsync();
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            int sentOut;
            await using (var alice = await Harness.EnterAsync(owner))
            {
                await BefriendAsync(alice, bob);
                await GoHomeAsync(alice);
                await bob.SendAsync(Visit(VisualType.Player, alice));
                await bob.ExpectAsync(InTheMiniland(bob), "the miniland");
                sentOut = bob.Mark();
            }

            await bob.ExpectSinceAsync(sentOut, BackInTown(bob), "the town he came from");
        }

        // Bob keeps the owner waiting, Carol starts to leave meanwhile and is still being saved when he is done.
        [TestMethod]
        public async Task AVisitorWhoLeavesWhileTheOwnerDoesIsSavedWhole()
        {
            var bobs = await Harness.AddPlayerAsync("Bob", x: 72, y: 116);
            var carols = await Harness.AddPlayerAsync("Carol", x: 72, y: 116);
            await Harness.GiveAsync(bobs, WorldData.Pebble, 1);
            await Harness.GiveAsync(carols, WorldData.Pebble, 1);
            await using var bob = await Harness.EnterAsync(bobs);
            await using var carol = await Harness.EnterAsync(carols);
            await using var alice = await Harness.EnterAsync(await OwnerAsync());
            await BefriendAsync(alice, bob);
            await BefriendAsync(alice, carol);
            await GoHomeAsync(alice);
            foreach (var visitor in new[] { bob, carol })
            {
                await visitor.SendAsync(Visit(VisualType.Player, alice));
                await visitor.ExpectAsync(InTheMiniland(visitor), "the miniland");
            }

            foreach (var visitor in new[] { bob, carol })
            {
                await visitor.SendAsync(new MviPacket { InventoryType = PocketType.Etc, Slot = 0, Amount = 1, DestinationSlot = 5 });
                await visitor.HandledAsync();
            }

            await using (await HoldTheSaveOfAsync(carols))
            {
                await using (await HoldTheSaveOfAsync(bobs))
                {
                    await bob.LoseConnectionAsync();
                    await Task.Delay(Moment);
                    await alice.LoseConnectionAsync();
                    await Task.Delay(Moment);
                    await carol.LoseConnectionAsync();
                    await Task.Delay(Moment);
                }

                await Task.Delay(Moment);
            }

            foreach (var visitor in new[] { bobs, carols })
            {
                await using var back = await Harness.ComeBackAsync(visitor);
                Assert.IsTrue(back.Since<InvPacket>(0).Any(p => p.Type == PocketType.Etc
                    && p.IvnSubPackets?.Any(i => i is { Slot: 5, VNum: WorldData.Pebble }) == true), $"{visitor.Name}'s pebble where it was put");
            }
        }

        private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(500);

        private static Task<IAsyncDisposable> HoldTheSaveOfAsync(Player player) => Harness.HoldAsync(context => context.Set<Character>()
            .Where(c => c.CharacterId == player.CharacterId).ExecuteUpdateAsync(c => c.SetProperty(x => x.Hp, x => x.Hp)));

        [TestMethod]
        public async Task SomethingIsStoodInAMinilandOnlyWhileItIsLocked()
        {
            var owner = await OwnerAsync();
            await Harness.GiveAsync(owner, WorldData.Bench, 1, pocket: NoscorePocketType.Miniland);
            await using var alice = await Harness.EnterAsync(owner);
            var home = await GoHomeAsync(alice);
            Assert.IsTrue(FirstObjectIn(alice, home) is { Slot: 0, InUse: false, MlObjSubPacket: { MapX: 0, MapY: 0, Width: 1, Height: 1 } },
                "the bench is put away");
            var refused = alice.Mark();

            await alice.SendAsync(StandTheBench);

            await alice.ExpectSinceAsync(refused, Announced(Game18NConstString.InstallationOnlyLockMode), "the refusal");
            Assert.IsFalse(alice.Since<MlobjPacket>(refused).Any(), "nothing is stood there");
            await SetStateAsync(alice, MinilandState.Lock, Game18NConstString.MinilandLocked);
            var placed = alice.Mark();

            await alice.SendAsync(StandTheBench);

            PacketAssert.AreEqual(new MlobjPacket
            {
                InUse = true,
                Slot = 0,
                MlobjSubPacket = new MlobjSubPacket { MapX = 10, MapY = 12, Width = 1, Height = 1, Unknown = 100, DurabilityPoint = 0, IsSwitchedOn = false, IsInUse = false },
            }, await alice.ExpectSinceAsync<MlobjPacket>(placed, null, "the bench where she stood it"));
            await alice.ExpectSinceAsync<MinilandPointPacket>(placed, null, "the points of the miniland");
        }

        [TestMethod]
        public async Task WhatStandsInAMinilandIsShownToItsVisitors()
        {
            var owner = await OwnerAsync();
            await Harness.GiveAsync(owner, WorldData.Bench, 1, pocket: NoscorePocketType.Miniland);
            await using var alice = await Harness.EnterAsync(owner);
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            await BefriendAsync(alice, bob);
            await GoHomeAsync(alice);
            await SetStateAsync(alice, MinilandState.Lock, Game18NConstString.MinilandLocked);
            await alice.SendAsync(StandTheBench);
            await alice.ExpectAsync(BenchStood, "the bench where she stood it");
            await SetStateAsync(alice, MinilandState.Open, Game18NConstString.MinilandPublic);
            var visited = bob.Mark();

            await bob.SendAsync(Visit(VisualType.Player, alice));

            PacketAssert.AreEqual(new MltobjPacket { MltobjSubPacket = [new MltobjSubPacket { VNum = WorldData.Bench, Slot = 0, MapX = 10, MapY = 12 }] },
                await bob.ExpectSinceAsync<MltobjPacket>(visited, null, "what stands there"));
        }

        [TestMethod]
        public async Task SomethingIsTakenAwayOnlyWhileTheMinilandIsLocked()
        {
            var owner = await OwnerAsync();
            await Harness.GiveAsync(owner, WorldData.Bench, 1, pocket: NoscorePocketType.Miniland);
            await using var alice = await Harness.EnterAsync(owner);
            await GoHomeAsync(alice);
            await SetStateAsync(alice, MinilandState.Lock, Game18NConstString.MinilandLocked);
            await alice.SendAsync(StandTheBench);
            await alice.ExpectAsync(BenchStood, "the bench where she stood it");
            await SetStateAsync(alice, MinilandState.Open, Game18NConstString.MinilandPublic);
            var refused = alice.Mark();

            await alice.SendAsync(TakeTheBenchAway);

            await alice.ExpectSinceAsync(refused, Announced(Game18NConstString.RemoveOnlyLockMode), "the refusal");
            Assert.IsFalse(alice.Since<MlobjPacket>(refused).Any(), "the bench stays");
            await SetStateAsync(alice, MinilandState.Lock, Game18NConstString.MinilandLocked);
            var removed = alice.Mark();

            await alice.SendAsync(TakeTheBenchAway);

            await alice.ExpectSinceAsync(removed, BenchTakenAway, "the bench taken away");
        }

        [TestMethod]
        public async Task WhatStandsInAMinilandIsStillThereWhenItsOwnerComesBack()
        {
            var owner = await OwnerAsync();
            await Harness.GiveAsync(owner, WorldData.Bench, 1, pocket: NoscorePocketType.Miniland);
            await using (var alice = await Harness.EnterAsync(owner))
            {
                await GoHomeAsync(alice);
                await SetStateAsync(alice, MinilandState.Lock, Game18NConstString.MinilandLocked);
                await alice.SendAsync(StandTheBench);
                await alice.ExpectAsync(BenchStood, "the bench where she stood it");
            }

            await using var back = await Harness.ComeBackAsync(owner);
            Assert.IsTrue(FirstObjectIn(back, 0) is { Slot: 0, InUse: true, MlObjSubPacket: { MapX: 10, MapY: 12 } },
                "the bench is listed as standing before she goes home");
            var home = await GoHomeAsync(back, 71);

            Assert.IsTrue(FirstObjectIn(back, home) is { Slot: 0, InUse: true, MlObjSubPacket: { MapX: 10, MapY: 12, Width: 1, Height: 1 } },
                "the bench where she stood it");
            Assert.AreEqual(MinilandState.Lock, back.Since<MlinfoPacket>(home).Last().MinilandState, "and the miniland is still locked");
        }

        [TestMethod]
        public async Task TheRegularSaveKeepsWhatStandsInAMinilandWhileItsOwnerStaysOnline()
        {
            var owner = await OwnerAsync();
            await Harness.GiveAsync(owner, WorldData.Bench, 1, pocket: NoscorePocketType.Miniland);
            await using var alice = await Harness.EnterAsync(owner, ClockedChannel);
            await GoHomeAsync(alice);
            await SetStateAsync(alice, MinilandState.Lock, Game18NConstString.MinilandLocked);
            await alice.SendAsync(StandTheBench);
            await alice.ExpectAsync(BenchStood, "the bench where she stood it");

            await Harness.Stack.AdvanceClockAsync(ClockedChannel, TimeSpan.FromMinutes(5));

            MinilandObject? bench = null;
            await using var context = Harness.Database.CreateContext();
            for (var tries = 0; bench == null && tries < 100; tries++)
            {
                await Task.Delay(100);
                context.ChangeTracker.Clear();
                bench = context.Set<MinilandObject>().SingleOrDefault(o => o.InventoryItemInstance != null
                    && o.InventoryItemInstance.CharacterId == owner.CharacterId);
            }

            Assert.IsTrue(bench is { MapX: 10, MapY: 12 }, "the bench stored where she stood it, with her still online");
        }

        [TestMethod]
        public async Task WhatWasTakenAwayFromAMinilandStaysAwayWhenItsOwnerComesBack()
        {
            var owner = await OwnerAsync();
            await Harness.GiveAsync(owner, WorldData.Bench, 1, pocket: NoscorePocketType.Miniland);
            await using (var alice = await Harness.EnterAsync(owner))
            {
                await GoHomeAsync(alice);
                await SetStateAsync(alice, MinilandState.Lock, Game18NConstString.MinilandLocked);
                await alice.SendAsync(StandTheBench);
                await alice.ExpectAsync(BenchStood, "the bench where she stood it");
            }

            await using (var again = await Harness.ComeBackAsync(owner))
            {
                var home = await GoHomeAsync(again, 71);
                Assert.IsTrue(FirstObjectIn(again, home) is { Slot: 0, InUse: true, MlObjSubPacket: { MapX: 10, MapY: 12 } }, "the bench where she stood it");
                await SetStateAsync(again, MinilandState.Lock, Game18NConstString.MinilandLocked);
                await again.SendAsync(TakeTheBenchAway);
                await again.ExpectAsync(BenchTakenAway, "the bench taken away");
            }

            await using var back = await Harness.ComeBackAsync(owner);
            var returned = await GoHomeAsync(back);
            Assert.IsTrue(FirstObjectIn(back, returned) is { Slot: 0, InUse: false }, "the bench is put away");
        }

        [TestMethod]
        public async Task AnInvitationCostsASeedOfPowerAndLetsAStrangerIn()
        {
            var owner = await OwnerAsync();
            await Harness.GiveAsync(owner, WorldData.PowerSeed, 2);
            await using var alice = await Harness.EnterAsync(owner);
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            var bobName = NameOf(bob);
            await GoHomeAsync(alice);
            var invited = alice.Mark();

            await alice.SendAsync(new MinilandInvitePacket { CharacterName = bobName });

            var asked = await bob.ExpectAsync<Dlgi2Packet>();
            PacketAssert.AreEqual(Visit(VisualType.Player, alice), asked.YesPacket as MJoinPacket);
            PacketAssert.AreEqual(Visit(VisualType.Npc, alice), asked.NoPacket as MJoinPacket);
            Assert.AreEqual(Game18NConstString.HasInvitedToMiniland, asked.Question);
            await alice.ExpectSinceAsync<IvnPacket>(invited, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.SingleOrDefault() is { Slot: 0, VNum: WorldData.PowerSeed, RareAmount: 1 }, "the seed it cost");
            var visited = bob.Mark();

            await bob.SendAsync(Visit(VisualType.Player, alice));

            await bob.ExpectSinceAsync(visited, InTheMiniland(bob), "the miniland");
        }

        [TestMethod]
        [SilentRequest("mjoin", "the question is gone once it is answered")]
        public async Task ADeclinedInvitationLetsNobodyIn()
        {
            var owner = await OwnerAsync();
            await Harness.GiveAsync(owner, WorldData.PowerSeed, 2);
            await using var alice = await Harness.EnterAsync(owner);
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            var bobName = NameOf(bob);
            await GoHomeAsync(alice);
            await alice.SendAsync(new MinilandInvitePacket { CharacterName = bobName });
            await bob.ExpectAsync<Dlgi2Packet>();

            await bob.SendAsync(Visit(VisualType.Npc, alice));
            var late = bob.Mark();
            await bob.SendAsync(Visit(VisualType.Player, alice));

            Assert.IsTrue(await bob.NoneSinceAsync<IPacket>(late, IsAMove, TimeSpan.FromSeconds(1)),
                "he stays where he is");
        }

        [TestMethod]
        public async Task AnInvitationIsNotSentWithoutASeedOfPowerOrFromOutsideTheMiniland()
        {
            var owner = await OwnerAsync();
            await using var alice = await Harness.EnterAsync(owner);
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            var bobName = NameOf(bob);
            var asked = bob.Mark();
            var outside = alice.Mark();

            await alice.SendAsync(new MinilandInvitePacket { CharacterName = bobName });

            await alice.ExpectSinceAsync(outside, Told(Game18NConstString.InvitationOnlyPossibleInMiniland), "the refusal outside the miniland");
            await GoHomeAsync(alice);
            var seedless = alice.Mark();

            await alice.SendAsync(new MinilandInvitePacket { CharacterName = bobName });

            await alice.ExpectSinceAsync(seedless, Told(Game18NConstString.NotEnoughSeedToInvite), "the refusal without a seed");
            Assert.IsFalse(bob.Since<Dlgi2Packet>(asked).Any(), "nobody is asked");
        }

        [TestMethod]
        public async Task UsingAMinigameShowsItsScoreBands()
        {
            await using var alice = await Harness.EnterAsync(await QuarryOwnerAsync());
            await GoHomeAsync(alice);
            await StandTheQuarryAsync(alice);
            var used = alice.Mark();

            await alice.SendAsync(new UseObjPacket(NameOf(alice)) { Slot = 0 });

            PacketAssert.AreEqual(new MloInfoPacket
            {
                IsOwner = true,
                ObjectVNum = WorldData.Quarry,
                Slot = 0,
                MinilandPoints = MinilandPoints,
                LawDurability = false,
                IsFull = false,
                MinigamePoints =
                [
                    new MloInfoPacketSubPacket { MinimumPoints = 0, MaximumPoints = 999 },
                    new MloInfoPacketSubPacket { MinimumPoints = 1000, MaximumPoints = 1999 },
                    new MloInfoPacketSubPacket { MinimumPoints = 2000, MaximumPoints = 2999 },
                ],
            }, await alice.ExpectSinceAsync<MloInfoPacket>(used, null, "the quarry's score bands"));
        }

        [TestMethod]
        public async Task UsingTheChestInTheMinilandOpensTheWarehouse()
        {
            var owner = await OwnerAsync();
            await Harness.GiveAsync(owner, WorldData.Chest, 1, pocket: NoscorePocketType.Miniland);
            await using var alice = await Harness.EnterAsync(owner);
            await GoHomeAsync(alice);
            await SetStateAsync(alice, MinilandState.Lock, Game18NConstString.MinilandLocked);
            await alice.SendAsync(StandTheBench);
            await alice.ExpectAsync<MlobjPacket>(p => p is { InUse: true, Slot: 0 }, "the chest where she stood it");
            var used = alice.Mark();

            await alice.SendAsync(new UseObjPacket(NameOf(alice)) { Slot = 0 });

            var warehouse = await alice.ExpectSinceAsync<StashAllPacket>(used, null, "the opened warehouse");
            Assert.AreEqual(WorldData.ChestSlots, warehouse.WarehouseSize, "as many slots as the chest has points");
        }

        [TestMethod]
        public async Task AScoreEarnsItsRewardForProductionPointsAndDurability()
        {
            await using var alice = await Harness.EnterAsync(await QuarryOwnerAsync(), ClockedChannel);
            await GoHomeAsync(alice);
            await StandTheQuarryAsync(alice);

            var finished = await PlayAsync(alice, 2500);

            PacketAssert.AreEqual(new MloLvPacket { Level = 1 }, await alice.ExpectSinceAsync<MloLvPacket>(finished, null, "the reward level reached"));
            var claimed = alice.Mark();

            await alice.SendAsync(Minigame(MinigamePacketType.SelectGift, 1));

            PacketAssert.AreEqual(new MloRwPacket { VNum = WorldData.Pebble, Amount = WorldData.QuarryPebbles },
                await alice.ExpectSinceAsync<MloRwPacket>(claimed, null, "the reward"));
            await alice.ExpectSinceAsync<IvnPacket>(claimed, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.SingleOrDefault() is { VNum: WorldData.Pebble, RareAmount: WorldData.QuarryPebbles }, "the pebbles in her bag");
            var shown = alice.Mark();

            await alice.SendAsync(Minigame(MinigamePacketType.ShowManagement));

            PacketAssert.AreEqual(new MloMgPacket
            {
                MinigameVNum = WorldData.Quarry,
                MinilandPoint = MinilandPoints - 100,
                Unknown1 = 0,
                Unknown2 = 0,
                DurabilityPoint = WorldData.QuarryDurability - 15,
                MinilandObjectPoint = WorldData.QuarryDurability,
            }, await alice.ExpectSinceAsync<MloMgPacket>(shown, null, "the quarry after one reward"));
        }

        [TestMethod]
        [SilentRequest("mg", "the window only offers the levels reached")]
        public async Task ARewardAboveTheLevelReachedIsRefused()
        {
            await using var alice = await Harness.EnterAsync(await QuarryOwnerAsync(), ClockedChannel);
            await GoHomeAsync(alice);
            await StandTheQuarryAsync(alice);
            var finished = await PlayAsync(alice, 1500);
            PacketAssert.AreEqual(new MloLvPacket { Level = 0 }, await alice.ExpectSinceAsync<MloLvPacket>(finished, null, "the reward level reached"));
            var claimed = alice.Mark();

            await alice.SendAsync(Minigame(MinigamePacketType.SelectGift, 1));

            Assert.IsTrue(await alice.NoneSinceAsync<MloRwPacket>(claimed, null, TimeSpan.FromSeconds(1)), "no reward above the level reached");
        }

        [TestMethod]
        public async Task AWornOutMinigameCannotBePlayedUntilItIsRefilled()
        {
            await using var alice = await Harness.EnterAsync(await QuarryOwnerAsync(0, c => c.Gold = 1000));
            await GoHomeAsync(alice);
            await StandTheQuarryAsync(alice);
            var refused = alice.Mark();

            await alice.SendAsync(Minigame(MinigamePacketType.Play));

            await alice.ExpectSinceAsync<SayiPacket>(refused, p => p is { Type: SayColorType.Red, Message: Game18NConstString.NeedToRestoreDurability }
                && p.VisualId == alice.CharacterId, "the refusal");
            Assert.IsFalse(alice.Since<MloStPacket>(refused).Any(), "no game starts");
            var refilled = alice.Mark();

            await alice.SendAsync(Minigame(MinigamePacketType.Refill, 500));

            await alice.ExpectSinceAsync<InfoiPacket>(refilled, p => p.Message == Game18NConstString.ToppedUpPoints, "the durability topped up");
            await alice.ExpectSinceAsync<GoldPacket>(refilled, p => p.Gold == 500, "the gold it cost");
            Assert.AreEqual(5, (await alice.ExpectSinceAsync<MloMgPacket>(refilled, null, "the quarry refilled")).DurabilityPoint);
            var started = alice.Mark();

            await alice.SendAsync(Minigame(MinigamePacketType.Play));

            await alice.ExpectSinceAsync<MloStPacket>(started, null, "the game starting");
        }

        [TestMethod]
        public async Task AVisitorsRewardLeavesABoxForTheOwner()
        {
            await using var alice = await Harness.EnterAsync(await QuarryOwnerAsync(), ClockedChannel);
            var visitor = await Harness.AddPlayerAsync("Bob", x: 72, y: 116);
            await GiveProductionPointsAsync(visitor);
            await using var bob = await Harness.EnterAsync(visitor, ClockedChannel);
            await BefriendAsync(alice, bob);
            await GoHomeAsync(alice);
            await StandTheQuarryAsync(alice);
            await bob.SendAsync(Visit(VisualType.Player, alice));
            await bob.ExpectAsync(InTheMiniland(bob), "the miniland");
            var finished = await PlayAsync(bob, 1500);
            await bob.ExpectSinceAsync<MloLvPacket>(finished, p => p.Level == 0, "the reward level reached");
            var claimed = bob.Mark();
            await bob.SendAsync(Minigame(MinigamePacketType.SelectGift, 0));
            PacketAssert.AreEqual(new MloRwPacket { VNum = WorldData.Seed, Amount = WorldData.QuarrySeeds },
                await bob.ExpectSinceAsync<MloRwPacket>(claimed, null, "his reward"));
            var shown = alice.Mark();

            await alice.SendAsync(Minigame(MinigamePacketType.ShowGifts));

            var gifts = await alice.ExpectSinceAsync<MloPmgPacket>(shown, null, "the boxes visitors left");
            PacketAssert.AreEqual(new MloPmgSubPacket { BoxVNum = WorldData.QuarryBox, BoxAmount = 1 }, gifts.MloPmgSubPackets?.FirstOrDefault());
            Assert.AreEqual(MinilandPoints, gifts.MinilandPoint, "the visitor spent his own production points");
        }

        [TestMethod]
        public async Task TheRegularSaveKeepsAVisitorsBoxWhileTheOwnerStaysOnline()
        {
            var owner = await QuarryOwnerAsync();
            await using var alice = await Harness.EnterAsync(owner, ClockedChannel);
            var visitor = await Harness.AddPlayerAsync("Bob", x: 72, y: 116);
            await GiveProductionPointsAsync(visitor);
            await using var bob = await Harness.EnterAsync(visitor, ClockedChannel);
            await BefriendAsync(alice, bob);
            await GoHomeAsync(alice);
            await StandTheQuarryAsync(alice);
            await bob.SendAsync(Visit(VisualType.Player, alice));
            await bob.ExpectAsync(InTheMiniland(bob), "the miniland");
            var finished = await PlayAsync(bob, 1500);
            await bob.ExpectSinceAsync<MloLvPacket>(finished, p => p.Level == 0, "the reward level reached");
            var claimed = bob.Mark();
            await bob.SendAsync(Minigame(MinigamePacketType.SelectGift, 0));
            await bob.ExpectSinceAsync<MloRwPacket>(claimed, null, "his reward");

            await Harness.Stack.AdvanceClockAsync(ClockedChannel, TimeSpan.FromMinutes(5));

            MinilandObject? quarry = null;
            await using var context = Harness.Database.CreateContext();
            for (var tries = 0; quarry?.Level1BoxAmount != 1 && tries < 100; tries++)
            {
                await Task.Delay(100);
                context.ChangeTracker.Clear();
                quarry = context.Set<MinilandObject>().SingleOrDefault(o => o.InventoryItemInstance != null
                    && o.InventoryItemInstance.CharacterId == owner.CharacterId);
            }

            Assert.IsTrue(quarry is { Level1BoxAmount: 1 }, "the box Bob left stored, with her still online");
        }

        [TestMethod]
        [SilentRequest("mg", "only the owner sees the button")]
        public async Task OnlyTheOwnerManagesAMinigame()
        {
            await using var alice = await Harness.EnterAsync(await QuarryOwnerAsync());
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            await BefriendAsync(alice, bob);
            await GoHomeAsync(alice);
            await StandTheQuarryAsync(alice);
            await bob.SendAsync(Visit(VisualType.Player, alice));
            await bob.ExpectAsync(InTheMiniland(bob), "the miniland");
            var asked = bob.Mark();

            await bob.SendAsync(Minigame(MinigamePacketType.ShowManagement));

            Assert.IsTrue(await bob.NoneSinceAsync<MloMgPacket>(asked, null, TimeSpan.FromSeconds(1)), "a visitor is not shown the management window");
        }

        [TestMethod]
        public async Task TheOwnersNewMessageGreetsTheNextVisitor()
        {
            await using var alice = await Harness.EnterAsync(await OwnerAsync());
            await using var bob = await Harness.EnterAsync("Bob", x: 72, y: 116);
            await BefriendAsync(alice, bob);
            await GoHomeAsync(alice);
            var edited = alice.Mark();

            await alice.SendAsync(new MLEditPacket { Type = MinilandEditType.Intro, Value = "Greetings" });

            PacketAssert.AreEqual(new MlintroPacket { Intro = "Greetings" }, await alice.ExpectSinceAsync<MlintroPacket>(edited, null, "the new message"));
            await alice.ExpectSinceAsync(edited, Told(Game18NConstString.MinilandChanged), "the change confirmed");
            var visited = bob.Mark();

            await bob.SendAsync(Visit(VisualType.Player, alice));

#pragma warning disable CS0618 // The owner's own words have no client text to send instead.
            await bob.ExpectSinceAsync<MsgPacket>(visited, p => p is { Type: MessageType.Default, Message: "Greetings" }, "the owner's new message");
#pragma warning restore CS0618
        }

        [TestMethod]
        public async Task OpeningALargeBatchOfBoxesGivesEveryItemTheyDrew()
        {
            const byte boxes = 200;
            var owner = await QuarryOwnerAsync();
            await Harness.InstallAsync(owner, WorldData.Quarry, 10, 12, level1Boxes: boxes);
            await using var alice = await Harness.EnterAsync(owner);
            await GoHomeAsync(alice);
            var opened = alice.Mark();

            await alice.SendAsync(Minigame(MinigamePacketType.OpenGiftBatch, 0));

            var gifts = await alice.ExpectSinceAsync<MloPmgPacket>(opened, null, "the opened boxes");
            Assert.IsTrue(gifts.MloPmgSubPackets?.Any(gift => gift is { BoxVNum: WorldData.Seed, BoxAmount: boxes * WorldData.QuarrySeeds }) == true,
                "every seed the boxes drew");
            await alice.ExpectSinceAsync<IvnPacket>(opened, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Any(item => item is { VNum: WorldData.Seed, RareAmount: boxes * WorldData.QuarrySeeds }) == true, "the seeds in her bag");
        }

        [TestMethod]
        public async Task TheBusyPoseEndsWhenTheGameStops()
        {
            await using var alice = await Harness.EnterAsync(await QuarryOwnerAsync(), ClockedChannel);
            await GoHomeAsync(alice);
            await StandTheQuarryAsync(alice);
            await PlayAsync(alice, 1500);
            var stopped = alice.Mark();

            await alice.SendAsync(Minigame(MinigamePacketType.BroadcastEffect));

            var poseEnded = new GuriPacket
            {
                Type = GuriPacketType.CharacterAnimation, Argument = (uint)VisualType.Player, EntityId = alice.CharacterId, Value = 0, SecondValue = 0
            };
            PacketAssert.AreEqual((GuriPacket)Wire.Deserialize(Wire.Serialize(poseEnded)), await alice.ExpectSinceAsync<GuriPacket>(stopped, p => p.Type == GuriPacketType.CharacterAnimation, "the pose ended"));
        }

        [TestMethod]
        public async Task APetJoiningTheTeamAtHomeTakesThePlaceOfTheOneFollowing()
        {
            var player = await OwnerAsync();
            await Harness.GivePetAsync(player);
            await Harness.GivePetAsync(player, inTeam: false);
            await using var alice = await Harness.EnterAsync(player);
            var first = (await alice.ExpectSinceAsync<ScpPacket>(0, p => p.PetId == 0, "her first pet")).TransportId;
            var second = (await alice.ExpectSinceAsync<ScpPacket>(0, p => p.PetId == 1, "her second pet")).TransportId;
            await GoHomeAsync(alice);
            var swapped = alice.Mark();

            await alice.SendAsync(new NrunPacket
            {
                Runner = NrunRunnerType.PetManagement, Type = JoinTeam, VisualType = VisualType.Monster, VisualId = second
            });

            await alice.ExpectSinceAsync<PinitPacket>(swapped, p => p.PinitSubPackets?.Any(m => m?.VisualId == second) == true
                && p.PinitSubPackets.All(m => m?.VisualId != first), "the second pet in her team in place of the first");
        }
    }
}
