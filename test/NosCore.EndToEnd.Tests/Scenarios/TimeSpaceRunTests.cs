//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Algorithm.ExperienceService;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Groups;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Packets.ServerPackets.Inventory;
using ChangeChannelPacket = NosCore.Data.CommandPackets.ChangeChannelPacket;
using KillPacket = NosCore.Data.CommandPackets.KillPacket;
using TeleportPacket = NosCore.Data.CommandPackets.TeleportPacket;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class TimeSpaceRunTests
    {
        private const short SampleTimeSpace = 1;
        private const short WayOutX = 30;
        private const short WayOutY = 33;
        private const short LairX = 20;
        private const short LairY = 33;
        private const short LairMonster = 60;

        private const byte LevelThatLosesDignity = 11;
        private const int GiveUpDignity = 20;

        private const byte RewardedLevel = 30;
        private const int RewardedLevelExperience = 600;

        private static async Task<(TestClient Client, AtPacket Arrived, int Entering)> EnterSampleAsync(string name, byte level = 1)
        {
            var player = await Harness.AddPlayerAsync(name, WorldData.Meadow, WorldData.SampleTimeSpaceX,
                WorldData.SampleTimeSpaceY + 1, c => c.Level = level);
            var client = Harness.Client(player);
            try
            {
                await client.EnterWorldAsync(player.Slot);
                var entering = client.Mark();
                await client.SendAsync(new TreqPacket { X = WorldData.SampleTimeSpaceX, Y = WorldData.SampleTimeSpaceY, StartPress = true });
                var arrived = await client.ExpectSinceAsync<AtPacket>(entering, p => p.CharacterId == client.CharacterId,
                    "the character in the first room");
                return (client, arrived, entering);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }

        private static Func<AtPacket, bool> BackWhereTheyEnteredFrom(TestClient client) =>
            p => p.CharacterId == client.CharacterId && p.MapId == WorldData.Meadow
                && p.PositionX == WorldData.SampleTimeSpaceX && p.PositionY == WorldData.SampleTimeSpaceY + 1;

        [TestMethod]
        public async Task LeavingBeforeTheClockStartsReturnsToTheCellEnteredFromAtNoCost()
        {
            var (client, _, _) = await EnterSampleAsync("Shy", LevelThatLosesDignity);
            await using var shy = client;
            var leaving = shy.Mark();

            await shy.SendAsync(new EscapePacket());

            await shy.ExpectSinceAsync<AtPacket>(leaving, BackWhereTheyEnteredFrom(shy), "the character back where they entered from");
            Assert.IsTrue(await shy.NoneSinceAsync<SayiPacket>(leaving, p => p.Message == Game18NConstString.DignityReduced,
                TimeSpan.FromSeconds(1)), "leaving before the start costs no dignity");
        }

        [TestMethod]
        public async Task LeavingThroughTheExitBeforeTheClockStartsReturnsToTheCellEnteredFromAtNoCost()
        {
            var (client, _, _) = await EnterSampleAsync("Shy", LevelThatLosesDignity);
            await using var shy = client;
            var leaving = shy.Mark();

            await shy.SendAsync(new RxitPacket { State = RxitPacketType.LeaveInstance });

            await shy.ExpectSinceAsync<AtPacket>(leaving, BackWhereTheyEnteredFrom(shy), "the character back where they entered from");
            Assert.IsTrue(await shy.NoneSinceAsync<SayiPacket>(leaving, p => p.Message == Game18NConstString.DignityReduced,
                TimeSpan.FromSeconds(1)), "leaving before the start costs no dignity");
        }

        [TestMethod]
        public async Task GivingUpOnceTheClockRunsFailsTheRunAndCostsDignity()
        {
            var (client, arrived, entering) = await EnterSampleAsync("Quitter", LevelThatLosesDignity);
            await using var quitter = client;
            await StartTheClockAsync(quitter, arrived, entering);
            var leaving = quitter.Mark();

            await quitter.SendAsync(new RxitPacket { State = RxitPacketType.LeaveInstance });

            await quitter.ExpectSinceAsync<AtPacket>(leaving, BackWhereTheyEnteredFrom(quitter), "the character back where they entered from");
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player, VisualId = quitter.CharacterId, Type = SayColorType.Red,
                Message = Game18NConstString.DignityReduced, ArgumentType = 4, Game18NArguments = { -GiveUpDignity }
            }, await quitter.ExpectSinceAsync<SayiPacket>(leaving, p => p.Message == Game18NConstString.DignityReduced));
            Assert.IsTrue(await quitter.NoneSinceAsync<ScorePacket>(entering, null, TimeSpan.Zero), "a run given up is not scored");
        }

        [TestMethod]
        public async Task AGameMasterWhoFallsWhileVisitingCostsTheRunNothing()
        {
            var (client, arrived, entering) = await EnterSampleAsync("Runner");
            await using var runner = client;
            await StartTheClockAsync(runner, arrived, entering);
            var master = await Harness.AddPlayerAsync("Gm", authority: AuthorityType.GameMaster);
            await using var gm = await Harness.EnterAsync(master);
            var visiting = gm.Mark();
            await gm.SendAsync(new TeleportPacket { TeleportArgument = (await runner.ExpectSinceAsync<CInfoPacket>(0)).Name });
            await gm.ExpectSinceAsync<AtPacket>(visiting, p => p.CharacterId == gm.CharacterId
                && p.PositionX == LairX && p.PositionY == LairY, "the game master beside the runner");
            var falling = runner.Mark();
            var asked = gm.Mark();

            await gm.SendAsync(new KillPacket());

            await gm.ExpectSinceAsync<DlgiPacket>(asked, p => p.Question is Game18NConstString.ContinueHereFree
                or Game18NConstString.ContinueHereTenSeeds, "the revival question of the open world");
            Assert.IsTrue(await runner.NoneSinceAsync<ScoreFailedPacket>(falling, null, TimeSpan.FromSeconds(1)),
                "the runner still plays");

            var leaving = gm.Mark();
            await gm.SendAsync(new RevivalPacket { Type = RevivalType.AtSavePoint });
            await gm.ExpectSinceAsync<AtPacket>(leaving, p => p.CharacterId == gm.CharacterId, "the game master at the save point");
            Assert.IsTrue(await runner.NoneSinceAsync<ScoreFailedPacket>(falling, null, TimeSpan.FromSeconds(1)),
                "the runner still plays once the game master is gone");
        }

        [TestMethod]
        public async Task APartyMemberCannotJoinARunWhoseClockIsRunning()
        {
            await using var buddy = await Harness.EnterAsync("Buddy", WorldData.Meadow, WorldData.SampleTimeSpaceX,
                (short)(WorldData.SampleTimeSpaceY + 1));
            await using var leader = await Harness.EnterAsync("Leader", WorldData.Meadow, WorldData.SampleTimeSpaceX,
                (short)(WorldData.SampleTimeSpaceY + 1));
            await GroupAsync(leader, buddy);

            var entering = leader.Mark();
            await leader.SendAsync(new TreqPacket { X = WorldData.SampleTimeSpaceX, Y = WorldData.SampleTimeSpaceY, StartPress = true });
            var arrived = await leader.ExpectSinceAsync<AtPacket>(entering, p => p.CharacterId == leader.CharacterId,
                "the leader in the first room");
            await StartTheClockAsync(leader, arrived, entering);

            await buddy.WalkAsync(WorldData.SampleTimeSpaceX, WorldData.SampleTimeSpaceY);
            var stepping = buddy.Mark();
            await buddy.SendAsync(new WreqPacket());

            await buddy.ExpectSinceAsync<RbrPacket>(stepping, description: "the stone's own card");
            Assert.IsFalse(buddy.Since<DlgiPacket>(stepping).Any(p => p.Question == Game18NConstString.WantJoinParty),
                "no offer to join the party");

            var joining = buddy.Mark();
            await buddy.SendAsync(new WreqPacket { Value = WreqPacketType.TeamTimeSpaceEntry, Param = leader.CharacterId });

            await buddy.ExpectSinceAsync<SayiPacket>(joining, p => p.VisualId == buddy.CharacterId
                && p.Message == Game18NConstString.MissionAlreadyStarted2, "the refusal");
            Assert.IsTrue(await buddy.NoneSinceAsync<AtPacket>(joining, p => p.CharacterId == buddy.CharacterId, TimeSpan.FromSeconds(1)),
                "Buddy stays outside");
        }

        [TestMethod]
        public async Task AMemberInTheFirstRoomSharesTheExperienceOfAKillInTheNext()
        {
            await using var buddy = await Harness.EnterAsync("Buddy", WorldData.Meadow, WorldData.SampleTimeSpaceX,
                (short)(WorldData.SampleTimeSpaceY + 1));
            await using var leader = await Harness.EnterAsync("Leader", WorldData.Meadow, WorldData.SampleTimeSpaceX,
                (short)(WorldData.SampleTimeSpaceY + 1));
            await GroupAsync(leader, buddy);
            var entering = leader.Mark();
            await leader.SendAsync(new TreqPacket { X = WorldData.SampleTimeSpaceX, Y = WorldData.SampleTimeSpaceY, StartPress = true });
            var arrived = await leader.ExpectSinceAsync<AtPacket>(entering, p => p.CharacterId == leader.CharacterId,
                "the leader in the first room");
            await JoinAsync(buddy, leader);
            await StartTheClockAsync(leader, arrived, entering);
            var lair = await leader.ExpectSinceAsync<InPacket>(entering,
                p => p.VisualType == VisualType.Monster && p.VNum == LairMonster.ToString(), "the lair's monster");
            await Steps.WalkToAsync(leader, LairX, LairY, (short)(lair.PositionX - 1), lair.PositionY);
            var killing = buddy.Mark();

            await Steps.KillAsync(leader, lair.VisualId);

            await buddy.ExpectSinceAsync<LevPacket>(killing, p => p.Level > 1, "the levels the buddy's share is worth");
        }

        [TestMethod]
        public async Task TheThirdMemberOfAPartyJoinsWhicheverMemberInsideTheyAnswer()
        {
            const short y = WorldData.SampleTimeSpaceY + 1;
            await using var leader = await Harness.EnterAsync("Leader", WorldData.Meadow, WorldData.SampleTimeSpaceX, y);
            await using var buddy = await Harness.EnterAsync("Buddy", WorldData.Meadow, WorldData.SampleTimeSpaceX, y);
            await using var third = await Harness.EnterAsync("Third", WorldData.Meadow, WorldData.SampleTimeSpaceX, y);
            await GroupAsync(leader, buddy);
            await GroupAsync(buddy, third, 3);
            var entering = leader.Mark();
            await leader.SendAsync(new TreqPacket { X = WorldData.SampleTimeSpaceX, Y = WorldData.SampleTimeSpaceY, StartPress = true });
            await leader.ExpectSinceAsync<AtPacket>(entering, p => p.CharacterId == leader.CharacterId, "the leader in the first room");
            await JoinAsync(buddy, leader);

            await JoinAsync(third, buddy);
            var leaving = third.Mark();
            await third.SendAsync(new EscapePacket());
            await third.ExpectSinceAsync<AtPacket>(leaving, p => p.CharacterId == third.CharacterId && p.MapId == WorldData.Meadow,
                "the third member outside again");
            await JoinAsync(third, leader);
        }

        private static async Task JoinAsync(TestClient joiner, TestClient inside)
        {
            await joiner.WalkAsync(WorldData.SampleTimeSpaceX, WorldData.SampleTimeSpaceY);
            var joining = joiner.Mark();
            await joiner.SendAsync(new WreqPacket { Value = WreqPacketType.TeamTimeSpaceEntry, Param = inside.CharacterId });
            await joiner.ExpectSinceAsync<AtPacket>(joining, p => p.CharacterId == joiner.CharacterId, "the member in the first room");
        }

        private static async Task GroupAsync(TestClient leader, TestClient buddy, int size = 2)
        {
            await leader.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Invited, CharacterId = buddy.CharacterId });
            await buddy.ExpectAsync<Dlgi2Packet>(p => p.YesPacket is PjoinPacket { RequestType: GroupRequestType.Accepted }, "the invitation");
            var grouped = leader.Mark();
            await buddy.SendAsync(new PjoinPacket { RequestType = GroupRequestType.Accepted, CharacterId = leader.CharacterId });
            await leader.ExpectSinceAsync<PinitPacket>(grouped, p => p.GroupSize == size, $"the group of {size}");
        }

        private static async Task ClearTheFirstRoomAsync(TestClient client, AtPacket arrived, int entering)
        {
            var monsters = new List<InPacket>();
            while (monsters.Count < 3)
            {
                var seen = monsters.Select(m => m.VisualId).ToHashSet();
                monsters.Add(await client.ExpectSinceAsync<InPacket>(entering,
                    p => p.VisualType == VisualType.Monster && !seen.Contains(p.VisualId), "a monster of the first room"));
            }

            var (x, y) = (arrived.PositionX, arrived.PositionY);
            var clearing = client.Mark();
            foreach (var monster in monsters)
            {
                var (nextX, nextY) = ((short)(monster.PositionX - 1), monster.PositionY);
                await Steps.WalkToAsync(client, x, y, nextX, nextY);
                (x, y) = (nextX, nextY);
                await Steps.KillAsync(client, monster.VisualId);
            }

            await Steps.WalkToAsync(client, x, y, WayOutX - 1, WayOutY);
            await client.ExpectSinceAsync<GpPacket>(clearing, p => p.PortalType == PortalType.Open && !p.IsDisabled, "the way out opened");
        }

        // Clears the first room, walks to the way out and says yes to starting the clock.
        private static async Task StartTheClockAsync(TestClient client, AtPacket arrived, int entering)
        {
            await ClearTheFirstRoomAsync(client, arrived, entering);
            var asking = client.Mark();
            await client.SendAsync(new PreqPacket());
            await client.ExpectSinceAsync<DlgiPacket>(asking, description: "the question whether to start");
            var starting = client.Mark();
            await client.SendAsync(new RStartPacket { Type = RStartPacketType.TimeSpaceInstanceEntry });
            await client.ExpectSinceAsync<EventPacket>(starting,
                p => p.Type == EventPacketType.TSTimer && p.State == EventTimerState.Running, "the clock started");
            await client.ExpectSinceAsync<AtPacket>(starting, p => p.CharacterId == client.CharacterId
                && p.PositionX == LairX && p.PositionY == LairY, "the character in the lair");
        }

        [TestMethod]
        public async Task ClearingEveryRoomScoresTheRun()
        {
            var (client, arrived, entering) = await EnterSampleAsync("Ace");
            await using var ace = client;
            await ClearTheFirstRoomAsync(ace, arrived, entering);
            var asking = ace.Mark();
            await ace.SendAsync(new PreqPacket());
            await ace.ExpectSinceAsync<DlgiPacket>(asking, description: "the question whether to start");
            var starting = ace.Mark();
            await ace.SendAsync(new RStartPacket { Type = RStartPacketType.TimeSpaceInstanceEntry });
            await ace.ExpectSinceAsync<EventPacket>(starting,
                p => p.Type == EventPacketType.TSTimer && p.State == EventTimerState.Running, "the clock started");

            // Yes to the start question goes on through the way out.
            await ace.ExpectSinceAsync<AtPacket>(starting, p => p.CharacterId == ace.CharacterId
                && p.PositionX == LairX && p.PositionY == LairY, "the character in the lair");
            var boss = await ace.ExpectSinceAsync<InPacket>(starting,
                p => p.VisualType == VisualType.Monster && p.VNum == LairMonster.ToString(), "the lair's monster");

            await Steps.WalkToAsync(ace, LairX, LairY, (short)(boss.PositionX - 1), boss.PositionY);
            var won = ace.Mark();
            await Steps.KillAsync(ace, boss.VisualId);

            await ace.ExpectSinceAsync<ScorePacket>(won, description: "the run's score");
            Assert.IsTrue(await ace.NoneSinceAsync<ScoreFailedPacket>(entering, null, TimeSpan.FromSeconds(1)), "the run did not fail");
        }

        private const string PaidScript = "timespace-03";
        private const short EntryItem = 1012;

        private static async Task<Player> AddPlayerWithTheEntryItemAsync()
        {
            var player = await Harness.AddPlayerAsync("Shy", PlayedTimeSpaces.Hall, PlayedTimeSpaces.StoneX(PaidScript),
                PlayedTimeSpaces.StoneY + 1, c => c.Level = 20);
            await Harness.GiveAsync(player, EntryItem, 1, 0);
            return player;
        }

        private static async Task PayTheWayInAsync(TestClient client)
        {
            var entering = client.Mark();
            await client.SendAsync(new TreqPacket { X = PlayedTimeSpaces.StoneX(PaidScript), Y = PlayedTimeSpaces.StoneY, StartPress = true });
            await client.ExpectSinceAsync<AtPacket>(entering, p => p.CharacterId == client.CharacterId && p.MapId != PlayedTimeSpaces.Hall,
                "the character in the first room");
            await client.ExpectSinceAsync<IvnPacket>(entering, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Any(item => item.Slot == 0 && item.VNum is 0 or -1) == true, "the entry item taken on the way in");
        }

        [TestMethod]
        public async Task LosingTheConnectionAtTheStartingPointSendsTheEntryItemsBackAsAParcel()
        {
            var player = await AddPlayerWithTheEntryItemAsync();
            await using (var shy = await Harness.EnterAsync(player))
            {
                await PayTheWayInAsync(shy);
            }

            await using var back = await Harness.ComeBackAsync(player);

            await back.ExpectSinceAsync<ParcelPacket>(0, p => p.ParcelAttachment is { AttachmentVNum: EntryItem, AttachmentAmount: 1 },
                "the entry item in the parcel box");
        }

        // The record holds the payout up between the score and the experience, which is when the player asks to move.
        [TestMethod]
        public async Task ARewardBeingPaidGoesWithAPlayerWhoChangesChannel()
        {
            var player = await Harness.AddPlayerAsync("Mover", WorldData.Meadow, WorldData.SampleTimeSpaceX,
                WorldData.SampleTimeSpaceY + 1, authority: AuthorityType.GameMaster);
            await RecordAsync(player);
            await using var mover = await Harness.EnterAsync(player);
            var entering = mover.Mark();
            await mover.SendAsync(new TreqPacket { X = WorldData.SampleTimeSpaceX, Y = WorldData.SampleTimeSpaceY, StartPress = true });
            var arrived = await mover.ExpectSinceAsync<AtPacket>(entering, p => p.CharacterId == mover.CharacterId,
                "the character in the first room");
            await StartTheClockAsync(mover, arrived, entering);
            var boss = await mover.ExpectSinceAsync<InPacket>(entering,
                p => p.VisualType == VisualType.Monster && p.VNum == LairMonster.ToString(), "the lair's monster");
            await Steps.WalkToAsync(mover, LairX, LairY, (short)(boss.PositionX - 1), boss.PositionY);
            var won = mover.Mark();
            int scored;
            await using (await Harness.HoldAsync(context => context.Set<TimeSpaceRecord>().ExecuteUpdateAsync(r => r.SetProperty(x => x.Score, 1))))
            {
                await Steps.KillAsync(mover, boss.VisualId);
                await mover.ExpectSinceAsync<ScorePacket>(won, description: "the run's score");
                scored = mover.Mark();
                await mover.SendAsync(new ChangeChannelPacket { ChannelNumber = 2 });
                Assert.IsTrue(await mover.NoneSinceAsync<MzPacket>(scored, null, TimeSpan.FromSeconds(1)), "the move waits for the reward");
            }

            var handover = await mover.ExpectSinceAsync<MzPacket>(scored, null, "the other channel's address");
            var paid = mover.Since<LevPacket>(scored).Last();
            var moved = await mover.FollowAsync(handover);

            var kept = moved.OfType<LevPacket>().First();
            Assert.AreEqual((paid.Level, paid.LevelXp, paid.JobLevel, paid.JobLevelXp), (kept.Level, kept.LevelXp, kept.JobLevel, kept.JobLevelXp));
        }

        // The penalty takes the experience of the kills away, so only the reward takes her to the next level.
        [TestMethod]
        public async Task ARewardThatLevelsAFamilyMemberUpEarnsTheFamilyExperience()
        {
            var player = await Harness.AddPlayerAsync("Kin", WorldData.Meadow, WorldData.SampleTimeSpaceX, WorldData.SampleTimeSpaceY + 1, c =>
            {
                c.Level = RewardedLevel - 1;
                c.LevelXp = new ExperienceService().GetExperience(RewardedLevel - 1) - 1;
            });
            var family = await Harness.AddFamilyAsync(player);
            await using (var context = Harness.Database.CreateContext())
            {
                context.Add(new PenaltyLog
                {
                    AccountId = await context.Set<Character>().Where(c => c.CharacterId == player.CharacterId).Select(c => c.AccountId).SingleAsync(), Penalty = PenaltyType.BlockExp, Reason = "test", AdminName = "test",
                    DateStart = SystemClock.Instance.GetCurrentInstant(), DateEnd = SystemClock.Instance.GetCurrentInstant() + Duration.FromDays(1)
                });
                await context.SaveChangesAsync();
            }

            await using var kin = await Harness.EnterAsync(player);
            var entering = kin.Mark();
            await kin.SendAsync(new TreqPacket { X = WorldData.SampleTimeSpaceX, Y = WorldData.SampleTimeSpaceY, StartPress = true });
            var arrived = await kin.ExpectSinceAsync<AtPacket>(entering, p => p.CharacterId == kin.CharacterId, "the character in the first room");
            await StartTheClockAsync(kin, arrived, entering);
            var boss = await kin.ExpectSinceAsync<InPacket>(entering,
                p => p.VisualType == VisualType.Monster && p.VNum == LairMonster.ToString(), "the lair's monster");
            await Steps.WalkToAsync(kin, LairX, LairY, (short)(boss.PositionX - 1), boss.PositionY);
            var won = kin.Mark();
            Assert.IsFalse(kin.Since<LevelUpPacket>(entering).Any(), "the kills give nothing");

            await Steps.KillAsync(kin, boss.VisualId);

            await kin.ExpectSinceAsync<LevelUpPacket>(won, p => p.CharacterId == kin.CharacterId, "the level-up");
            await kin.ExpectSinceAsync<GInfoPacket>(won, p => p.FamilyName == family.Name && p.FamilyXp == RewardedLevelExperience,
                "the family with what the level earned it");
        }

        // A record that any clear of the sample time-space breaks.
        private static async Task RecordAsync(Player holder)
        {
            await using var context = Harness.Database.CreateContext();
            await context.Set<TimeSpaceRecord>().Where(r => r.TimeSpaceId == SampleTimeSpace).ExecuteDeleteAsync();
            context.Add(new TimeSpaceRecord
            {
                Id = Guid.NewGuid(), TimeSpaceId = SampleTimeSpace, CharacterId = holder.CharacterId, Score = 1
            });
            await context.SaveChangesAsync();
        }

        [TestMethod]
        public async Task LeavingAtTheStartingPointGivesTheEntryItemsBack()
        {
            await using var shy = await Harness.EnterAsync(await AddPlayerWithTheEntryItemAsync());
            await PayTheWayInAsync(shy);
            var leaving = shy.Mark();

            await shy.SendAsync(new EscapePacket());

            await shy.ExpectSinceAsync<AtPacket>(leaving, p => p.CharacterId == shy.CharacterId && p.MapId == PlayedTimeSpaces.Hall,
                "the character back at the stone");
            await shy.ExpectSinceAsync<IvnPacket>(leaving, p => p.Type == PocketType.Etc
                && p.IvnSubPackets?.Any(item => item.VNum == EntryItem && item.RareAmount == 1) == true,
                "the entry item given back");
        }
    }
}
