//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ArenaService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Tests.Services.ArenaService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class ArenaScoreHandlerTests
    {
        private TestWorld World;
        private MapInstance _arena;
        private MapInstance _town;
        private ClientSession _alice;
        private ClientSession _bob;
        private ClientSession _carol;
        private ArenaScoreHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _alice = await InTownAsync();
            _bob = await InTownAsync();
            _carol = await InTownAsync();
            _arena = World.GetBaseMap(0);
            _arena.Map = ArenaTestMap.Create();
            _arena.MapInstanceType = MapInstanceType.ArenaInstance;
            World.UseReal<IArenaBoardService, ArenaBoardService>();
            _handler = World.Create<ArenaScoreHandler>();
        }

        private async Task<ClientSession> InTownAsync()
        {
            var session = await World.CreateSessionAsync();
            _town = World.GetBaseMap(1);
            session.Character.MapInstance = _town;
            return session;
        }

        private async Task EntersAsync(ClientSession session)
        {
            session.Character.MapInstance = _arena;
            await _handler.Handle(new MapInstanceEnteredEvent(session, _arena, _town));
        }

        private static AscrPacket Board(ClientSession session) => session.LastPackets.OfType<AscrPacket>().Last();

        [TestMethod]
        public async Task EnteringTheArenaShowsAnEmptyBoard()
        {
            await EntersAsync(_alice);

            PacketAssert.AreEqual(new AscrPacket { Type = AscrPacketType.Alone }, Board(_alice));
        }

        [TestMethod]
        public async Task AKillInTheArenaCountsForBothAndBothBoardsChange()
        {
            await EntersAsync(_alice);
            await EntersAsync(_bob);

            await _handler.Handle(new EntityDiedEvent(_bob.Character, _alice.Character));

            PacketAssert.AreEqual(new AscrPacket { CurrentKill = 1, CurrentTc = 1, ArenaKill = 1, ArenaTc = 1, Type = AscrPacketType.Alone },
                Board(_alice));
            PacketAssert.AreEqual(new AscrPacket { CurrentDie = 1, ArenaDie = 1, Type = AscrPacketType.Alone }, Board(_bob));
        }

        [TestMethod]
        public async Task AKillByAPlayersSummonCountsForThePlayer()
        {
            await EntersAsync(_alice);
            await EntersAsync(_bob);
            var wolf = World.SpawnNpc(map: _arena);
            wolf.World.AddComponent(wolf.Entity, new SummonerComponent(_alice.Character.Entity, true, null));

            await _handler.Handle(new EntityDiedEvent(_bob.Character, wolf));

            PacketAssert.AreEqual(new AscrPacket { CurrentKill = 1, CurrentTc = 1, ArenaKill = 1, ArenaTc = 1, Type = AscrPacketType.Alone },
                Board(_alice));
        }

        [TestMethod]
        public async Task DyingEndsTheKillStreak()
        {
            await EntersAsync(_alice);
            await EntersAsync(_bob);
            await _handler.Handle(new EntityDiedEvent(_bob.Character, _alice.Character));
            await _handler.Handle(new EntityDiedEvent(_bob.Character, _alice.Character));

            await _handler.Handle(new EntityDiedEvent(_alice.Character, _bob.Character));

            PacketAssert.AreEqual(new AscrPacket
            {
                CurrentKill = 2, CurrentDie = 1, ArenaKill = 2, ArenaDie = 1, Type = AscrPacketType.Alone
            }, Board(_alice));
        }

        [TestMethod]
        public async Task ANewStayStartsTheArenaRowAgainButKeepsTheFirst()
        {
            await EntersAsync(_alice);
            await EntersAsync(_bob);
            await _handler.Handle(new EntityDiedEvent(_bob.Character, _alice.Character));

            await EntersAsync(_alice);

            PacketAssert.AreEqual(new AscrPacket { CurrentKill = 1, CurrentTc = 1, Type = AscrPacketType.Alone }, Board(_alice));
        }

        [TestMethod]
        public async Task ThePartyBoardComesAndGoesWithTheParty()
        {
            var invites = World.Create<GroupInviteService>();
            var leaves = World.Create<GroupLeaveService>();
            await EntersAsync(_alice);
            await EntersAsync(_bob);

            await invites.InviteAsync(_alice.Character, _bob.Character);
            await invites.AcceptAsync(_bob.Character, _alice.Character);
            Assert.AreEqual(AscrPacketType.Group, Board(_alice).Type);

            await leaves.LeaveAsync(_bob.Character);
            Assert.AreEqual(AscrPacketType.Alone, Board(_alice).Type);
            Assert.AreEqual(AscrPacketType.Alone, Board(_bob).Type);
        }

        [TestMethod]
        public async Task GroupMembersSeeThePartysKillsAndDeaths()
        {
            var groups = new Mock<ISessionGroupFactory>();
            groups.Setup(f => f.Create()).Returns(new Mock<ISessionGroup>().Object);
            var group = new Group(GroupType.Group, groups.Object);
            var carol = _carol;
            group.JoinGroup(_alice.Character);
            group.JoinGroup(carol.Character);
            _alice.Character.Group = group;
            carol.Character.Group = group;
            await EntersAsync(_alice);
            await EntersAsync(carol);
            await EntersAsync(_bob);

            await _handler.Handle(new EntityDiedEvent(_bob.Character, _alice.Character));
            await _handler.Handle(new EntityDiedEvent(carol.Character, _bob.Character));

            var board = Board(carol);
            Assert.AreEqual(AscrPacketType.Group, board.Type);
            Assert.AreEqual((1, 1), (board.KillGroup, board.DieGroup));
        }

        [TestMethod]
        public async Task LeavingTheArenaClosesTheBoard()
        {
            await EntersAsync(_alice);
            _alice.Character.MapInstance = _town;

            await _handler.Handle(new MapInstanceEnteredEvent(_alice, _town, _arena));

            Assert.AreEqual(AscrPacketType.Close, Board(_alice).Type);
        }

        [TestMethod]
        public async Task AKillOutsideTheArenaOnlyCountsInTheFirstRow()
        {
            _alice.Character.MapInstance = _town;
            _bob.Character.MapInstance = _town;
            await _handler.Handle(new EntityDiedEvent(_bob.Character, _alice.Character));

            await EntersAsync(_alice);

            PacketAssert.AreEqual(new AscrPacket { CurrentKill = 1, CurrentTc = 1, Type = AscrPacketType.Alone }, Board(_alice));
        }
    }
}
