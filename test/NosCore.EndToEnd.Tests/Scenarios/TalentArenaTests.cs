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
using NosCore.Data.Enumerations.Event;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using EventPacket = NosCore.Data.CommandPackets.EventPacket;
using NosCore.Data.CommandPackets;
using NosCore.Packets.ServerPackets.Battle;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // Players register alone at the arena's registrar while the Arena of Talents is open, and are then
    // searched teammates of their level for.
    [TestClass]
    public class TalentArenaTests
    {
        private const short SearchSeconds = 300;
        private const int CallEffect = 4432;

        private static async Task<TestClient> InTheOpenArenaAsync(string name)
        {
            var client = await ArenaTests.InTheArenaAsync(name, AuthorityType.GameMaster);
            await client.SendAsync(new EventPacket { EventType = EventType.TalentArena });
            return client;
        }

        [TestMethod]
        public async Task RegisteringAloneStartsTheSearchForTeammates()
        {
            await using var alice = await InTheOpenArenaAsync("Alice");
            var registering = alice.Mark();

            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);

            PacketAssert.AreEqual(new BSInfoPacket
            {
                Mode = BsInfoMode.Open,
                Title = BscPacketType.TalentArena,
                Time = SearchSeconds,
                Text = BsInfoText.SearchTeammates,
            }, await alice.ExpectSinceAsync<BSInfoPacket>(registering, null, "the search window"));
        }

        [TestMethod]
        public async Task CancellingTheSearchClosesItsWindow()
        {
            await using var alice = await InTheOpenArenaAsync("Alice");
            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);
            await alice.ExpectAsync<BSInfoPacket>(p => p.Mode == BsInfoMode.Open, "the search window");
            var cancelling = alice.Mark();

            await alice.SendAsync(new BscPacket { Type = BscPacketType.TalentArena, Option = 0 });

            PacketAssert.AreEqual(new BSInfoPacket
            {
                Mode = BsInfoMode.Close,
                Title = BscPacketType.TalentArena,
                Time = 0,
                Text = BsInfoText.WaitForEntry,
            }, await alice.ExpectSinceAsync<BSInfoPacket>(cancelling, null, "the search window closed"));
        }

        [TestMethod]
        public async Task ACancelledPlayerCanRegisterAgain()
        {
            await using var alice = await InTheOpenArenaAsync("Alice");
            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);
            await alice.ExpectAsync<BSInfoPacket>(p => p.Mode == BsInfoMode.Open, "the search window");
            await alice.SendAsync(new BscPacket { Type = BscPacketType.TalentArena, Option = 0 });
            await alice.ExpectAsync<BSInfoPacket>(p => p.Mode == BsInfoMode.Close, "the search window closed");
            var again = alice.Mark();

            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);

            await alice.ExpectSinceAsync<BSInfoPacket>(again, p => p.Mode == BsInfoMode.Open && p.Text == BsInfoText.SearchTeammates,
                "the search open again");
        }

        [TestMethod]
        public async Task APlayerInAGroupCannotRegister()
        {
            await using var bob = await InTheOpenArenaAsync("Bob");
            await using var carol = await ArenaTests.InTheArenaAsync("Carol");
            await ArenaTests.GroupAsync(bob, carol);
            var registering = carol.Mark();

            await ArenaTests.RegisterAsync(carol, NrunRunnerType.ArenaRegisterTalent);

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.CantRegisterInGroup },
                await carol.ExpectSinceAsync<MsgiPacket>(registering, p => p.Message == Game18NConstString.CantRegisterInGroup,
                    "the refusal"));
            Assert.IsTrue(await carol.NoneSinceAsync<BSInfoPacket>(registering, null, TimeSpan.FromSeconds(1)), "the player was registered");
        }

        private static MsgiPacket Told(Game18NConstString message) => new() { Type = MessageType.Default, Message = message };

        [TestMethod]
        public async Task WatchingAPlayerWhoIsNotFightingIsRefused()
        {
            await using var alice = await ArenaTests.InTheArenaAsync("Alice");
            var asked = alice.Mark();

            await alice.SendAsync(new TawPacket("Nobody"));

            PacketAssert.AreEqual(Told(Game18NConstString.OpponentNotInBattle),
                await alice.ExpectSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.OpponentNotInBattle, "the refusal"));
        }

        [TestMethod]
        public async Task ARegisteredPlayerCannotWatch()
        {
            await using var alice = await InTheOpenArenaAsync("Alice");
            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);
            var asked = alice.Mark();

            await alice.SendAsync(new TawPacket("Nobody"));

            PacketAssert.AreEqual(Told(Game18NConstString.CanNotWatchWhileRegistered),
                await alice.ExpectSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.CanNotWatchWhileRegistered, "the refusal"));
        }

        // Six players registered one after the other make two teams of three, in registration order. The first team
        // stands on its order tiles, so the caller opens the match in the ring and Fighter1 comes second.
        private static async Task<TestClient[]> InAMatchAsync(Func<TestClient, Task>? callerBeforeRegistering = null)
        {
            var fighters = new TestClient[6];
            try
            {
                fighters[0] = await InTheOpenArenaAsync("Caller");
                for (var i = 1; i < fighters.Length; i++)
                {
                    fighters[i] = await ArenaTests.InTheArenaAsync($"Fighter{i}");
                }

                if (callerBeforeRegistering != null)
                {
                    await callerBeforeRegistering(fighters[0]);
                }

                var registered = fighters.Select(f => f.Mark()).ToArray();
                foreach (var fighter in fighters)
                {
                    var registering = fighter.Mark();
                    await ArenaTests.RegisterAsync(fighter, NrunRunnerType.ArenaRegisterTalent);
                    await fighter.ExpectSinceAsync<BSInfoPacket>(registering, p => p.Mode == BsInfoMode.Open, "the search window");
                }

                var caller = fighters[0];
                for (var tick = 0; tick < 40 && await caller.NoneSinceAsync<MsgiPacket>(registered[0],
                         p => p.Message == Game18NConstString.ChoseSequenceOfPartecipantsOrItWillBeRandom, TimeSpan.FromMilliseconds(300)); tick++)
                {
                    await Harness.Stack.AdvanceClockAsync(ArenaTests.OwnClock, TimeSpan.FromSeconds(1));
                }

                var choosing = caller.Mark();
                for (var i = 0; i < OrderTiles.Length; i++)
                {
                    await fighters[i].WalkAsync(OrderTiles[i].X, OrderTiles[i].Y);
                }

                await caller.ExpectSinceAsync<TaPPacket>(choosing, p => p.Fighters is { } team
                    && team.Take(3).Select(f => f?.CharacterId).SequenceEqual(fighters.Take(3).Select(f => (long?)f.CharacterId)), "the order chosen");
                await Harness.Stack.AdvanceClockAsync(ArenaTests.OwnClock, Preparation);
                await caller.ExpectSinceAsync<TaStPacket>(registered[0], p => p.Type == TaStType.Call, "the first bout");
                for (var second = 0; second <= BoutCountdownSeconds; second++)
                {
                    await Harness.Stack.AdvanceClockAsync(ArenaTests.OwnClock, TimeSpan.FromSeconds(1));
                }

                // Nothing is sent when the bout opens, and the clock moves before the match next looks at it.
                // The first bars may come from a look begun before the clock moved; the ones after cannot.
                var countedDown = caller.Mark();
                await caller.ExpectSinceAsync<TaPsPacket>(countedDown, null, "the bars of a look at the match");
                await caller.ExpectSinceAsync<TaPsPacket>(caller.Mark(), null, "the bars of a look once the countdown is over");
                return fighters;
            }
            catch
            {
                await LeaveAsync(fighters);
                throw;
            }
        }

        private const int BoutCountdownSeconds = 5;
        private static readonly TimeSpan Preparation = TimeSpan.FromMinutes(1);
        private static readonly (short X, short Y)[] OrderTiles = [(19, 36), (19, 40), (19, 44)];

        private static async Task LeaveAsync(TestClient[] fighters)
        {
            foreach (var fighter in fighters.Where(f => f != null))
            {
                await fighter.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task ChangingChannelDuringABoutCountsAsASurrender()
        {
            var fighters = await InAMatchAsync();
            try
            {
                var caller = fighters[0];
                var characterId = caller.CharacterId;

                await caller.SendAsync(new ChangeChannelPacket { ChannelNumber = 1 });
                await caller.FollowAsync(await caller.ExpectAsync<MzPacket>());

                Assert.AreEqual(1, (await Harness.StoredAsync(characterId)).TalentSurrender);
            }
            finally
            {
                await LeaveAsync(fighters);
            }
        }

        [TestMethod]
        public async Task AFighterInTheRingCallsATeammateIn()
        {
            var fighters = await InAMatchAsync();
            try
            {
                var (caller, teammate) = (fighters[0], fighters[1]);
                var calling = caller.Mark();
                var waiting = teammate.Mark();

                await caller.SendAsync(new TaCallPacket { CalledIndex = 0 });

                PacketAssert.AreEqual(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.CalledByAnotherParticipant,
                    ArgumentType = 4,
                    Game18NArguments = { 3 },
                }, await teammate.ExpectSinceAsync<MsgiPacket>(waiting, p => p.Message == Game18NConstString.CalledByAnotherParticipant,
                    "told they are called"));
                PacketAssert.AreEqual(new EffectPacket { EffectType = VisualType.Player, VisualEntityId = caller.CharacterId, Id = CallEffect },
                    await caller.ExpectSinceAsync<EffectPacket>(calling, p => p.Id == CallEffect, "the call shown on the caller"));

                var arriving = teammate.Mark();
                for (var second = 0; second < 10 && await teammate.NoneSinceAsync<TaTPacket>(arriving, null, TimeSpan.FromMilliseconds(300));
                     second++)
                {
                    await Harness.Stack.AdvanceClockAsync(ArenaTests.OwnClock, TimeSpan.FromSeconds(1));
                }

                PacketAssert.AreEqual(new TaTPacket { CharacterId = teammate.CharacterId, Seconds = 30 },
                    await teammate.ExpectSinceAsync<TaTPacket>(arriving, null, "the teammate in the ring for the call"));
            }
            finally
            {
                await LeaveAsync(fighters);
            }
        }

        [TestMethod]
        public async Task ARegisteredPlayerIsNotInvitedToAParty()
        {
            await using var alice = await InTheOpenArenaAsync("Alice");
            await using var bob = await ArenaTests.InTheArenaAsync("Bob");
            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);
            await alice.ExpectAsync<BSInfoPacket>(p => p.Mode == BsInfoMode.Open, "the search window");
            var inviting = alice.Mark();
            var invited = bob.Mark();

            await alice.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Invited, CharacterId = bob.CharacterId });
            await bob.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Invited, CharacterId = alice.CharacterId });

            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.CantPartyDuringQueue },
                await alice.ExpectSinceAsync<InfoiPacket>(inviting, null, "the refusal"));
            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.CannotJoinParty },
                await bob.ExpectSinceAsync<InfoiPacket>(invited, null, "the refusal"));
        }

        [TestMethod]
        public async Task ARegisteredPlayerCannotOpenARaid()
        {
            await using var alice = await ArenaTests.InTheArenaAsync("Alice", AuthorityType.GameMaster,
                prepare: p => Harness.GiveAsync(p, WorldData.RaidSeal, 1, pocket: NoscorePocketType.Main));
            await alice.SendAsync(new EventPacket { EventType = EventType.TalentArena });
            await ArenaTests.RegisterAsync(alice, NrunRunnerType.ArenaRegisterTalent);
            await alice.ExpectAsync<BSInfoPacket>(p => p.Mode == BsInfoMode.Open, "the search window");
            var opening = alice.Mark();

            await alice.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
            });

            await alice.ExpectSinceAsync<SayiPacket>(opening, p => p.Message == Game18NConstString.CantPartyDuringQueue, "the refusal");
        }

        [TestMethod]
        [SilentRequest("ta_call", "only the fighter in the ring calls")]
        public async Task ABenchedFighterCannotCall()
        {
            var fighters = await InAMatchAsync();
            try
            {
                var (benched, teammate) = (fighters[1], fighters[2]);
                var calling = teammate.Mark();

                await benched.SendAsync(new TaCallPacket { CalledIndex = 1 });

                Assert.IsTrue(await teammate.NoneSinceAsync<MsgiPacket>(calling, p => p.Message == Game18NConstString.CalledByAnotherParticipant,
                    TimeSpan.FromSeconds(1)), "a fighter on the bench called a teammate");
            }
            finally
            {
                await LeaveAsync(fighters);
            }
        }

        [TestMethod]
        [SilentRequest("taw", "only a map of the arena shows its matches")]
        public async Task NobodyWatchesFromOutsideTheArena()
        {
            await using var alice = await Harness.EnterAsync("Alice");
            var asked = alice.Mark();

            await alice.SendAsync(new TawPacket("Nobody"));

            Assert.IsTrue(await alice.NoneSinceAsync<MsgiPacket>(asked, null, TimeSpan.FromSeconds(1)), "the request is ignored");
        }

        [TestMethod]
        public async Task AFighterTakenIntoTheRingLosesTheBuffsCastBeforehand()
        {
            var hasted = 0;
            var fighters = await InAMatchAsync(async caller =>
            {
                hasted = caller.Mark();
                await caller.SendAsync(new BuffCommandPacket { CardId = WorldData.HasteCard });
                await caller.ExpectSinceAsync<BfPacket>(hasted, p => p.VisualId == caller.CharacterId && p.Buff is { Duration: > 0 } buff
                    && buff.BuffId == WorldData.HasteCard, "the haste before the match");
            });
            try
            {
                var caller = fighters[0];
                await caller.ExpectSinceAsync<BfPacket>(hasted, p => p.VisualId == caller.CharacterId && p.Buff is { Duration: 0 } buff
                    && buff.BuffId == WorldData.HasteCard, "the haste gone on entering the ring");
            }
            finally
            {
                await LeaveAsync(fighters);
            }
        }
    }
}
