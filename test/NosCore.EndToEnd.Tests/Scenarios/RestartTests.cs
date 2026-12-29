//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Algorithm.ExperienceService;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Parcel;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Auction;
using NosCore.Packets.ServerPackets.Bazaar;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using GListPacket = NosCore.Packets.ClientPackets.Families.GListPacket;
using MallPacket = NosCore.Packets.ClientPackets.UI.MallPacket;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // Each scenario crashes part of a deployment of its own, so the shared servers stay up.
    [TestClass]
    public class RestartTests
    {
        private const int Second = 1;
        private static readonly TimeSpan ComingBack = TimeSpan.FromSeconds(40);

        // A channel gives the master ten seconds before it tells the player.
        private static readonly TimeSpan RefusalComesWithin = TimeSpan.FromSeconds(20);
        private static int _players;

        private static async Task<(TestDatabase Database, ServerStack Stack)> StartStackAsync(Func<NosCoreContext, Task>? prepare = null,
            int channels = 2, bool act4 = false)
        {
            _ = Harness.Stack;
            var database = await TestDatabase.TryCreateAsync() ?? throw new InvalidOperationException("PostgreSQL stopped answering.");
            try
            {
                await using (var context = database.CreateContext())
                {
                    await WorldData.SeedAsync(context);
                    if (prepare != null)
                    {
                        await prepare(context);
                    }
                }

                return (database, await ServerStack.StartAsync(database, channels, act4));
            }
            catch
            {
                await database.DisposeAsync();
                throw;
            }
        }

        private static async Task<Player> AddPlayerAsync(TestDatabase database, string name, AuthorityType authority = AuthorityType.User)
        {
            await using var context = database.CreateContext();
            return await WorldData.AddPlayerAsync(context, $"{name}{Interlocked.Increment(ref _players)}", WorldData.Town, 80, 116,
                authority: authority);
        }

        private static TestClient Client(ServerStack stack, Player player, int channel = 0) =>
            new(stack.Host, stack.LoginPort, player.Account, WorldData.Password, channel);

        // The login server lists a channel again once the master knows it again. Logging in closes
        // the account's world session, so it is asked with an account of its own; a game master's,
        // since channels in maintenance are listed to game masters only.
        private static async Task<LoginReply> ListedAsync(TestDatabase database, ServerStack stack, int channels)
        {
            var player = await AddPlayerAsync(database, "Looker", AuthorityType.GameMaster);
            var waited = Stopwatch.StartNew();
            while (true)
            {
                await using var client = Client(stack, player);
                var reply = await LoginOrNothingAsync(client);
                if (reply?.Channels.Count == channels || waited.Elapsed > ComingBack)
                {
                    return reply ?? new LoginReply(null);
                }

                await Task.Delay(500);
            }
        }

        // A login server that is starting again refuses connections, or answers late, for a moment.
        private static async Task<LoginReply?> LoginOrNothingAsync(TestClient client)
        {
            try
            {
                return await client.LoginAsync();
            }
            catch (Exception notYet) when (notYet is SocketException or TimeoutException)
            {
                return null;
            }
        }

        // A character that was online on a server that went down, in the world again once the
        // servers have let go of the session it had.
        private static Task<TestClient> ComeBackAsync(ServerStack stack, Player player, int channel) =>
            ComeBackAsync(stack, player, channel, client => client.EnterWorldAsync(player.Slot));

        private static async Task<TestClient> ComeBackAsync(ServerStack stack, Player player, int channel, Func<TestClient, Task> enter)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                var client = Client(stack, player, channel);
                try
                {
                    await enter(client);
                    return client;
                }
                catch (Exception refused) when (refused is InvalidOperationException or TimeoutException or SocketException
                    && waited.Elapsed < ComingBack)
                {
                    await client.DisposeAsync();
                    await Task.Delay(500);
                }
                catch
                {
                    await client.DisposeAsync();
                    throw;
                }
            }
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(Second)]
        public async Task PlayersStayOnlineWhileTheMasterRestarts(int channel)
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var player = await AddPlayerAsync(database, "Alice");
            await using var alice = Client(stack, player, channel);
            await alice.EnterWorldAsync(player.Slot);
            if (channel == Second)
            {
                await stack.AdvanceClockAsync(channel, TimeSpan.FromSeconds(30));
            }

            var before = await ListedAsync(database, stack, 2);

            await stack.KillMasterAsync();
            await stack.StartMasterAgainAsync();

            var reply = await ListedAsync(database, stack, 2);
            CollectionAssert.AreEqual(before.Channels.ToList(), reply.Channels.ToList(), "each channel keeps its number: " + reply);
            Assert.IsFalse(await alice.ClosedWithinAsync(TimeSpan.FromSeconds(5)), "the player is still in the world");
        }

        [TestMethod]
        public async Task APlayerCanSeeAFriendAndMakeAnotherAfterTheMasterRestarts()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var first = await AddPlayerAsync(database, "Alice");
            var friend = await AddPlayerAsync(database, "Bob");
            var neighbour = await AddPlayerAsync(database, "Carol");
            await BefriendAsync(database, first, [friend]);
            await using var alice = Client(stack, first);
            await using var bob = Client(stack, friend, Second);
            await using var carol = Client(stack, neighbour);
            await bob.EnterWorldAsync(friend.Slot);
            await alice.EnterWorldAsync(first.Slot);
            await carol.EnterWorldAsync(neighbour.Slot);
            await Task.WhenAll(alice.HandledAsync(), bob.HandledAsync(), carol.HandledAsync());

            await stack.KillMasterAsync();
            var hers = alice.Mark();
            var his = bob.Mark();
            await stack.StartMasterAgainAsync();

            // A channel can be listed before the master knows who is playing on it.
            await alice.ExpectSinceAsync<FinitPacket>(hers,
                p => p.SubPackets?.Any(f => f?.CharacterId == bob.CharacterId && f.IsOnline) == true, "Bob back online", ComingBack);
            await bob.ExpectSinceAsync<FinitPacket>(his,
                p => p.SubPackets?.Any(f => f?.CharacterId == alice.CharacterId && f.IsOnline) == true, "Alice back online", ComingBack);
            var prompt = carol.Mark();
            await alice.SendAsync(new FinsPacket { Type = FinsPacketType.Requested, CharacterId = carol.CharacterId });
            await carol.ExpectSinceAsync<Dlgi2Packet>(prompt, p => p.Question == Game18NConstString.AskBecomeFriend, "the friend request");

            var accepted = alice.Mark();
            await carol.SendAsync(new FinsPacket { Type = FinsPacketType.Accepted, CharacterId = alice.CharacterId });
            await alice.ExpectSinceAsync<FinitPacket>(accepted,
                p => p.SubPackets?.Any(f => f?.CharacterId == carol.CharacterId && f.IsOnline) == true, "Carol on Alice's list");
        }

        [TestMethod]
        public async Task TheAct4WarGoesOnWhereItWasWhenItsServerIsKilled()
        {
            var (database, stack) = await StartStackAsync(async context =>
            {
                context.Add(new FactionWarSide { Id = Guid.NewGuid(), Faction = FactionType.Angel, Progress = 4200 });
                context.Add(new FactionWarSide { Id = Guid.NewGuid(), Faction = FactionType.Demon, Mode = Act4WarMode.Guardian });
                await context.SaveChangesAsync();
            }, act4: true);
            await using var _ = database;
            await using var __ = stack;
            Player player, demon;
            await using (var context = database.CreateContext())
            {
                demon = await WorldData.AddPlayerAsync(context, "Bob", WorldData.DemonCitadel, WorldData.DemonCampX, WorldData.DemonCampY + 1, c =>
                {
                    c.Faction = FactionType.Demon;
                    c.Level = 60;
                });
                player = await WorldData.AddPlayerAsync(context, "Alice", WorldData.AngelCitadel, 43, 20, c =>
                {
                    c.Faction = FactionType.Angel;
                    c.Level = 60;
                });
                await WorldData.GiveAsync(context, player.CharacterId, WorldData.AngelBaseFlag, 1, 0, NoscorePocketType.Main);
            }

            FcSubPacket? raid;
            await using (var bob = Client(stack, demon))
            {
                await IntoGlacernonAsync(bob, demon);
                var mukraju = await bob.ExpectSinceAsync<InPacket>(0, p => p.VNum == WorldData.MukrajuVNum.ToString(), "Lord Mukraju called again");
                var (_, cast) = await Steps.KillAsync(bob, mukraju.VisualId);
                raid = (await bob.ExpectSinceAsync<FcPacket>(cast, p => p.Demon?.Mode == Act4WarMode.RaidOpen, "the demons' raid open")).Demon;
            }

            await using (var alice = Client(stack, player))
            {
                await IntoGlacernonAsync(alice, player);
                await alice.ExpectSinceAsync<FcPacket>(0, p => p.Angel?.Percentage == 42, "the war as it was stored");
                var used = alice.Mark();
                await alice.SendAsync(new UseItemPacket
                {
                    VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 1
                });
                await alice.ExpectSinceAsync<InPacket>(used, p => p.VNum == WorldData.AngelCampVNum.ToString(), "the angels' camp");
                await Steps.KillAsync(alice, WorldData.CitadelCritter);
                await stack.AdvanceAct4ClockAsync(TimeSpan.FromSeconds(2));
                await StoredProgressAsync(database, 4205);
            }

            await stack.RestartAct4Async();

            await using var back = await ComeBackAsync(stack, player, 0, client => IntoGlacernonAsync(client, player));
            var war = await back.ExpectSinceAsync<FcPacket>(0, p => p.Angel?.Percentage == 42, "the war as it was");
            Assert.AreEqual((Act4WarMode.RaidOpen, raid?.IsMorcos, raid?.IsHatus, raid?.IsCalvina, raid?.IsBerios),
                (war.Demon?.Mode, war.Demon?.IsMorcos, war.Demon?.IsHatus, war.Demon?.IsCalvina, war.Demon?.IsBerios),
                "the demons' raid is still open");
            var camp = await back.ExpectSinceAsync<InPacket>(0, p => p.VNum == WorldData.AngelCampVNum.ToString(), "the angels' camp again");
            Assert.AreEqual((43, 20), ((int)camp.PositionX, (int)camp.PositionY));
        }

        private static async Task IntoGlacernonAsync(TestClient client, Player player)
        {
            await client.StartGameAsync(player.Slot);
            await client.FollowAsync(await client.ExpectAsync<MzPacket>());
        }

        private static async Task StoredProgressAsync(TestDatabase database, int progress)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                await using var context = database.CreateContext();
                var stored = await context.Set<FactionWarSide>().Where(s => s.Faction == FactionType.Angel).Select(s => s.Progress).SingleAsync();
                if (stored == progress)
                {
                    return;
                }

                Assert.IsTrue(waited.Elapsed < TimeSpan.FromSeconds(10), $"the kill is stored; the angels stand at {stored}");
                await Task.Delay(200);
            }
        }

        [TestMethod]
        public async Task APlayerWhoUsesTheBazaarWhileTheMasterIsDownStaysOnline()
        {
            var (database, stack) = await StartStackAsync(channels: 1);
            await using var _ = database;
            await using var __ = stack;
            var player = await AddPlayerAsync(database, "Alice");
            await using var alice = Client(stack, player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Broker });
            await alice.ExpectAsync<NpcReqPacket>(p => p.TargetId == WorldData.Broker, "the broker's dialog");
            await alice.SendAsync(new NrunPacket
            {
                Runner = NrunRunnerType.OpenNosBazaar, Type = 0, VisualType = VisualType.Npc, VisualId = WorldData.Broker
            });
            await alice.ExpectAsync<WopenPacket>(p => p.Type == WindowType.NosBazaar, "the bazaar window");

            await stack.KillMasterAsync();
            await SearchIsRefusedWithinAsync(alice, ComingBack);
            await SearchIsRefusedWithinAsync(alice, ComingBack);
            // The channel has missed a ping by now, so it no longer waits for an answer.
            await SearchIsRefusedWithinAsync(alice, TimeSpan.FromSeconds(3));

            await stack.StartMasterAgainAsync();
            await ListedAsync(database, stack, 1);
            await SearchIsAnsweredWithinAsync(alice, ComingBack);
        }

        [TestMethod]
        public async Task WhatAMemberEarnsWhileTheMasterIsDownReachesTheFamilyOnceItIsBack()
        {
            const int levelThirtyReward = 600;
            var (database, stack) = await StartStackAsync(channels: 1);
            await using var _ = database;
            await using var __ = stack;
            var head = await AddPlayerAsync(database, "Alice");
            Player member;
            FoundedFamily family;
            await using (var context = database.CreateContext())
            {
                member = await WorldData.AddPlayerAsync(context, "Bob", WorldData.Meadow, 30, 71, configure: c =>
                {
                    c.Level = 29;
                    c.LevelXp = new ExperienceService().GetExperience(29) - 1;
                });
                family = await WorldData.AddFamilyAsync(context, "Testers", null, head, member);
            }

            await using var alice = Client(stack, head);
            await alice.EnterWorldAsync(head.Slot);
            await using var bob = Client(stack, member);
            await bob.EnterWorldAsync(member.Slot);
            await bob.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Prey, "the prey");
            // Entering the world ends by asking the master for the unread mail, and fails without it.
            await bob.HandledAsync();

            await stack.KillMasterAsync();
            var (_, cast) = await Steps.KillAsync(bob, WorldData.Prey);
            await bob.ExpectSinceAsync<LevelUpPacket>(cast, p => p.CharacterId == bob.CharacterId, "the level-up");
            await Task.Delay(TimeSpan.FromSeconds(1));
            Assert.AreEqual(0, await FamilyExperienceAsync(database, family), "nothing is added without the master");
            var opened = alice.Mark();
            await alice.SendAsync(new GListPacket { Type = GListPacketType.MemberList });
            await alice.ExpectSinceAsync<GmbrPacket>(opened,
                p => (p.Members ?? []).OfType<GmbrSubPacket>().Any(m => m.CharacterId == member.CharacterId && m.IsConnected),
                "the family window without the master", ComingBack);

            var restarted = alice.Mark();
            await stack.StartMasterAgainAsync();
            await alice.ExpectSinceAsync<GInfoPacket>(restarted, p => p.FamilyXp == levelThirtyReward, "the family with what Bob earned", ComingBack);

            await stack.KillMasterAsync();
            await stack.StartMasterAgainAsync();
            await ListedAsync(database, stack, 1);
            await Task.Delay(TimeSpan.FromSeconds(10));
            Assert.AreEqual(levelThirtyReward, await FamilyExperienceAsync(database, family), "it is added once");
        }

        private static async Task<int> FamilyExperienceAsync(TestDatabase database, FoundedFamily family)
        {
            await using var context = database.CreateContext();
            return await context.Set<Family>().Where(f => f.FamilyId == family.FamilyId).Select(f => f.FamilyExperience).SingleAsync();
        }

        private static Task SearchIsAnsweredWithinAsync(TestClient client, TimeSpan limit) =>
            IsAnsweredWithinAsync<RcbListPacket>(client, new CBListPacket { ItemVNumFilter = [] }, _ => true, limit, "the bazaar's answer");

        // The master may list a channel that gave up on its answer, and that channel refuses until it asks again.
        private static async Task IsAnsweredWithinAsync<T>(TestClient client, IPacket question, Func<T, bool> answers, TimeSpan limit,
            string description) where T : IPacket
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                var asked = client.Mark();
                await client.SendAsync(question);
                var answer = await client.ExpectSinceAsync<IPacket>(asked,
                    p => (p is T given && answers(given)) || p is MsgiPacket { Message: Game18NConstString.SorryThisIsCurrentlyUnavailable },
                    description, RefusalComesWithin);
                if (answer is T)
                {
                    return;
                }

                Assert.IsTrue(waited.Elapsed < limit, $"{description} comes again once the master is back");
                await Task.Delay(500);
            }
        }

        private static async Task SearchIsRefusedWithinAsync(TestClient client, TimeSpan limit)
        {
            var asked = client.Mark();
            await client.SendAsync(new CBListPacket { ItemVNumFilter = [] });
            await client.ExpectSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.SorryThisIsCurrentlyUnavailable,
                "the refusal", limit);
        }

        [TestMethod]
        public async Task ANoteKeepsItsNumberWhenTheMasterRestarts()
        {
            var (database, stack) = await StartStackAsync(channels: 1);
            await using var _ = database;
            await using var __ = stack;
            var sender = await AddPlayerAsync(database, "Alice");
            var receiver = await AddPlayerAsync(database, "Bob");
            await using var alice = Client(stack, sender);
            await alice.EnterWorldAsync(sender.Slot);
            await using var bob = Client(stack, receiver);
            await bob.EnterWorldAsync(receiver.Slot);
            var numbers = new List<short>();
            foreach (var title in new[] { "First", "Second", "Third" })
            {
                await alice.SendAsync(new PstClientPacket
                {
                    ActionType = PostActionType.Send,
                    Type = MailBoxType.Sent,
                    Id = 0,
                    Unknow1 = null,
                    Unknow2 = 0,
                    ReceiverName = receiver.Name,
                    Title = title,
                    Text = title,
                });
                numbers.Add((await bob.ExpectAsync<PostPacket>(s => s.Type == PostPacketType.Listed && s.Title == title, title)).Id);
            }

            await DeleteNoteAsync(bob, numbers[0]);
            await stack.KillMasterAsync();
            await stack.StartMasterAgainAsync();
            await ListedAsync(database, stack, 1);

            await DeleteNoteAsync(bob, numbers[1]);

            await using var context = database.CreateContext();
            var left = await context.Set<Mail>().AsNoTracking()
                .Where(m => m.ReceiverId == receiver.CharacterId && !m.IsSenderCopy).ToListAsync();
            Assert.AreEqual("Third", left.Single().Title, "the note the player picked is the one deleted");
        }

        private static Task DeleteNoteAsync(TestClient client, short number) =>
            IsAnsweredWithinAsync<PostPacket>(client,
                new PstClientPacket { ActionType = PostActionType.Delete, Type = MailBoxType.Received, Id = number },
                p => p.Type == PostPacketType.Deleted && p.Id == number, ComingBack, "the note leaving the list");

        [TestMethod]
        public async Task AnAccountOnlineBeforeTheMasterRestartedStillHasOneSession()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var player = await AddPlayerAsync(database, "Alice");
            await using var first = Client(stack, player);
            await first.EnterWorldAsync(player.Slot);
            await first.HandledAsync();

            await stack.KillMasterAsync();
            await stack.StartMasterAgainAsync();
            await ListedAsync(database, stack, 2);
            await using var second = Client(stack, player, Second);
            await second.EnterWorldAsync(player.Slot);

            Assert.IsTrue(await first.ClosedWithinAsync(TimeSpan.FromSeconds(5)), "the session on the first channel is closed");
        }

        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        public async Task ASessionLeftOnAStalledChannelNeverUndoesWhatThePlayerDidSince()
        {
            const long earned = 4321;
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var player = await AddPlayerAsync(database, "Alice", AuthorityType.GameMaster);
            bool closed;
            await using (var left = Client(stack, player))
            {
                await left.EnterWorldAsync(player.Slot);
                await stack.FreezeChannelAsync(0);
                await stack.KillMasterAsync();
                await stack.StartMasterAgainAsync();
                await ListedAsync(database, stack, 1);
                await using (var since = await ComeBackAsync(stack, player, 0))
                {
                    await since.SendAsync(new SetGoldCommandPacket { Gold = earned });
                    await since.HandledAsync();
                }

                await GoldIsStoredAsync(database, player, earned);
                await stack.ThawChannelAsync(0);
                await ListedAsync(database, stack, 2);
                closed = await left.ClosedWithinAsync(TimeSpan.FromSeconds(10));
            }

            await using var back = await ComeBackAsync(stack, player, Second);
            await GoldIsStoredAsync(database, player, earned);
            Assert.IsTrue(closed, "the session left behind is closed");
        }

        private static async Task GoldIsStoredAsync(TestDatabase database, Player player, long expected)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                await using var context = database.CreateContext();
                var stored = await context.Set<Character>().Where(c => c.CharacterId == player.CharacterId).Select(c => c.Gold).SingleAsync();
                if (stored == expected)
                {
                    return;
                }

                Assert.IsTrue(waited.Elapsed < TimeSpan.FromSeconds(10), $"{stored} gold is stored instead of {expected}");
                await Task.Delay(200);
            }
        }

        [TestMethod]
        public async Task APlayerOnAChannelThatCrashedAndCameBackCanEnterItAgain()
        {
            var (database, stack) = await StartStackAsync(channels: 1);
            await using var _ = database;
            await using var __ = stack;
            var player = await AddPlayerAsync(database, "Alice");
            await using (var alice = Client(stack, player))
            {
                await alice.EnterWorldAsync(player.Slot);
                await stack.KillChannelAsync(0);
            }

            await stack.StartChannelAgainAsync(0);

            await using var back = await ComeBackAsync(stack, player, 0);
            Assert.AreEqual(player.CharacterId, back.CharacterId);
        }

        [TestMethod]
        public async Task APlayerOnAChannelThatCrashedCanEnterAnotherOne()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var player = await AddPlayerAsync(database, "Alice");
            await using (var alice = Client(stack, player))
            {
                await alice.EnterWorldAsync(player.Slot);
                await stack.KillChannelAsync(0);
            }

            var reply = await ListedAsync(database, stack, 1);
            Assert.AreEqual(1, reply.Channels.Count, "the channel that crashed leaves the list: " + reply);
            await using var elsewhere = await ComeBackAsync(stack, player, 0);

            Assert.AreEqual(player.CharacterId, elsewhere.CharacterId);
        }

        [TestMethod]
        public async Task MaintenanceOutlastsAMasterRestart()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var master = await AddPlayerAsync(database, "Gm", AuthorityType.GameMaster);
            await using (var gm = Client(stack, master))
            {
                await gm.EnterWorldAsync(master.Slot);
                await gm.SendAsync(new SetMaintenancePacket { IsGlobal = true, MaintenanceMode = true });
                await gm.HandledAsync();
            }

            // The channels hear of it on their next ping to the master.
            await Task.Delay(TimeSpan.FromSeconds(2));
            await stack.KillMasterAsync();
            await stack.StartMasterAgainAsync();
            await ListedAsync(database, stack, 2);
            await using var player = Client(stack, await AddPlayerAsync(database, "Alice"));

            var reply = await player.LoginAsync();

            Assert.AreEqual(LoginFailType.Maintenance, reply.Refusal?.Type, reply.ToString());
        }

        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        public async Task PlayersOnAChannelThatStalledCatchUpWithWhatHappenedMeanwhile()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var head = await AddPlayerAsync(database, "Alice");
            var stalled = await AddPlayerAsync(database, "Bob");
            var friend = await AddPlayerAsync(database, "Carol");
            await using (var context = database.CreateContext())
            {
                await WorldData.AddFamilyAsync(context, "Testers", null, head, stalled);
                await BefriendAsync(context, head, stalled);
                await BefriendAsync(context, friend, stalled);
            }

            await using var alice = Client(stack, head);
            await alice.EnterWorldAsync(head.Slot);
            await using var bob = Client(stack, stalled, Second);
            await bob.EnterWorldAsync(stalled.Slot);
            await bob.HandledAsync();
            var frozen = alice.Mark();
            await stack.FreezeChannelAsync(Second);
            await alice.ExpectSinceAsync<FinfoPacket>(frozen,
                p => p.FriendList?.Any(f => f?.CharacterId == bob.CharacterId && !f.IsConnected) == true, "Bob shown offline", ComingBack);

            await using var carol = Client(stack, friend);
            await carol.EnterWorldAsync(friend.Slot);
            await alice.SendAsync(new FdelPacket { CharacterId = bob.CharacterId });
            await alice.ExpectSinceAsync<FinitPacket>(frozen, p => p.SubPackets is null or [], "her list without Bob");
            await alice.SendAsync(new FamilyDismissPacket { CharacterName = stalled.Name });
            await alice.ExpectSinceAsync<InfoiPacket>(frozen, p => p.Message == Game18NConstString.Dismissed2, "the dismissed notice");
            await alice.SendAsync(new PstClientPacket
            {
                ActionType = PostActionType.Send, Type = MailBoxType.Sent, ReceiverName = stalled.Name, Title = "Sorry", Text = "Goodbye"
            });
            await alice.ExpectSinceAsync<SayiPacket>(frozen, p => p.Message == Game18NConstString.NoteSent, "the note sent");
            await carol.HandledAsync();
            var (his, hers) = (bob.Mark(), carol.Mark());

            await stack.ThawChannelAsync(Second);

            await carol.ExpectSinceAsync<FinitPacket>(hers,
                p => p.SubPackets?.Any(f => f?.CharacterId == bob.CharacterId && f.IsOnline) == true, "Bob online again", ComingBack);
            await bob.ExpectSinceAsync<FinitPacket>(his,
                p => p.SubPackets is [{ IsOnline: true } left] && left.CharacterId == carol.CharacterId, "his list with only Carol, online", ComingBack);
            await bob.ExpectSinceAsync<GidxPacket>(his, p => p.VisualId == bob.CharacterId && p.FamilyId == null, "Bob without a family", ComingBack);
            await bob.ExpectSinceAsync<PostPacket>(his, p => p.Type == PostPacketType.Listed && p.Title == "Sorry", "the note", ComingBack);
        }

        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        public async Task WhatWasSaidWhileAChannelStalledIsHeardThereInTheOrderItWasSaid()
        {
            const int amount = 60;
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var speaker = await AddPlayerAsync(database, "Alice");
            var listener = await AddPlayerAsync(database, "Bob");
            await using (var context = database.CreateContext())
            {
                await WorldData.AddFamilyAsync(context, "Testers", null, speaker, listener);
            }

            await using var alice = Client(stack, speaker);
            await alice.EnterWorldAsync(speaker.Slot);
            await using var bob = Client(stack, listener, Second);
            await bob.EnterWorldAsync(listener.Slot);
            await bob.HandledAsync();
            var (said, heard) = (alice.Mark(), bob.Mark());

            await stack.FreezeChannelAsync(Second);
            for (var i = 1; i <= amount; i++)
            {
                await alice.SendAsync(new FamilyChatPacket { Message = $"line {i}" });
            }

            await alice.ExpectSinceAsync<SpeakPacket>(said, p => p.Message == $"line {amount}", "her last line");
            await stack.ThawChannelAsync(Second);

            await bob.ExpectSinceAsync<SpeakPacket>(heard, _ => bob.Since<SpeakPacket>(heard).Count() == amount, "every line", ComingBack);
            CollectionAssert.AreEqual(Enumerable.Range(1, amount).Select(i => $"line {i}").ToList(),
                bob.Since<SpeakPacket>(heard).Select(p => p.Message).ToList());
        }

        private static async Task BefriendAsync(NosCoreContext context, Player one, Player other)
        {
            foreach (var (from, to) in new[] { (one, other), (other, one) })
            {
                context.Add(new CharacterRelation
                {
                    CharacterRelationId = Guid.NewGuid(), CharacterId = from.CharacterId, RelatedCharacterId = to.CharacterId,
                    RelationType = CharacterRelationType.Friend
                });
            }

            await context.SaveChangesAsync();
        }

        [TestMethod]
        public async Task SomeoneBannedWhileTheMasterIsDownIsSentOffOnceItIsBack()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var gameMaster = await AddPlayerAsync(database, "Gm", AuthorityType.GameMaster);
            var player = await AddPlayerAsync(database, "Bob");
            var secondGameMaster = await AddPlayerAsync(database, "Gm", AuthorityType.GameMaster);
            var choosing = await AddPlayerAsync(database, "Carol");
            await using var gm = Client(stack, gameMaster);
            await gm.EnterWorldAsync(gameMaster.Slot);
            await using var secondGm = Client(stack, secondGameMaster);
            await secondGm.EnterWorldAsync(secondGameMaster.Slot);
            await using var bob = Client(stack, player, Second);
            await bob.EnterWorldAsync(player.Slot);
            await using var carol = Client(stack, choosing, Second);
            await carol.ConnectAsync();
            await stack.KillMasterAsync();

            // A ban waits for the master before the next command of the same game master is read.
            await gm.SendAsync(new BanPacket { Name = player.Name, Days = 1, Reason = "Cheating" });
            await secondGm.SendAsync(new BanPacket { Name = choosing.Name, Days = 1, Reason = "Cheating" });

            await BansAreStoredAsync(database, 2);

            await stack.StartMasterAgainAsync();

            Assert.IsTrue(await bob.ClosedWithinAsync(ComingBack), "the banned player is sent off");
            Assert.IsTrue(await carol.ClosedWithinAsync(ComingBack), "and so is the one still choosing a character");
        }

        private static async Task BansAreStoredAsync(TestDatabase database, int amount)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                await using var context = database.CreateContext();
                if (await context.Set<PenaltyLog>().CountAsync(p => p.Penalty == PenaltyType.Banned) == amount)
                {
                    return;
                }

                Assert.IsTrue(waited.Elapsed < TimeSpan.FromSeconds(10), "the bans are stored");
                await Task.Delay(200);
            }
        }

        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        public async Task EveryServerStopsSoonAfterItIsAskedTo()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var player = await AddPlayerAsync(database, "Alice");
            await using var alice = Client(stack, player);
            await alice.EnterWorldAsync(player.Slot);
            var soon = TimeSpan.FromSeconds(20);

            await stack.ShutDownChannelAsync(0, soon);
            await stack.ShutDownChannelAsync(1, soon);
            await stack.ShutDownLoginAsync(soon);
            await stack.ShutDownMasterAsync(soon);

            Assert.IsTrue(await alice.ClosedWithinAsync(TimeSpan.FromSeconds(2)), "the player's connection ends with the channel");
        }

        private static async Task BefriendAsync(TestDatabase database, Player player, IEnumerable<Player> friends)
        {
            await using var context = database.CreateContext();
            foreach (var friend in friends)
            {
                foreach (var (from, to) in new[] { (friend, player), (player, friend) })
                {
                    context.Add(new CharacterRelation
                    {
                        CharacterRelationId = Guid.NewGuid(), CharacterId = from.CharacterId, RelatedCharacterId = to.CharacterId,
                        RelationType = CharacterRelationType.Friend
                    });
                }
            }

            await context.SaveChangesAsync();
        }

        private static Func<FinfoPacket, bool> Offline(Player friend) =>
            packet => packet.FriendList?.Any(f => f?.CharacterId == friend.CharacterId && !f.IsConnected) == true;

        [TestMethod]
        public async Task FriendsElsewhereAreToldWhenAPlayersChannelCrashes()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var watcher = await AddPlayerAsync(database, "Bob");
            var friend = await AddPlayerAsync(database, "Alice");
            await BefriendAsync(database, watcher, [friend]);
            await using var bob = Client(stack, watcher, Second);
            await bob.EnterWorldAsync(watcher.Slot);
            await using var alice = Client(stack, friend);
            await alice.EnterWorldAsync(friend.Slot);
            var crashing = bob.Mark();

            await stack.KillChannelAsync(0);

            await bob.ExpectSinceAsync(crashing, Offline(friend), "her going offline", ComingBack);
        }

        [TestMethod]
        public async Task FriendsAreToldOfSomeoneWhoLeftWhileTheMasterWasDown()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var watcher = await AddPlayerAsync(database, "Bob");
            var friend = await AddPlayerAsync(database, "Alice");
            await BefriendAsync(database, watcher, [friend]);
            await using var bob = Client(stack, watcher, Second);
            await bob.EnterWorldAsync(watcher.Slot);
            int leaving;
            await using (var alice = Client(stack, friend))
            {
                await alice.EnterWorldAsync(friend.Slot);
                await alice.HandledAsync();
                await stack.KillMasterAsync();
                leaving = bob.Mark();
            }

            await stack.StartMasterAgainAsync();

            await bob.ExpectSinceAsync(leaving, Offline(friend), "her going offline", ComingBack);
        }

        // Several friends, so that some are still leaving when the channel closes what it no longer needs.
        [TestMethod]
        [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
        public async Task FriendsElsewhereAreToldWhenAPlayersChannelStops()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var watcher = await AddPlayerAsync(database, "Bob");
            var friends = new List<Player>();
            for (var i = 0; i < 8; i++)
            {
                friends.Add(await AddPlayerAsync(database, "Alice"));
            }

            await BefriendAsync(database, watcher, friends);
            await using var bob = Client(stack, watcher, Second);
            await bob.EnterWorldAsync(watcher.Slot);
            var clients = friends.Select(friend => Client(stack, friend)).ToList();
            try
            {
                await Task.WhenAll(clients.Zip(friends, (client, friend) => client.EnterWorldAsync(friend.Slot)));
                var stopping = bob.Mark();

                await stack.ShutDownChannelAsync(0, TimeSpan.FromSeconds(10));

                foreach (var friend in friends)
                {
                    await bob.ExpectSinceAsync(stopping, Offline(friend), $"{friend.Name} going offline");
                }
            }
            finally
            {
                foreach (var client in clients)
                {
                    await client.DisposeAsync();
                }
            }
        }

        [TestMethod]
        public async Task PlayersCanLogInAfterTheLoginServerRestarts()
        {
            var (database, stack) = await StartStackAsync();
            await using var _ = database;
            await using var __ = stack;
            var player = await AddPlayerAsync(database, "Alice");
            await using var alice = Client(stack, player);
            await alice.EnterWorldAsync(player.Slot);

            await stack.RestartLoginAsync();

            var reply = await ListedAsync(database, stack, 2);
            Assert.AreEqual(2, reply.Channels.Count, reply.ToString());
            Assert.IsFalse(await alice.ClosedWithinAsync(TimeSpan.FromSeconds(2)), "the player is still in the world");
        }

        [TestMethod]
        public async Task AQuestPrizeWonWithAFullBagIsStoredWhileTheMasterIsDown()
        {
            var (database, stack) = await StartStackAsync(channels: 1);
            await using var _ = database;
            await using var __ = stack;
            Player player;
            await using (var context = database.CreateContext())
            {
                player = await WorldData.AddPlayerAsync(context, $"Alice{Interlocked.Increment(ref _players)}", WorldData.Meadow, 30, 71);
                await WorldData.GiveQuestAsync(context, player.CharacterId, WorldData.PrizeQuest);
                for (short slot = 0; slot < WorldData.EtcSlots; slot++)
                {
                    await WorldData.GiveAsync(context, player.CharacterId, WorldData.Pebble, 1, slot);
                }
            }

            await using var alice = Client(stack, player);
            await alice.EnterWorldAsync(player.Slot);
            var quests = await alice.ExpectSinceAsync<QstlistPacket>(0, p => p.QuestSubPackets.Count > 0, "the quest in the quest window");
            var quest = quests.QuestSubPackets.Single();
            // Entering the world ends by asking the master for the unread mail, and fails without it.
            await alice.HandledAsync();
            await stack.KillMasterAsync();

            await Steps.KillAsync(alice, WorldData.Prey);
            await alice.ExpectAsync<MsgiPacket>(p => p.Message == Game18NConstString.QuestComplete, "the quest done");
            await alice.SendAsync(new QtPacket { Type = QuestActionType.Validate, Data = quest.QuestSlot });

            Assert.AreEqual(WorldData.PrizeSeeds, await StoredParcelAsync(database, player.CharacterId, WorldData.Seed));
        }

        [TestMethod]
        public async Task AMallPurchaseDeliveredWhileTheMasterIsDownArrivesOnceItIsBack()
        {
            var (database, stack) = await StartStackAsync(channels: 1);
            await using var _ = database;
            await using var __ = stack;
            var player = await AddPlayerAsync(database, "Alice");
            await using (var context = database.CreateContext())
            {
                context.Add(new MallDelivery
                {
                    Id = Guid.NewGuid(), CharacterId = player.CharacterId, VNum = WorldData.Seed, Amount = 3,
                    CreatedAt = SystemClock.Instance.GetCurrentInstant()
                });
                await context.SaveChangesAsync();
            }

            await using var alice = Client(stack, player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.HandledAsync();
            await stack.KillMasterAsync();

            var synced = alice.Mark();
            await alice.SendAsync(new MallPacket());
            await alice.SendAsync(new MallPacket());
            await alice.ExpectSinceAsync<InfoiPacket>(synced, p => p.Message == Game18NConstString.ThanksPurchaseInNosmall, "the thanks", ComingBack);
            await stack.StartMasterAgainAsync();

            await alice.ExpectSinceAsync<ParcelPacket>(synced,
                p => p.Type == ParcelPacketType.Listed && p.Box == MailBoxType.Received && p.ParcelAttachment?.AttachmentVNum == WorldData.Seed,
                "the parcel", TimeSpan.FromSeconds(90));
            Assert.AreEqual(3, await StoredParcelAsync(database, player.CharacterId, WorldData.Seed));
        }

        private static async Task<short> StoredParcelAsync(TestDatabase database, long receiverId, short vnum)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                await using var context = database.CreateContext();
                var amounts = await context.Set<Mail>().AsNoTracking()
                    .Where(m => m.ReceiverId == receiverId && !m.IsSenderCopy && m.ItemInstance != null && m.ItemInstance.ItemVNum == vnum)
                    .Select(m => m.ItemInstance == null ? (short)0 : m.ItemInstance.Amount).ToListAsync();
                if (amounts.Count > 0 || waited.Elapsed > ComingBack)
                {
                    return amounts.Single();
                }

                await Task.Delay(250);
            }
        }
    }
}
