//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using ServerEventPacket = NosCore.Packets.ServerPackets.Event.EventPacket;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // Whole teams playing the Glacerus raid: members falling, leaving, dropping out and coming back, and two teams at once.
    [TestClass]
    public class RaidTeamPlayTests
    {
        private const int OwnClock = 1;
        private const short Glacerus = 2049;
        private const short GlacerusLever = 1000;
        private const short GrottoX = 13;
        private const short GrottoY = 39;
        private const short DenX = 32;
        private const short DenY = 48;
        private const int FullTeam = 15;
        private const short OtherMember = 828;
        private const short OtherLeader = 829;
        private const short OwnMember = 830;
        private const short OwnLeader = 831;
        private static readonly TimeSpan BetweenMarks = TimeSpan.FromSeconds(6);
        private static readonly TimeSpan Revival = TimeSpan.FromSeconds(21);
        private static readonly TimeSpan SentBack = TimeSpan.FromSeconds(31);

        private sealed class Team(List<Player> players, List<TestClient> clients) : IAsyncDisposable
        {
            public List<Player> Players { get; } = players;

            public List<TestClient> Clients { get; } = clients;

            public TestClient Leader => Clients[0];

            public async ValueTask DisposeAsync()
            {
                foreach (var client in Clients)
                {
                    await client.DisposeAsync();
                }
            }
        }

        private static async Task<Team> TeamAtTheGateAsync(string name, int size, short seals = 1, short? quest = null,
            bool lastHasNoRoom = false)
        {
            var players = new List<Player>();
            for (var i = 0; i < size; i++)
            {
                players.Add(await Harness.AddPlayerAsync(name, WorldData.GlacerusEntrance, (short)(WorldData.GlacerusGateX + i % 2),
                    (short)(WorldData.GlacerusGateY + 1 + i / 2), c =>
                    {
                        c.Level = WorldData.GlacerusLevel;
                        c.Hp = 999999;
                        c.Mp = 99999;
                    }, AuthorityType.GameMaster));
                await Harness.GiveAsync(players[i], new WearableInstance { ItemVNum = WorldData.MysticalGlacierStone, Amount = 1 },
                    NoscorePocketType.Wear, (short)EquipmentType.Amulet);
                if (quest is { } held)
                {
                    await Harness.GiveQuestAsync(players[i], held);
                }
            }

            for (short slot = 0; lastHasNoRoom && slot < WorldData.EtcSlots; slot++)
            {
                await Harness.GiveAsync(players[^1], WorldData.Pebble, 1, slot);
            }

            if (lastHasNoRoom)
            {
                await Harness.FillParcelBoxAsync(players[^1]);
            }

            await Harness.GiveAsync(players[0], WorldData.GlacerusSeal, seals, pocket: NoscorePocketType.Main);
            var clients = new List<TestClient>();
            var team = new Team(players, clients);
            try
            {
                foreach (var player in players)
                {
                    clients.Add(await Harness.EnterAsync(player, OwnClock));
                }

                var leader = clients[0];
                var opened = leader.Mark();
                await leader.SendAsync(new UseItemPacket
                {
                    VisualType = VisualType.Player, VisualId = leader.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
                });
                await leader.ExpectSinceAsync<MsgiPacket>(opened, p => p.Message == Game18NConstString.YouAreRaidLeader, "the leader leads a team");
                foreach (var member in clients.Skip(1))
                {
                    var invited = member.Mark();
                    await leader.SendAsync(new RdPacket { Type = RdPacketType.Join, CharacterId = member.CharacterId });
                    var invitation = await member.ExpectSinceAsync<Qnai2Packet>(invited, p => p.Question == Game18NConstString.AskJoinToTeam,
                        "the invitation");
                    var joined = member.Mark();
                    await member.SendAsync(invitation.YesPacket ?? throw new AssertFailedException("the invitation carries no answer"));
                    await member.ExpectSinceAsync<Sayi2Packet>(joined, p => p.Message == Game18NConstString.JoinedToTeam, "the member joined");
                }

                return team;
            }
            catch
            {
                await team.DisposeAsync();
                throw;
            }
        }

        private static async Task<Dictionary<TestClient, int>> StartAsync(Team team)
        {
            var marks = team.Clients.ToDictionary(c => c, c => c.Mark());
            await team.Leader.SendAsync(new MkRaidPacket());
            foreach (var member in team.Clients)
            {
                await member.ExpectSinceAsync<AtPacket>(marks[member], p => p.MapId == WorldData.GlacerusGrotto, "the member in the grotto");
            }

            return marks;
        }

        // The leader pulls the lever, crosses to the den, which takes the others along, and kills the boss.
        private static async Task WinAsync(TestClient leader, int started)
        {
            var lever = await leader.ExpectSinceAsync<InPacket>(started,
                p => p.VisualType == VisualType.Object && p.VNum == GlacerusLever.ToString(), "the lever");
            await Steps.WalkToAsync(leader, GrottoX, GrottoY, 13, 23);
            var pulled = leader.Mark();
            await leader.SendAsync(new GetPacket { PickerType = VisualType.Player, PickerId = leader.CharacterId, VisualId = lever.VisualId });
            await leader.ExpectSinceAsync<DelayPacket>(pulled, null, "the lever's bar");
            await Task.Delay(2100);
            await leader.SendAsync(new GitPacket { ButtonId = (int)lever.VisualId });
            await leader.ExpectSinceAsync<GpPacket>(pulled, p => p.PortalType == PortalType.Open && !p.IsDisabled, "the way to the den open");

            await Steps.WalkToAsync(leader, 13, 23, 13, 7);
            var crossed = leader.Mark();
            await leader.SendAsync(new PreqPacket());
            await leader.ExpectSinceAsync<AtPacket>(crossed, p => p.MapId == WorldData.GlacerusDen, "the leader in the den");
            var boss = await leader.ExpectSinceAsync<InPacket>(crossed,
                p => p.VisualType == VisualType.Monster && p.VNum == Glacerus.ToString(), "the boss in the den");
            await Steps.WalkToAsync(leader, DenX, DenY, 22, 14);
            await Steps.KillAsync(leader, boss.VisualId);
        }

        private static Task<IvnPacket> RewardAsync(TestClient raider, int since) =>
            raider.ExpectSinceAsync<IvnPacket>(since,
                p => p.Type == PocketType.Etc && p.IvnSubPackets?.Any(s => s.VNum == WorldData.GlacerusReward) == true, "the raid's reward");

        private static Task<bool> NoRewardAsync(TestClient raider, int since) =>
            raider.NoneSinceAsync<IvnPacket>(since,
                p => p.Type == PocketType.Etc && p.IvnSubPackets?.Any(s => s.VNum == WorldData.GlacerusReward) == true, TimeSpan.FromSeconds(2));

        private static Task<AtPacket> BackOutsideAsync(TestClient raider, int since) =>
            raider.ExpectSinceAsync<AtPacket>(since, p => p.MapId == WorldData.GlacerusEntrance, "back at the raid's entrance");

        private static Task<RaidmbfPacket> LivesAsync(TestClient raider, int since, short left) =>
            raider.ExpectSinceAsync<RaidmbfPacket>(since, p => p.LivesLeft == left, $"the team down to {left} lives");

        private static async Task StandUpAsync(TestClient raider)
        {
            var revived = raider.Mark();
            await Harness.Stack.AdvanceClockAsync(OwnClock, Revival);
            await raider.ExpectSinceAsync<RevivePacket>(revived, p => p.VisualId == raider.CharacterId, "the fallen member back on their feet");
        }

        private static async Task FallAsync(TestClient raider)
        {
            var fell = raider.Mark();
            await raider.SendAsync(new KillPacket());
            await raider.ExpectSinceAsync<InfoiPacket>(fell, null, "the fallen member told of their revival");
        }

        [TestMethod]
        public async Task AFullTeamWinsAndEveryMemberIsRewardedWhereverTheyStand()
        {
            await using var team = await TeamAtTheGateAsync("Fifteen", FullTeam, lastHasNoRoom: true);
            var marks = await StartAsync(team);
            foreach (var member in team.Clients)
            {
                await LivesAsync(member, marks[member], FullTeam);
            }

            var fallen = team.Clients[^1];
            await FallAsync(fallen);

            await WinAsync(team.Leader, marks[team.Leader]);

            foreach (var member in team.Clients)
            {
                await member.ExpectSinceAsync<AtPacket>(marks[member], p => p.MapId == WorldData.GlacerusDen, "the member taken along to the den");
                await member.ExpectSinceAsync<RaidbfPacket>(marks[member], p => p.Type == RaidBannerType.BossDefeated, "the win banner");
            }

            foreach (var member in team.Clients.SkipLast(1))
            {
                await RewardAsync(member, marks[member]);
                await member.ExpectSinceAsync<SayiPacket>(marks[member], p => p.Message == Game18NConstString.RaidBoxReceived, "the box line");
            }

            await fallen.ExpectSinceAsync<ParcelPacket>(marks[fallen], p => p.ParcelAttachment?.AttachmentVNum == WorldData.GlacerusReward,
                "the box of the member with a full bag and a full parcel box, as one parcel more");
            await fallen.ExpectSinceAsync<RevivePacket>(marks[fallen], null, "the fallen member stood up again");
            var back = team.Clients.ToDictionary(c => c, c => c.Mark());
            await Harness.Stack.AdvanceClockAsync(OwnClock, SentBack);
            foreach (var member in team.Clients)
            {
                await BackOutsideAsync(member, back[member]);
            }
        }

        [TestMethod]
        public async Task WinningCountsTheBossOnceForTheHuntOfEveryMember()
        {
            await using var team = await TeamAtTheGateAsync("Hunter", WorldData.RaidTeamMinimum, quest: WorldData.RaidBossQuest);
            var marks = await StartAsync(team);

            await WinAsync(team.Leader, marks[team.Leader]);

            foreach (var member in team.Clients)
            {
                var counted = await member.ExpectSinceAsync<Sayi2Packet>(marks[member], p => p.Message == Game18NConstString.Hunting,
                    "the boss counted for the member's hunt", TimeSpan.FromSeconds(10));
                Assert.AreEqual("1/2", counted.Game18NArguments[1]);
                Assert.IsTrue(await member.NoneSinceAsync<MsgiPacket>(marks[member], p => p.Message == Game18NConstString.QuestComplete,
                    TimeSpan.FromMilliseconds(500)), "the boss counted twice");
            }
        }

        [TestMethod]
        public async Task ALeaderWhoLeavesMidRaidIsSentBackAndTheTeamPlaysOnWithAllItsLives()
        {
            await using var team = await TeamAtTheGateAsync("Deserter", WorldData.RaidTeamMinimum);
            var marks = await StartAsync(team);
            var quitter = team.Leader;
            var heir = team.Clients[1];

            var left = team.Clients.ToDictionary(c => c, c => c.Mark());
            await quitter.SendAsync(new RdPacket { Type = RdPacketType.Leave, CharacterId = quitter.CharacterId });
            await quitter.ExpectSinceAsync<MsgiPacket>(left[quitter], p => p.Message == Game18NConstString.OnlyUseOnGeneralMap,
                "the team window refused inside the raid");
            await quitter.SendAsync(new EscapePacket());

            await BackOutsideAsync(quitter, left[quitter]);
            await heir.ExpectSinceAsync<Msgi2Packet>(left[heir], p => p.Message == Game18NConstString.PlayerBecameNewRaidLeader,
                "the new leader named");
            foreach (var member in team.Clients.Skip(1))
            {
                await LivesAsync(member, left[member], WorldData.RaidTeamMinimum);
            }

            var won = heir.Mark();
            await WinAsync(heir, marks[heir]);
            foreach (var member in team.Clients.Skip(1))
            {
                await RewardAsync(member, member == heir ? won : marks[member]);
            }

            Assert.IsTrue(await NoRewardAsync(quitter, left[quitter]), "the leader who left wins nothing");
        }

        [TestMethod]
        public async Task AMemberIsRevivedTwiceThenTheThirdFallSendsThemHome()
        {
            await using var team = await TeamAtTheGateAsync("Faller", WorldData.RaidTeamMinimum);
            var marks = await StartAsync(team);
            var faller = team.Clients[1];

            for (var fall = 1; fall <= 2; fall++)
            {
                var heard = team.Leader.Mark();
                await FallAsync(faller);
                await team.Leader.ExpectSinceAsync<Msgi2Packet>(heard, p => p.Message == Game18NConstString.TeammateDied, "the team told of the fall");
                await LivesAsync(team.Leader, heard, (short)(WorldData.RaidTeamMinimum - fall));
                var revived = faller.Mark();
                await Harness.Stack.AdvanceClockAsync(OwnClock, Revival);
                await faller.ExpectSinceAsync<RevivePacket>(revived, null, "the fallen member back on their feet");
            }

            var out_ = faller.Mark();
            await faller.SendAsync(new KillPacket());
            await faller.ExpectSinceAsync<InfoiPacket>(out_, p => p.Message == Game18NConstString.FinishedLives, "the member out of lives");
            await BackOutsideAsync(faller, out_);
            Assert.IsTrue(await team.Leader.NoneSinceAsync<RaidmbfPacket>(marks[team.Leader], p => p.LivesLeft < WorldData.RaidTeamMinimum - 3,
                TimeSpan.FromSeconds(2)), "a member sent home by their third fall costs the team only that fall");
        }

        [TestMethod]
        public async Task ATeamWithNoLivesLeftLosesTheRaidAndGoesHomeEmptyHanded()
        {
            await using var team = await TeamAtTheGateAsync("Doomed", WorldData.RaidTeamMinimum);
            var marks = await StartAsync(team);

            foreach (var member in team.Clients)
            {
                await FallAsync(member);
            }

            await StandUpAsync(team.Leader);
            var lost = team.Clients.ToDictionary(c => c, c => c.Mark());
            await team.Leader.SendAsync(new KillPacket());
            await team.Leader.ExpectSinceAsync<Msgi2Packet>(lost[team.Leader], p => p.Message == Game18NConstString.TeammateDied,
                "the fall the team had no life for");
            foreach (var member in team.Clients)
            {
                await member.ExpectSinceAsync<RaidbfPacket>(lost[member], p => p.Type == RaidBannerType.MemberOut, "the lost raid's banner");
            }


            await Harness.Stack.AdvanceClockAsync(OwnClock, SentBack);
            foreach (var member in team.Clients)
            {
                await BackOutsideAsync(member, lost[member]);
                Assert.IsTrue(await NoRewardAsync(member, marks[member]), "a lost raid gives nothing");
            }
        }

        [TestMethod]
        public async Task AMemberWhoDropsOutComesBackOutsideTheRaidAndOutOfTheTeam()
        {
            var team = await TeamAtTheGateAsync("Dropper", WorldData.RaidTeamMinimum);
            try
            {
                var marks = await StartAsync(team);
                var dropped = team.Players[^1];
                var heard = team.Leader.Mark();
                await team.Clients[^1].DisposeAsync();
                team.Clients.RemoveAt(team.Clients.Count - 1);

                await team.Leader.ExpectSinceAsync<Msgi2Packet>(heard, p => p.Message == Game18NConstString.PlayerLeftTeam2, "the team told who left");
                await LivesAsync(team.Leader, heard, WorldData.RaidTeamMinimum - 1);

                await using var back = await Harness.ComeBackAsync(dropped, OwnClock);
                var cameBack = back.Mark();
                await back.ExpectSinceAsync<AtPacket>(0, p => p.MapId == WorldData.GlacerusEntrance, "the member back at the raid's entrance");

                await WinAsync(team.Leader, marks[team.Leader]);
                await RewardAsync(team.Leader, marks[team.Leader]);
                Assert.IsTrue(await NoRewardAsync(back, cameBack), "a member who dropped out wins nothing");
            }
            finally
            {
                await team.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task ALeaderWhoDropsOutHandsTheRaidOnAndTheTeamCanStillWin()
        {
            var team = await TeamAtTheGateAsync("Dropleader", WorldData.RaidTeamMinimum);
            try
            {
                var marks = await StartAsync(team);
                var heir = team.Clients[1];
                var handed = heir.Mark();
                await team.Leader.DisposeAsync();
                team.Clients.RemoveAt(0);

                await heir.ExpectSinceAsync<Msgi2Packet>(handed, p => p.Message == Game18NConstString.PlayerBecameNewRaidLeader, "the new leader named");
                var won = heir.Mark();
                await WinAsync(heir, marks[heir]);
                foreach (var member in team.Clients)
                {
                    await RewardAsync(member, member == heir ? won : marks[member]);
                }
            }
            finally
            {
                await team.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task AMemberDownAtTheGateEntersTheRaidOnTheirFeet()
        {
            await using var team = await TeamAtTheGateAsync("Carried", WorldData.RaidTeamMinimum);
            var fallen = team.Clients[1];
            var fell = fallen.Mark();
            await fallen.SendAsync(new KillPacket());
            await fallen.ExpectSinceAsync<DlgiPacket>(fell, null, "the revival question");

            var marks = await StartAsync(team);
            await fallen.ExpectSinceAsync<RevivePacket>(marks[fallen], p => p.VisualId == fallen.CharacterId, "the fallen member on their feet");
            await fallen.ExpectSinceAsync<CMapPacket>(marks[fallen], p => p.IsEntering, "the grotto entered");

            var inside = fallen.Mark();
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromSeconds(31));
            Assert.IsTrue(await fallen.NoneSinceAsync<CMapPacket>(inside, null, TimeSpan.FromSeconds(2)),
                "the unanswered revival question takes nobody out of the raid");
        }

        [TestMethod]
        public async Task NobodyJoinsARaidAlreadyUnderWay()
        {
            await using var team = await TeamAtTheGateAsync("Early", WorldData.RaidTeamMinimum);
            await using var late = await Harness.EnterAsync(await Harness.AddPlayerAsync("Late", WorldData.GlacerusEntrance,
                WorldData.GlacerusGateX, WorldData.GlacerusGateY, c => c.Level = WorldData.GlacerusLevel), OwnClock);
            await StartAsync(team);

            var asked = team.Leader.Mark();
            var waiting = late.Mark();
            await team.Leader.SendAsync(new RdPacket { Type = RdPacketType.Join, CharacterId = late.CharacterId });

            await team.Leader.ExpectSinceAsync<SayiPacket>(asked, p => p.Message == Game18NConstString.RaidAlreadyStarted, "the leader told it has begun");
            Assert.IsTrue(await late.NoneSinceAsync<Qnai2Packet>(waiting, null, TimeSpan.FromSeconds(1)), "the late player is not invited");
        }

        [TestMethod]
        public async Task TwoTeamsRunTheSameRaidEachInItsOwnRooms()
        {
            await using var first = await TeamAtTheGateAsync("Ice", WorldData.RaidTeamMinimum);
            await using var second = await TeamAtTheGateAsync("Snow", WorldData.RaidTeamMinimum);
            var firstMarks = await StartAsync(first);
            var secondMarks = await StartAsync(second);

            await WinAsync(first.Leader, firstMarks[first.Leader]);
            foreach (var member in first.Clients)
            {
                await RewardAsync(member, firstMarks[member]);
            }

            Assert.IsTrue(await second.Leader.NoneSinceAsync<RaidbfPacket>(secondMarks[second.Leader],
                p => p.Type == RaidBannerType.BossDefeated, TimeSpan.FromSeconds(2)), "the other team's raid goes on");

            await WinAsync(second.Leader, secondMarks[second.Leader]);
            foreach (var member in second.Clients)
            {
                await RewardAsync(member, secondMarks[member]);
            }
        }

        [TestMethod]
        public async Task AFallenMemberWhoDropsOutComesBackOnTheirFeet()
        {
            var team = await TeamAtTheGateAsync("Ghost", WorldData.RaidTeamMinimum);
            try
            {
                await StartAsync(team);
                var dropped = team.Players[^1];
                await FallAsync(team.Clients[^1]);
                await team.Clients[^1].DisposeAsync();
                team.Clients.RemoveAt(team.Clients.Count - 1);

                await using var back = await Harness.ComeBackAsync(dropped, OwnClock);
                await back.ExpectSinceAsync<AtPacket>(0, p => p.MapId == WorldData.GlacerusEntrance, "back at the raid's entrance");
                var stat = await back.ExpectSinceAsync<StatPacket>(0, null, "the member's bars");
                Assert.IsTrue(stat.Hp > 0, "the member comes back alive");
            }
            finally
            {
                await team.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task AfterAWonRaidTheMembersAreFreeToPartyAndTheLeaderCanOpenAnotherTeam()
        {
            await using var team = await TeamAtTheGateAsync("Again", WorldData.RaidTeamMinimum);
            var marks = await StartAsync(team);
            await WinAsync(team.Leader, marks[team.Leader]);
            await RewardAsync(team.Leader, marks[team.Leader]);
            var back = team.Clients.ToDictionary(c => c, c => c.Mark());
            await Harness.Stack.AdvanceClockAsync(OwnClock, SentBack);
            foreach (var member in team.Clients)
            {
                await BackOutsideAsync(member, back[member]);
            }

            var invited = team.Clients[2].Mark();
            await team.Clients[1].SendAsync(new PjoinPacket { RequestType = GroupRequestType.Requested, CharacterId = team.Clients[2].CharacterId });
            await team.Clients[2].ExpectSinceAsync<Dlgi2Packet>(invited, null, "a party invitation between two former raiders");
        }

        [TestMethod]
        public async Task AfterALostRaidTheLeaderCanOpenANewTeamWithAnotherSeal()
        {
            await using var team = await TeamAtTheGateAsync("Retry", WorldData.RaidTeamMinimum, seals: 2);
            await StartAsync(team);
            foreach (var member in team.Clients)
            {
                await FallAsync(member);
            }

            await StandUpAsync(team.Leader);
            var lost = team.Leader.Mark();
            await team.Leader.SendAsync(new KillPacket());
            await team.Leader.ExpectSinceAsync<Msgi2Packet>(lost, p => p.Message == Game18NConstString.TeammateDied,
                "the fall the team had no life for");
            await Task.Delay(500);
            var back = team.Leader.Mark();
            await Harness.Stack.AdvanceClockAsync(OwnClock, SentBack);
            await BackOutsideAsync(team.Leader, back);
            // The fallen leader is sent back first and stood up next; a seal used in between is refused.
            await team.Leader.ExpectSinceAsync<RevivePacket>(back, p => p.VisualId == team.Leader.CharacterId, "the leader back on their feet");

            var sealed_ = team.Leader.Mark();
            await team.Leader.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = team.Leader.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
            });
            await team.Leader.ExpectSinceAsync<MsgiPacket>(sealed_, p => p.Message == Game18NConstString.YouAreRaidLeader,
                "the leader of the lost team leads a new one");
        }

        [TestMethod]
        public async Task ARaidThatRunsOutOfTimeSendsEveryoneHomeEmptyHanded()
        {
            await using var team = await TeamAtTheGateAsync("Slow", WorldData.RaidTeamMinimum);
            var marks = await StartAsync(team);
            // The hour starts once the whole team is in, a little after the last arrival.
            await team.Leader.ExpectSinceAsync<ServerEventPacket>(marks[team.Leader], p => p.Type == EventPacketType.TSTimer, "the raid's clock");

            var late = team.Clients.ToDictionary(c => c, c => c.Mark());
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromMinutes(61));
            await Task.Delay(1000);
            await Harness.Stack.AdvanceClockAsync(OwnClock, TimeSpan.FromSeconds(121));
            foreach (var member in team.Clients)
            {
                await BackOutsideAsync(member, late[member]);
                Assert.IsTrue(await NoRewardAsync(member, marks[member]), "a raid out of time gives nothing");
            }
        }

        [TestMethod]
        public async Task AMemberWhoDropsOutAfterTheWinKeepsTheirBox()
        {
            var team = await TeamAtTheGateAsync("Winner", WorldData.RaidTeamMinimum);
            try
            {
                var marks = await StartAsync(team);
                await WinAsync(team.Leader, marks[team.Leader]);
                var dropper = team.Clients[^1];
                await RewardAsync(dropper, marks[dropper]);
                var player = team.Players[^1];
                await dropper.DisposeAsync();
                team.Clients.RemoveAt(team.Clients.Count - 1);

                var back = team.Clients.ToDictionary(c => c, c => c.Mark());
                await Harness.Stack.AdvanceClockAsync(OwnClock, SentBack);
                foreach (var member in team.Clients)
                {
                    await BackOutsideAsync(member, back[member]);
                }

                await using var returned = await Harness.ComeBackAsync(player, OwnClock);
                await returned.ExpectSinceAsync<AtPacket>(0, p => p.MapId == WorldData.GlacerusEntrance, "back at the raid's entrance");
                await returned.ExpectSinceAsync<InvPacket>(0, p => p.Type == PocketType.Etc
                    && p.IvnSubPackets?.Any(s => s.VNum == WorldData.GlacerusReward) == true, "the box still in the bag");
            }
            finally
            {
                await team.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task ALeaderSentHomeByTheirThirdFallHandsTheRaidOn()
        {
            await using var team = await TeamAtTheGateAsync("Clumsy", WorldData.RaidTeamMinimum);
            var marks = await StartAsync(team);
            var heir = team.Clients[1];
            for (var fall = 1; fall <= 2; fall++)
            {
                await FallAsync(team.Leader);
                var revived = team.Leader.Mark();
                await Harness.Stack.AdvanceClockAsync(OwnClock, Revival);
                await team.Leader.ExpectSinceAsync<RevivePacket>(revived, null, "the leader back on their feet");
            }

            var handed = heir.Mark();
            var out_ = team.Leader.Mark();
            await team.Leader.SendAsync(new KillPacket());
            await BackOutsideAsync(team.Leader, out_);
            await heir.ExpectSinceAsync<Msgi2Packet>(handed, p => p.Message == Game18NConstString.PlayerBecameNewRaidLeader, "the new leader named");

            var won = heir.Mark();
            await WinAsync(heir, marks[heir]);
            await RewardAsync(heir, won);
        }

        [TestMethod]
        public async Task AWholeTeamThatDropsOutComesBackFreeToRaidAgain()
        {
            var team = await TeamAtTheGateAsync("Blackout", WorldData.RaidTeamMinimum, seals: 2);
            try
            {
                await StartAsync(team);
                foreach (var client in team.Clients)
                {
                    await client.DisposeAsync();
                }

                team.Clients.Clear();
                foreach (var player in team.Players)
                {
                    var back = await Harness.ComeBackAsync(player, OwnClock);
                    team.Clients.Add(back);
                    await back.ExpectSinceAsync<AtPacket>(0, p => p.MapId == WorldData.GlacerusEntrance, "back at the raid's entrance");
                }

                var sealed_ = team.Leader.Mark();
                await team.Leader.SendAsync(new UseItemPacket
                {
                    VisualType = VisualType.Player, VisualId = team.Leader.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
                });
                await team.Leader.ExpectSinceAsync<MsgiPacket>(sealed_, p => p.Message == Game18NConstString.YouAreRaidLeader,
                    "the leader opens a new team");
            }
            finally
            {
                await team.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task ARaidTeamIsMarkedUntilItStartsAndOnlyItsLeaderAfterThat()
        {
            await using var team = await TeamAtTheGateAsync("Marked", WorldData.RaidTeamMinimum);
            await using var bystander = await Harness.EnterAsync(await Harness.AddPlayerAsync("Bystander", WorldData.GlacerusEntrance,
                WorldData.GlacerusGateX, WorldData.GlacerusGateY, c => c.Level = WorldData.GlacerusLevel), OwnClock);
            var member = team.Clients[1];
            var (seenInside, seenOutside) = (member.Mark(), bystander.Mark());

            await Harness.Stack.AdvanceClockAsync(OwnClock, BetweenMarks);

            await member.ExpectSinceAsync(seenInside, MarkOver(team.Leader, OwnLeader), "the team's mark over its leader");
            await member.ExpectSinceAsync(seenInside, MarkOver(member, OwnMember), "the team's mark over a member");
            await bystander.ExpectSinceAsync(seenOutside, MarkOver(team.Leader, OtherLeader), "another team's mark over its leader");
            await bystander.ExpectSinceAsync(seenOutside, MarkOver(member, OtherMember), "another team's mark over a member");
            Assert.IsFalse(bystander.Since<EffectPacket>(seenOutside).Any(p => p.Id is OwnLeader or OwnMember), "the team's own marks stay in the team");

            await StartAsync(team);
            var inside = member.Mark();
            await Harness.Stack.AdvanceClockAsync(OwnClock, BetweenMarks);
            await member.ExpectSinceAsync(inside, MarkOver(team.Leader, OwnLeader), "the mark over the leader in the raid");
            Assert.IsTrue(await member.NoneSinceAsync<EffectPacket>(inside, p => p.Id == OwnMember, TimeSpan.FromSeconds(1)),
                "no mark over the members in the raid");
        }

        private static Func<EffectPacket, bool> MarkOver(TestClient raider, short mark) =>
            p => p.EffectType == VisualType.Player && p.VisualEntityId == raider.CharacterId && p.Id == mark;
    }
}
