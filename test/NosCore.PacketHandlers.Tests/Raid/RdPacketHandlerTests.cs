//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RaidService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.PacketHandlers.Raid;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Raid
{
    [TestClass]
    public class RdPacketHandlerTests
    {
        private const long Other = 99;

        private TestWorld World;
        private Mock<IRaidTeamService> _raids;
        private Mock<IRaidBoardService> _board;
        private ClientSession _session;
        private RdPacketHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _raids = World.Freeze<Mock<IRaidTeamService>>();
            _board = World.Freeze<Mock<IRaidBoardService>>();
            _session = await World.CreateSessionAsync();
            _handler = World.Create<RdPacketHandler>();
        }

        [TestMethod]
        public async Task ALeaderNamingAPlayerInvitesThem()
        {
            await new Spec("A team leader's raid invitation invites the named player")
                .Given(TheSessionLeadsARaidTeam)
                .WhenAsync(TheSessionSends_, new RdPacket { Type = RdPacketType.Join, CharacterId = Other })
                .Then(TheRaidServiceWasAskedTo_, "invite")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnsweringAnInvitationJoins()
        {
            await new Spec("A player outside any team answering a raid invitation joins the leader")
                .WhenAsync(TheSessionSends_, new RdPacket { Type = RdPacketType.Join, CharacterId = Other, Parameter = 1 })
                .Then(TheRaidServiceWasAskedTo_, "join")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeaveKickAndDisbandReachTheirRules()
        {
            await new Spec("The raid list leaves, kicks and disbands")
                .WhenAsync(TheSessionSends_, new RdPacket { Type = RdPacketType.Leave, CharacterId = Other })
                .AndAsync(TheSessionSends_, new RdPacket { Type = RdPacketType.Kick, CharacterId = Other })
                .AndAsync(TheSessionSends_, new RdPacket { Type = RdPacketType.Disband, CharacterId = Other })
                .Then(TheRaidServiceWasAskedTo_, "leave")
                .And(TheRaidServiceWasAskedTo_, "kick")
                .And(TheRaidServiceWasAskedTo_, "disband")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLeadersYesConfirmsTheKick()
        {
            await new Spec("The answer to the kick question carries a parameter and confirms the kick")
                .WhenAsync(TheSessionSends_, new RdPacket { Type = RdPacketType.Kick, CharacterId = Other, Parameter = 1 })
                .Then(TheRaidServiceWasAskedTo_, "confirm kick")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClickingATeamOnTheBoardAsksForItsMembers()
        {
            await new Spec("Clicking a team on the raid board asks who is in it")
                .WhenAsync(TheSessionSends_, new RdPacket { Type = RdPacketType.ShowListedTeam, LeaderName = "Leader" })
                .Then(TheBoardShowsTheTeamOf_, "Leader")
                .ExecuteAsync();
        }

        private void TheBoardShowsTheTeamOf_(string leader) => _board.Verify(s => s.ShowTeamAsync(_session, leader), Times.Once);

        private void TheSessionLeadsARaidTeam() => _session.Character.Group.Raid = new ScriptedInstance();

        private void TheRaidServiceWasAskedTo_(string request)
        {
            switch (request)
            {
                case "invite":
                    _raids.Verify(s => s.InviteAsync(_session, Other), Times.Once);
                    _raids.Verify(s => s.JoinAsync(It.IsAny<ClientSession>(), It.IsAny<long>()), Times.Never);
                    break;
                case "join":
                    _raids.Verify(s => s.JoinAsync(_session, Other), Times.Once);
                    _raids.Verify(s => s.InviteAsync(It.IsAny<ClientSession>(), It.IsAny<long>()), Times.Never);
                    break;
                case "leave":
                    _raids.Verify(s => s.LeaveAsync(_session), Times.Once);
                    break;
                case "kick":
                    _raids.Verify(s => s.KickAsync(_session, Other, false), Times.Once);
                    break;
                case "confirm kick":
                    _raids.Verify(s => s.KickAsync(_session, Other, true), Times.Once);
                    break;
                default:
                    _raids.Verify(s => s.DisbandAsync(_session), Times.Once);
                    break;
            }
        }

        private Task TheSessionSends_(RdPacket packet) => _handler.ExecuteAsync(packet, _session);
    }
}
