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
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Exchanges;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class RaidTests
    {
        private const int MissionShare = 200;
        private const short Cuby = 283;
        private const short CubyBoss = 282;
        private const short CubyLever = 1135;
        private const short FieldX = 77;
        private const short FieldY = 167;
        private const short Glacerus = 2049;
        private const short GlacerusLever = 1000;
        private const short GrottoX = 13;
        private const short GrottoY = 39;
        private const short DenX = 32;
        private const short DenY = 48;

        private static Action<Character> RaidLevel => c => c.Level = WorldData.RaidLevel;

        // At full health: a raider made at this level starts with a few percent of it, which one blow can take.
        private static Action<Character> GlacerusLevel => c =>
        {
            c.Level = WorldData.GlacerusLevel;
            c.Hp = 999999;
            c.Mp = 99999;
        };

        private static Func<MsgiPacket, bool> Told(Game18NConstString message) => p => p.Message == message;

        private static Func<SayiPacket, bool> Reads(SayColorType color, Game18NConstString message) =>
            p => p.Type == color && p.Message == message;

        private static Task<Player> AtTheGateAsync(string name, short x) =>
            Harness.AddPlayerAsync(name, WorldData.JellyEntrance, x, WorldData.RaidGateY + 1, RaidLevel);

        private static async Task OpenTeamAsync(TestClient leader)
        {
            var opened = leader.Mark();
            await leader.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = leader.CharacterId, Type = PocketType.Main, Slot = 0, Mode = 0, Parameter = 0
            });
            await leader.ExpectSinceAsync(opened, Told(Game18NConstString.YouAreRaidLeader), "the leader told they lead the team");
            await leader.ExpectSinceAsync(opened, Reads(SayColorType.Yellow, Game18NConstString.YouAreRaidLeader), "the line in the leader's chat");
        }

        private static async Task JoinAsync(TestClient leader, TestClient member)
        {
            var invited = member.Mark();
            await leader.SendAsync(new RdPacket { Type = RdPacketType.Join, CharacterId = member.CharacterId });
            var invitation = await member.ExpectSinceAsync<Qnai2Packet>(invited, p => p.Question == Game18NConstString.AskJoinToTeam,
                "the invitation");
            var joined = member.Mark();
            await member.SendAsync(invitation.YesPacket ?? throw new AssertFailedException("the invitation carries no answer"));
            await member.ExpectSinceAsync<Sayi2Packet>(joined, p => p.Message == Game18NConstString.JoinedToTeam, "the member told they joined");
        }


        [TestMethod]
        public async Task ARaidSealOpensATeamOthersJoinOnInvitation()
        {
            var leaderPlayer = await AtTheGateAsync("Lead", WorldData.RaidGateX);
            await Harness.GiveAsync(leaderPlayer, WorldData.RaidSeal, 1, pocket: NoscorePocketType.Main);
            await using var leader = await Harness.EnterAsync(leaderPlayer);
            await using var bob = await Harness.EnterAsync(await AtTheGateAsync("Bob", 22));

            await OpenTeamAsync(leader);
            await JoinAsync(leader, bob);

            var started = leader.Mark();
            await leader.SendAsync(new MkRaidPacket());
            await leader.ExpectSinceAsync(started, Told(Game18NConstString.TooFewRaidMember), "the leader told the team is too small");
            Assert.IsTrue(await leader.NoneSinceAsync<AtPacket>(started, null, TimeSpan.FromSeconds(1)), "the team stays at the gate");
        }

        [TestMethod]
        public async Task JoiningATeamForARaidLimitedPerDayTellsTheWinsLeft()
        {
            var leaderPlayer = await Harness.AddPlayerAsync("Lead", WorldData.JellyEntrance, WorldData.RaidGateX,
                WorldData.RaidGateY + 1, c => c.Level = WorldData.DracoLevel);
            await Harness.GiveAsync(leaderPlayer, WorldData.DracoSeal, 1, pocket: NoscorePocketType.Main);
            await using var leader = await Harness.EnterAsync(leaderPlayer);
            await using var bob = await Harness.EnterAsync(await Harness.AddPlayerAsync("Bob", WorldData.JellyEntrance, 22,
                WorldData.RaidGateY + 1, c => c.Level = WorldData.DracoLevel));

            await OpenTeamAsync(leader);

            var joined = bob.Mark();
            await JoinAsync(leader, bob);
            PacketAssert.AreEqual(WinsLeft(bob.CharacterId), await bob.ExpectSinceAsync<SayiPacket>(joined,
                p => p.Message == Game18NConstString.DailyEntriesLimitInfo, "the joiner told their wins left"));
        }

        private static SayiPacket WinsLeft(long reader) => new()
        {
            VisualType = VisualType.Player,
            VisualId = reader,
            Type = SayColorType.Red,
            Message = Game18NConstString.DailyEntriesLimitInfo,
            ArgumentType = 8,
            Game18NArguments = { WorldData.LordDraco, WorldData.DracoWinsPerDay }
        };

        [TestMethod]
        public async Task ARaidMemberNeitherOffersNorIsOfferedATrade()
        {
            var leaderPlayer = await AtTheGateAsync("Lead", WorldData.RaidGateX);
            await Harness.GiveAsync(leaderPlayer, WorldData.RaidSeal, 1, pocket: NoscorePocketType.Main);
            await using var leader = await Harness.EnterAsync(leaderPlayer);
            await using var bob = await Harness.EnterAsync(await AtTheGateAsync("Bob", 24));
            await OpenTeamAsync(leader);

            var offering = leader.Mark();
            var offered = bob.Mark();
            await leader.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Requested, VisualId = bob.CharacterId });
            await leader.ExpectSinceAsync<InfoiPacket>(offering, p => p.Message == Game18NConstString.RaidMembersCannotTrade,
                "the raid member told they cannot trade");
            Assert.IsTrue(await bob.NoneSinceAsync<Dlgi2Packet>(offered, null, TimeSpan.FromSeconds(1)), "the other is not asked");

            var asking = bob.Mark();
            await bob.SendAsync(new ExchangeRequestPacket { RequestType = RequestExchangeType.Requested, VisualId = leader.CharacterId });
            await bob.ExpectSinceAsync<InfoiPacket>(asking, p => p.Message == Game18NConstString.CantTradeRaidMember,
                "the other told they cannot trade with a raid member");
        }

        [TestMethod]
        public async Task ALeaderAboveTheRangeIsWarnedOfNoBoxAndSeesWhoJoins()
        {
            var leaderPlayer = await Harness.AddPlayerAsync("High", WorldData.JellyEntrance, WorldData.RaidGateX,
                WorldData.RaidGateY + 1, c => c.Level = WorldData.AboveRaidLevel);
            await Harness.GiveAsync(leaderPlayer, WorldData.RaidSeal, 1, pocket: NoscorePocketType.Main);
            await using var leader = await Harness.EnterAsync(leaderPlayer);
            await using var bob = await Harness.EnterAsync(await AtTheGateAsync("Bob", 22));

            var opened = leader.Mark();
            await OpenTeamAsync(leader);
            await leader.ExpectSinceAsync<SayiPacket>(opened,
                p => p.Message == Game18NConstString.PlayerLevelDoesNotMatchRaidRequirementsToReceiveBox,
                "the leader warned that the win gives them no box");

            var joined = leader.Mark();
            await JoinAsync(leader, bob);
            await leader.ExpectSinceAsync<Sayi2Packet>(joined, p => p.Message == Game18NConstString.PlayerJoinedToTeam,
                "the leader reads who joined");
            Assert.IsTrue(await bob.NoneSinceAsync<SayiPacket>(0,
                p => p.Message == Game18NConstString.PlayerLevelDoesNotMatchRaidRequirementsToReceiveBox, TimeSpan.FromSeconds(1)),
                "a member within the range gets no warning");
        }

        [TestMethod]
        public async Task AListedTeamIsConfirmedAndALeaverIsNamedInTheChat()
        {
            var leaderPlayer = await AtTheGateAsync("Poster", WorldData.RaidGateX);
            await Harness.GiveAsync(leaderPlayer, WorldData.RaidSeal, 1, pocket: NoscorePocketType.Main);
            await using var leader = await Harness.EnterAsync(leaderPlayer);
            var leaver = await AtTheGateAsync("Leaver", 22);
            await using var bob = await Harness.EnterAsync(leaver);

            await OpenTeamAsync(leader);
            await JoinAsync(leader, bob);

            var listed = leader.Mark();
            await leader.SendAsync(new RlPacket { Type = RlPacketType.WantToRegister });
            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.AlreadyRegistered2 },
                await leader.ExpectSinceAsync<InfoiPacket>(listed, p => p.Message == Game18NConstString.AlreadyRegistered2,
                    "the leader told the team is listed"));

            var left = leader.Mark();
            await bob.SendAsync(new RdPacket { Type = RdPacketType.Leave, CharacterId = leader.CharacterId });
            PacketAssert.AreEqual(new Sayi2Packet
            {
                VisualType = VisualType.Player,
                VisualId = leader.CharacterId,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.PlayerHasLeftTeam,
                ArgumentType = 1,
                Game18NArguments = { leaver.Name }
            }, await leader.ExpectSinceAsync<Sayi2Packet>(left, p => p.Message == Game18NConstString.PlayerHasLeftTeam,
                "the leader reads who left"));
        }

        [TestMethod]
        public async Task ListingATeamCallsOtherPlayersWhoseYesOpensTheBoard()
        {
            var leaderPlayer = await AtTheGateAsync("Caller", WorldData.RaidGateX);
            await Harness.GiveAsync(leaderPlayer, WorldData.RaidSeal, 1, pocket: NoscorePocketType.Main);
            await using var leader = await Harness.EnterAsync(leaderPlayer);
            await using var carol = await Harness.EnterAsync(await AtTheGateAsync("Carol", 22));
            await OpenTeamAsync(leader);
            var listed = carol.Mark();

            await leader.SendAsync(new RlPacket { Type = RlPacketType.WantToRegister });

            PacketAssert.AreEqual(new Qnamli2Packet
            {
                Type = QnamlType.RaidListing,
                // The test client decodes the nested `rl` line with the server-side class.
                YesPacket = new ServerRlPacket(),
                Question = Game18NConstString.PlayerSearchingMembersForRaidX,
                ArgumentType = 11,
                Game18NArguments = { CubyBoss, leaderPlayer.Name },
            }, await carol.ExpectSinceAsync<Qnamli2Packet>(listed, null, "the player outside the team is called"));
            var answered = carol.Mark();
            await carol.SendAsync(new RlPacket());
            var board = await carol.ExpectSinceAsync<ServerRlPacket>(answered, null, "yes opens the raid board");
            Assert.AreEqual(1, board.Teams?.Count, "the calling team is on the board");
            var clicked = carol.Mark();
            await carol.SendAsync(new RdPacket { Type = RdPacketType.ShowListedTeam, LeaderName = leaderPlayer.Name });
            var team = await carol.ExpectSinceAsync<RdlstvPacket>(clicked, null, "clicking the team shows its members");
            Assert.AreEqual(leaderPlayer.Name, team.Members?.Single()?.Name);
        }

        [TestMethod]
        public async Task ListingATeamOverAndOverDoesNotFloodThePlayers()
        {
            await using var leader = await LeaderWithATeamAsync("Pest");
            await using var carol = await Harness.EnterAsync(await AtTheGateAsync("Carol", 22));
            var listed = carol.Mark();

            for (var i = 0; i < 5; i++)
            {
                await leader.SendAsync(new RlPacket { Type = RlPacketType.WantToRegister });
                await leader.SendAsync(new RlPacket { Type = RlPacketType.WantToUnregister });
            }

            await leader.HandledAsync();
            await carol.HandledAsync();
            Assert.AreEqual(1, carol.Since<Qnamli2Packet>(listed).Count(p => p.Type == QnamlType.RaidListing));
        }

        private static async Task<TestClient> LeaderWithATeamAsync(string name)
        {
            var leaderPlayer = await AtTheGateAsync(name, WorldData.RaidGateX);
            await Harness.GiveAsync(leaderPlayer, WorldData.RaidSeal, 1, pocket: NoscorePocketType.Main);
            var leader = await Harness.EnterAsync(leaderPlayer);
            await OpenTeamAsync(leader);
            return leader;
        }

        private static async Task BlacklistAsync(TestClient who, TestClient whom)
        {
            var listed = who.Mark();
            await who.SendAsync(new BlInsPacket { CharacterId = whom.CharacterId });
            await who.ExpectSinceAsync<BlinitPacket>(listed, p => (p.SubPackets ?? []).Any(b => b?.RelatedCharacterId == whom.CharacterId),
                "the blacklist with the other in it");
        }

        private static async Task<InfoiPacket> InviteRefusedAsync(TestClient leader, TestClient target)
        {
            var invited = leader.Mark();
            var asked = target.Mark();
            await leader.SendAsync(new RdPacket { Type = RdPacketType.Join, CharacterId = target.CharacterId });
            var refusal = await leader.ExpectSinceAsync<InfoiPacket>(invited, p => p.Message == Game18NConstString.AlreadyBlacklisted,
                "the leader told the invitation is refused");
            Assert.IsTrue(await target.NoneSinceAsync<Qnai2Packet>(asked, p => p.Question == Game18NConstString.AskJoinToTeam,
                TimeSpan.FromSeconds(1)), "the target is not asked to join");
            return refusal;
        }

        [TestMethod]
        public async Task APlayerBlockingGroupRequestsIsNotAskedToJoinATeam()
        {
            await using var leader = await LeaderWithATeamAsync("Asker");
            await using var bob = await Harness.EnterAsync(await Harness.AddPlayerAsync("Bob", WorldData.JellyEntrance, 22,
                WorldData.RaidGateY + 1, c => { c.Level = WorldData.RaidLevel; c.GroupRequestBlocked = true; }));

            var invited = leader.Mark();
            await leader.SendAsync(new RdPacket { Type = RdPacketType.Join, CharacterId = bob.CharacterId });
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.TargetGroupBlocked },
                await leader.ExpectSinceAsync(invited, Told(Game18NConstString.TargetGroupBlocked), "the leader told requests are blocked"));
            Assert.IsTrue(await bob.NoneSinceAsync<Qnai2Packet>(0, p => p.Question == Game18NConstString.AskJoinToTeam,
                TimeSpan.FromSeconds(1)), "the target is not asked to join");
        }

        [TestMethod]
        public async Task ALeaderCannotInviteSomeoneTheyBlacklisted()
        {
            await using var leader = await LeaderWithATeamAsync("Grudge");
            await using var bob = await Harness.EnterAsync(await AtTheGateAsync("Bob", 22));
            await BlacklistAsync(leader, bob);

            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.AlreadyBlacklisted }, await InviteRefusedAsync(leader, bob));
        }

        [TestMethod]
        public async Task ALeaderCannotInviteSomeoneWhoBlacklistedThem()
        {
            await using var leader = await LeaderWithATeamAsync("Shunned");
            await using var bob = await Harness.EnterAsync(await AtTheGateAsync("Bob", 22));
            await BlacklistAsync(bob, leader);

            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.AlreadyBlacklisted }, await InviteRefusedAsync(leader, bob));
        }

        private static async Task<(TestClient Leader, TestClient Member, Player MemberPlayer)> TeamOfTwoAsync(string leaderName,
            string memberName, short memberX = 22, bool inTown = false)
        {
            var leaderPlayer = await AtTheGateAsync(leaderName, WorldData.RaidGateX);
            await Harness.GiveAsync(leaderPlayer, WorldData.RaidSeal, 1, pocket: NoscorePocketType.Main);
            var leader = await Harness.EnterAsync(leaderPlayer);
            TestClient? member = null;
            try
            {
                var memberPlayer = inTown
                    ? await Harness.AddPlayerAsync(memberName, WorldData.Town, 80, 116, RaidLevel)
                    : await AtTheGateAsync(memberName, memberX);
                member = await Harness.EnterAsync(memberPlayer);
                await OpenTeamAsync(leader);
                await JoinAsync(leader, member);
                return (leader, member, memberPlayer);
            }
            catch
            {
                await leader.DisposeAsync();
                if (member != null)
                {
                    await member.DisposeAsync();
                }

                throw;
            }
        }

        private static Msgi2Packet TeamLine(Game18NConstString message, string name) => new()
        {
            Type = MessageType.Default, Message = message, ArgumentType = 1, Game18NArguments = new Game18NArguments(1) { name }
        };

        [TestMethod]
        public async Task AKickedMemberIsToldAndTheLeaderReadsWhoWasKicked()
        {
            var (leader, member, memberPlayer) = await TeamOfTwoAsync("Kicker", "Kicked");
            await using var _l = leader;
            await using var _m = member;

            await leader.ExpectSinceAsync<RaidPacket>(0, p => p.Type == 0 && p.Values?.Contains(member.CharacterId) == true,
                "the member named, so the client lets the leader kick them");

            var asked = leader.Mark();
            var told = member.Mark();
            await leader.SendAsync(new RdPacket { Type = RdPacketType.Kick, CharacterId = member.CharacterId });

            PacketAssert.AreEqual(new Qnai2Packet
            {
                YesPacket = new RdPacket { Type = RdPacketType.Kick, CharacterId = member.CharacterId, Parameter = 1 },
                Question = Game18NConstString.AskKickPlayerFromTeam,
                ArgumentType = 1,
                Game18NArguments = { memberPlayer.Name }
            }, await leader.ExpectSinceAsync<Qnai2Packet>(asked, p => p.Question == Game18NConstString.AskKickPlayerFromTeam,
                "the leader asked first"));
            Assert.IsTrue(await member.NoneSinceAsync<MsgiPacket>(told, Told(Game18NConstString.YouKickedFromTeam),
                TimeSpan.FromSeconds(1)), "nobody is kicked before the yes");

            var kicked = leader.Mark();
            await leader.SendAsync(new RdPacket { Type = RdPacketType.Kick, CharacterId = member.CharacterId, Parameter = 1 });

            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.YouKickedFromTeam },
                await member.ExpectSinceAsync(told, Told(Game18NConstString.YouKickedFromTeam), "the member told they were kicked"));
            PacketAssert.AreEqual(KickLine(leader.CharacterId, memberPlayer.Name),
                await leader.ExpectSinceAsync<Sayi2Packet>(kicked, p => p.Message == Game18NConstString.PlayerKickedFromTeam,
                    "the leader reads who was kicked"));
            PacketAssert.AreEqual(new RaidPacket { Type = 0, Values = [leader.CharacterId] },
                await leader.ExpectSinceAsync<RaidPacket>(kicked, p => p.Type == 0, "the members left to kick"));
        }

        private static Sayi2Packet KickLine(long reader, string name) => new()
        {
            VisualType = VisualType.Player,
            VisualId = reader,
            Type = SayColorType.Yellow,
            Message = Game18NConstString.PlayerKickedFromTeam,
            ArgumentType = 1,
            Game18NArguments = { name }
        };

        [TestMethod]
        public async Task AMemberOnAnotherMapCanBeKicked()
        {
            var (leader, member, memberPlayer) = await TeamOfTwoAsync("Sender", "Wanderer", inTown: true);
            await using var _l = leader;
            await using var _m = member;

            var kicked = leader.Mark();
            var told = member.Mark();
            await leader.SendAsync(new RdPacket { Type = RdPacketType.Kick, CharacterId = member.CharacterId, Parameter = 1 });

            await member.ExpectSinceAsync(told, Told(Game18NConstString.YouKickedFromTeam), "the member away told they were kicked");
            PacketAssert.AreEqual(KickLine(leader.CharacterId, memberPlayer.Name),
                await leader.ExpectSinceAsync<Sayi2Packet>(kicked, p => p.Message == Game18NConstString.PlayerKickedFromTeam,
                    "the leader reads who was kicked"));
        }

        [TestMethod]
        public async Task DisbandingReachesAMemberOnAnotherMap()
        {
            var (leader, member, _) = await TeamOfTwoAsync("Closer", "Roamer", inTown: true);
            await using var _l = leader;
            await using var _m = member;

            var heard = member.Mark();
            await leader.SendAsync(new RdPacket { Type = RdPacketType.Disband });

            await member.ExpectSinceAsync(heard, Reads(SayColorType.Red, Game18NConstString.TeamDisbanded), "the member away told the team is gone");
        }

        [TestMethod]
        [SilentRequest("rd", "only the leader's window kicks")]
        public async Task OnlyTheLeaderCanKick()
        {
            var (leader, member, _) = await TeamOfTwoAsync("Boss", "Rebel");
            await using var _l = leader;
            await using var _m = member;

            var tried = leader.Mark();
            await member.SendAsync(new RdPacket { Type = RdPacketType.Kick, CharacterId = leader.CharacterId, Parameter = 1 });

            Assert.IsTrue(await leader.NoneSinceAsync<MsgiPacket>(tried, Told(Game18NConstString.YouKickedFromTeam),
                TimeSpan.FromSeconds(1)), "a member cannot kick the leader");
        }

        [TestMethod]
        public async Task ADisbandedTeamTellsEveryMember()
        {
            var (leader, member, _) = await TeamOfTwoAsync("Breaker", "Stayer");
            await using var _l = leader;
            await using var _m = member;

            var disbanded = leader.Mark();
            var heard = member.Mark();
            await leader.SendAsync(new RdPacket { Type = RdPacketType.Disband });

            await leader.ExpectSinceAsync(disbanded, Reads(SayColorType.Red, Game18NConstString.TeamDisbanded), "the leader told the team is gone");
            await member.ExpectSinceAsync(heard, Reads(SayColorType.Red, Game18NConstString.TeamDisbanded), "the member told the team is gone");
        }

        [TestMethod]
        public async Task ALeaderWhoLeavesHandsTheTeamOn()
        {
            var (leader, member, memberPlayer) = await TeamOfTwoAsync("Quitter", "Heir");
            await using var _l = leader;
            await using var _m = member;

            var handed = member.Mark();
            await leader.SendAsync(new RdPacket { Type = RdPacketType.Leave, CharacterId = member.CharacterId });

            PacketAssert.AreEqual(TeamLine(Game18NConstString.PlayerBecameNewRaidLeader, memberPlayer.Name),
                await member.ExpectSinceAsync<Msgi2Packet>(handed, p => p.Message == Game18NConstString.PlayerBecameNewRaidLeader,
                    "the member told who leads now"));
        }

        // A portal waits for a walk after the character arrived, and a few seconds after its last one.
        private static async Task StepOntoTheGateAsync(TestClient client, short fromX)
        {
            await Steps.WalkToAsync(client, fromX, WorldData.RaidGateY + 1, WorldData.RaidGateX, WorldData.RaidGateY);
            await Task.Delay(TimeSpan.FromSeconds(4));
        }

        [TestMethod]
        public async Task AGateWithoutATeamAsksForOneFirst()
        {
            await using var walker = await Harness.EnterAsync(await AtTheGateAsync("Loner", WorldData.RaidGateX));
            await StepOntoTheGateAsync(walker, WorldData.RaidGateX);
            var stepped = walker.Mark();

            await walker.SendAsync(new PreqPacket());

            await walker.ExpectSinceAsync(stepped, Reads(SayColorType.BubbleOnly, Game18NConstString.CreateTeamFirst), "the walker told to make a team");
        }

        [TestMethod]
        public async Task OnlyTheLeaderOpensTheGate()
        {
            var (leader, member, _) = await TeamOfTwoAsync("Opener", "Pusher", (short)(WorldData.RaidGateX + 1));
            await using var _l = leader;
            await using var _m = member;
            await StepOntoTheGateAsync(member, (short)(WorldData.RaidGateX + 1));
            var stepped = member.Mark();

            await member.SendAsync(new PreqPacket());

            await member.ExpectSinceAsync(stepped, Reads(SayColorType.BubbleOnly, Game18NConstString.LeaderMustLeadRaid), "the member sent back to the leader");
            Assert.IsTrue(await member.NoneSinceAsync<QnaiPacket>(stepped, null, TimeSpan.FromSeconds(1)), "the member is not asked to start");
        }

        private static async Task<List<TestClient>> StartTeamAsync(List<Player> players, List<TestClient> team)
        {
            foreach (var player in players)
            {
                team.Add(await Harness.EnterAsync(player));
            }

            await OpenTeamAsync(team[0]);
            foreach (var member in team.Skip(1))
            {
                await JoinAsync(team[0], member);
            }

            return team;
        }

        private static int CountSince(TestClient client, int mark, VisualType type, short vNum) =>
            client.Since<InPacket>(mark).Count(p => p.VisualType == type && p.VNum == vNum.ToString());

        [TestMethod]
        public async Task TheCubyRaidStartsInTheFieldWithTheSquareShutBehindItsObjectives()
        {
            var players = new List<Player>();
            for (var i = 0; i < WorldData.RaidTeamMinimum; i++)
            {
                players.Add(await AtTheGateAsync("Cuber", (short)(WorldData.RaidGateX + 2 * i)));
            }

            await Harness.GiveAsync(players[0], WorldData.RaidSeal, 1, pocket: NoscorePocketType.Main);
            var team = new List<TestClient>();
            try
            {
                await StartTeamAsync(players, team);
                var leader = team[0];
                var started = leader.Mark();
                await leader.SendAsync(new MkRaidPacket());
                await leader.ExpectSinceAsync<AtPacket>(started, p => p.MapId == WorldData.JellyField
                    && p.PositionX == FieldX && p.PositionY == FieldY, "the leader in the field");
                await leader.ExpectSinceAsync<GpPacket>(started, p => p.SourceX == 154 && p.SourceY == 11
                    && p.PortalType == PortalType.Closed, "the shut way to the square");

                var waited = System.Diagnostics.Stopwatch.StartNew();
                while ((CountSince(leader, started, VisualType.Monster, Cuby) < 11 || CountSince(leader, started, VisualType.Object, CubyLever) < 3)
                    && waited.Elapsed < TestClient.DefaultTimeout)
                {
                    await Task.Delay(100);
                }

                Assert.AreEqual(11, CountSince(leader, started, VisualType.Monster, Cuby), "the eleven Cubies in the field");
                Assert.AreEqual(3, CountSince(leader, started, VisualType.Object, CubyLever), "the three levers that count");
            }
            finally
            {
                foreach (var raider in team)
                {
                    await raider.DisposeAsync();
                }
            }
        }

        [TestMethod]
        public async Task AFallenMemberCanStillStopTheRaid()
        {
            var players = new List<Player>();
            for (var i = 0; i < WorldData.RaidTeamMinimum; i++)
            {
                players.Add(await Harness.AddPlayerAsync("Quitter", WorldData.JellyEntrance, (short)(WorldData.RaidGateX + 2 * i),
                    WorldData.RaidGateY + 1, RaidLevel, AuthorityType.GameMaster));
            }

            await Harness.GiveAsync(players[0], WorldData.RaidSeal, 1, pocket: NoscorePocketType.Main);
            var team = new List<TestClient>();
            try
            {
                await StartTeamAsync(players, team);
                var leader = team[0];
                var quitter = team[1];
                var started = quitter.Mark();
                await leader.SendAsync(new MkRaidPacket());
                await quitter.ExpectSinceAsync<AtPacket>(started, p => p.MapId == WorldData.JellyField, "the member in the field");

                var fell = quitter.Mark();
                await quitter.SendAsync(new KillPacket());
                await quitter.ExpectSinceAsync<InfoiPacket>(fell, null, "the fallen member told of their revival");

                var stopped = quitter.Mark();
                await quitter.SendAsync(new RxitPacket { State = RxitPacketType.LeaveInstance });
                await quitter.ExpectSinceAsync<AtPacket>(stopped, p => p.MapId == WorldData.JellyEntrance, "the fallen member back at the gate");
            }
            finally
            {
                foreach (var raider in team)
                {
                    await raider.DisposeAsync();
                }
            }
        }

        [TestMethod]
        public async Task ATeamThatBeatsTheBossIsRewardedAndAdvancesItsFamilyMission()
        {
            var players = new List<Player>();
            for (var i = 0; i < WorldData.RaidTeamMinimum; i++)
            {
                players.Add(await Harness.AddPlayerAsync("Raider", WorldData.GlacerusEntrance, (short)(WorldData.GlacerusGateX + 2 * i),
                    WorldData.GlacerusGateY + 1, GlacerusLevel));
                await Harness.GiveAsync(players[i], new WearableInstance { ItemVNum = WorldData.MysticalGlacierStone, Amount = 1 },
                    NoscorePocketType.Wear, (short)EquipmentType.Amulet);
            }

            await Harness.GiveAsync(players[0], WorldData.GlacerusSeal, 1, pocket: NoscorePocketType.Main);
            var family = await Harness.AddFamilyAsync(players[0], players.Skip(1).ToArray());
            var team = new List<TestClient>();
            try
            {
                await StartTeamAsync(players, team);
                var leader = team[0];
                var started = leader.Mark();
                await leader.SendAsync(new MkRaidPacket());
                await leader.ExpectSinceAsync<AtPacket>(started, p => p.MapId == WorldData.GlacerusGrotto
                    && p.PositionX == GrottoX && p.PositionY == GrottoY, "the leader in the grotto");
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
                var won = leader.Mark();
                await Steps.KillAsync(leader, boss.VisualId);

                foreach (var raider in team)
                {
                    await raider.ExpectSinceAsync<IvnPacket>(raider == leader ? won : 0,
                        p => p.Type == PocketType.Etc && p.IvnSubPackets?.Any(s => s.VNum == WorldData.GlacerusReward) == true,
                        "the raid's reward in the bag");
                    await raider.ExpectSinceAsync<SayiPacket>(raider == leader ? won : 0,
                        p => p.Message == Game18NConstString.RaidBoxReceived, "the raid box line");
                }

                Assert.AreEqual(WorldData.RaidTeamMinimum, await MissionProgressAsync(family.FamilyId),
                    "every member counts once towards the family's raid mission");
                foreach (var raider in team)
                {
                    await raider.ExpectSinceAsync<SayiPacket>(0, p => p.Message == Game18NConstString.RecivedActionPoints
                        && p.Game18NArguments.Cast<object>().Any(a => a.ToString() == MissionShare.ToString()), "the share of the mission's experience");
                }

                await using var context = Harness.Database.CreateContext();
                var shares = await context.Set<FamilyCharacter>().AsNoTracking().Where(m => m.FamilyId == family.FamilyId)
                    .Select(m => m.Experience).ToListAsync();
                CollectionAssert.AreEqual(Enumerable.Repeat(MissionShare, WorldData.RaidTeamMinimum).ToList(), shares,
                    "every raider's own count of what they brought the family");
            }
            finally
            {
                foreach (var raider in team)
                {
                    await raider.DisposeAsync();
                }
            }
        }

        private static async Task<int> MissionProgressAsync(long familyId)
        {
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                await using (var context = Harness.Database.CreateContext())
                {
                    var progress = await context.Set<FamilyQuestProgress>().AsNoTracking()
                        .Where(p => p.FamilyId == familyId && p.QuestId == WorldData.RaidMissionId)
                        .Select(p => (int?)p.Progress).SingleOrDefaultAsync();
                    if (progress >= WorldData.RaidTeamMinimum || waited.Elapsed > TimeSpan.FromSeconds(30))
                    {
                        return progress ?? 0;
                    }
                }

                await Task.Delay(250);
            }
        }
    }
}
