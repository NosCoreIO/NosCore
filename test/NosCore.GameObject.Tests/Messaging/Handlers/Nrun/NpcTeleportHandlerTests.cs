//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapEntryService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class NpcTeleportHandlerTests
    {
        private TestWorld World;
        private const int TeleporterNpcId = 100;
        private const int OtherNpcId = 101;
        private const short FareItemVNum = 2;

        private ClientSession _session;
        private Mock<IMapChangeService> _mapChangeService;
        private Mock<IRespawnService> _respawnService;
        private List<TeleporterDto> _teleporters;
        private NpcTeleportHandler _handler;
        private NrunRunnerType _runner = NrunRunnerType.Teleport;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _mapChangeService = new Mock<IMapChangeService>();
            _teleporters = new List<TeleporterDto>
            {
                new() { MapNpcId = TeleporterNpcId, Runner = NrunRunnerType.Teleport, Index = 0, MapId = 1, MapX = 81, MapY = 114 },
                new() { MapNpcId = TeleporterNpcId, Runner = NrunRunnerType.Teleport, Index = 2, MapId = 145, MapX = 13, MapY = 114, Fare = 2_000 },
                new() { MapNpcId = OtherNpcId, Runner = NrunRunnerType.Teleport, Index = 1, MapId = 20, MapX = 8, MapY = 87, Fare = 1_000 },
            };
            _session.Character.MapInstance.LoadNpcs(
                new List<MapNpcDto>
                {
                    new() { MapNpcId = TeleporterNpcId, MapId = _session.Character.MapInstance.Map.MapId, VNum = 1 },
                    new() { MapNpcId = OtherNpcId, MapId = _session.Character.MapInstance.Map.MapId, VNum = 1 },
                },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1 } }));
            _respawnService = new Mock<IRespawnService>();
            _respawnService.Setup(r => r.GetCellAround(It.IsAny<short>(), It.IsAny<short>(), It.IsAny<short>()))
                .Returns((short mapId, short x, short y) => (mapId, x, y));
            _handler = new NpcTeleportHandler(World.InventoryService, _mapChangeService.Object, _teleporters,
                Mock.Of<IMapEntryService>(s => s.CanEnterAsync(It.IsAny<ClientSession>(), It.IsAny<short>()) == Task.FromResult(true)), _respawnService.Object);
        }

        [TestMethod]
        public async Task ATripBetweenTownsEndsSomewhereAroundTheTownsPlace()
        {
            await new Spec("The free trips between towns land on a cell around the heart of the town")
                .Given(TheCellPickedAround_At_Is_, (short)1, ((short)81, (short)114), ((short)84, (short)111))
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, TeleporterNpcId)
                .Then(PlayerShouldBeSentTo_At_, (short)1, (short)84, (short)111)
                .ExecuteAsync();
        }

        private void TheCellPickedAround_At_Is_(short mapId, (short X, short Y) place, (short X, short Y) cell) =>
            _respawnService.Setup(r => r.GetCellAround(mapId, place.X, place.Y)).Returns((mapId, cell.X, cell.Y));

        [TestMethod]
        public async Task OnlyRecordedMenusAreAnswered()
        {
            await new Spec("The handler answers the menus its destinations were recorded under, and no other")
                .Then(Runner_ShouldBeAnswered_, NrunRunnerType.Teleport, true)
                .And(Runner_ShouldBeAnswered_, NrunRunnerType.GoToWeddingGazebo, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NullTargetIsIgnored()
        {
            await new Spec("A null target is a no-op")
                .Given(CharacterGoldIs_, 10_000L)
                .WhenAsync(OptionIsPickedWithoutTarget_, (short)2)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NonNpcTargetIsIgnored()
        {
            await new Spec("A target that is not an NPC is a no-op")
                .Given(CharacterGoldIs_, 10_000L)
                .WhenAsync(OptionIsPickedOnAPlayer_, (short)2)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OptionTakesThePlayerToItsRecordedDestination()
        {
            await new Spec("The second option costs 2 000 gold and lands on the destination recorded for it")
                .Given(CharacterGoldIs_, 10_000L)
                .WhenAsync(Option_IsPickedAtNpc_, (short)2, TeleporterNpcId)
                .Then(CharacterGoldShouldBe_, 8_000L)
                .And(PlayerShouldBeSentTo_At_, (short)145, (short)13, (short)114)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FirstOptionIsFree()
        {
            await new Spec("Option 0 of the town teleporter costs nothing")
                .Given(CharacterGoldIs_, 0L)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, TeleporterNpcId)
                .Then(CharacterGoldShouldBe_, 0L)
                .And(PlayerShouldBeSentTo_At_, (short)1, (short)81, (short)114)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NotEnoughGoldKeepsThePlayerHere()
        {
            await new Spec("Without the fare the player is told so and stays")
                .Given(CharacterGoldIs_, 1_999L)
                .WhenAsync(Option_IsPickedAtNpc_, (short)2, TeleporterNpcId)
                .Then(CharacterGoldShouldBe_, 1_999L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .And(PlayerShouldBeToldNotEnoughGold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherNpcsDestinationIsNotOffered()
        {
            await new Spec("An option recorded only for another NPC does nothing here")
                .Given(CharacterGoldIs_, 10_000L)
                .WhenAsync(Option_IsPickedAtNpc_, (short)1, TeleporterNpcId)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ActVTeleportCostsFiveThousandPerOption()
        {
            await new Spec("The Act V teleporters charge 5 000 gold per option index")
                .Given(CharacterGoldIs_, 20_000L)
                .And(TheMenuIsTheActVTeleporter)
                .WhenAsync(Option_IsPickedAtNpc_, (short)2, TeleporterNpcId)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(PlayerShouldBeSentTo_At_, (short)145, (short)13, (short)114)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WeddingGazeboCostsFiveHundred()
        {
            await new Spec("The wedding gazebo ferry takes 500 gold")
                .Given(CharacterGoldIs_, 1_000L)
                .And(TheMenuIsTheWeddingGazeboFerry)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, TeleporterNpcId)
                .Then(CharacterGoldShouldBe_, 500L)
                .And(PlayerShouldBeSentTo_At_, (short)1, (short)81, (short)114)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GlacerusCaveIsFree()
        {
            await new Spec("The Glacerus cave guide takes no gold")
                .Given(CharacterGoldIs_, 0L)
                .And(TheMenuIsTheGlacerusCaveGuide)
                .WhenAsync(Option_IsPickedAtNpc_, (short)2, TeleporterNpcId)
                .Then(CharacterGoldShouldBe_, 0L)
                .And(PlayerShouldBeSentTo_At_, (short)145, (short)13, (short)114)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADestinationOfAnotherMenuIsNotOffered()
        {
            await new Spec("A destination recorded under the town teleporter's menu is not reached through a free menu")
                .Given(CharacterGoldIs_, 10_000L)
                .And(TheMenuSentIsTheGlacerusCaveGuide)
                .WhenAsync(Option_IsPickedAtNpc_, (short)2, TeleporterNpcId)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATripPaidWithAnItemNamesTheMissingItem()
        {
            await new Spec("A player without the item a trip costs stays and is told which item it takes")
                .Given(TheDestinationsOfNpc_CostItem_, TeleporterNpcId, FareItemVNum)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, TeleporterNpcId)
                .Then(NoMapChangeShouldHaveBeenInvoked)
                .And(PlayerShouldBeToldItem_IsRequired, FareItemVNum)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADestinationWithoutARecordedMenuIsNotOffered()
        {
            await new Spec("A destination stored before its menu was recorded takes nobody anywhere")
                .Given(CharacterGoldIs_, 10_000L)
                .And(TheDestinationsOfNpc_HaveNoRecordedMenu, TeleporterNpcId)
                .WhenAsync(Option_IsPickedAtNpc_, (short)2, TeleporterNpcId)
                .Then(CharacterGoldShouldBe_, 10_000L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        private void TheMenuSentIsTheGlacerusCaveGuide() => _runner = NrunRunnerType.GoToGlacerusCave;

        private void TheDestinationsOfNpc_HaveNoRecordedMenu(int npcId) =>
            _teleporters.Where(s => s.MapNpcId == npcId).ToList().ForEach(s => s.Runner = null);

        private void TheDestinationsOfNpc_BelongTo_(int npcId, NrunRunnerType runner, System.Func<short, long> fare) =>
            _teleporters.Where(s => s.MapNpcId == npcId).ToList().ForEach(s =>
            {
                s.Runner = runner;
                s.Fare = fare(s.Index);
            });

        private void TheDestinationsOfNpc_CostItem_(int npcId, short vnum) =>
            _teleporters.Where(s => s.MapNpcId == npcId).ToList().ForEach(s => s.FareItemVNum = vnum);

        private void PlayerShouldBeToldItem_IsRequired(short vnum) =>
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FollowingItemRequired, 2, (int)vnum),
                _session.LastPackets.OfType<MsgiPacket>().Single());

        private void Runner_ShouldBeAnswered_(NrunRunnerType runner, bool answered) =>
            Assert.AreEqual(answered, _handler.Handles(runner));

        private void TheMenuIsTheActVTeleporter()
        {
            _runner = NrunRunnerType.TeleportActV;
            TheDestinationsOfNpc_BelongTo_(TeleporterNpcId, _runner, index => 5000L * index);
        }

        private void TheMenuIsTheWeddingGazeboFerry()
        {
            _runner = NrunRunnerType.GoToWeddingGazebo;
            TheDestinationsOfNpc_BelongTo_(TeleporterNpcId, _runner, _ => 500);
        }

        private void TheMenuIsTheGlacerusCaveGuide()
        {
            _runner = NrunRunnerType.GoToGlacerusCave;
            TheDestinationsOfNpc_BelongTo_(TeleporterNpcId, _runner, _ => 0);
        }

        private void CharacterGoldIs_(long gold) => _session.Character.Gold = gold;

        private Task Option_IsPickedAtNpc_(short index, int npcId) =>
            _handler.HandleAsync(_session, _session.Character.MapInstance.EnumerateNpcs().First(s => s.VisualId == npcId),
                new NrunPacket { Runner = _runner, Type = index, VisualType = VisualType.Npc, VisualId = npcId });

        private Task OptionIsPickedWithoutTarget_(short index) =>
            _handler.HandleAsync(_session, null,
                new NrunPacket { Runner = _runner, Type = index, VisualType = VisualType.Npc, VisualId = TeleporterNpcId });

        private Task OptionIsPickedOnAPlayer_(short index) =>
            _handler.HandleAsync(_session, new Mock<IAliveEntity>().Object,
                new NrunPacket { Runner = _runner, Type = index, VisualType = VisualType.Npc, VisualId = TeleporterNpcId });

        private void CharacterGoldShouldBe_(long expected) => Assert.AreEqual(expected, _session.Character.Gold);

        private void PlayerShouldBeSentTo_At_(short mapId, short x, short y) =>
            _mapChangeService.Verify(s => s.ChangeMapAsync(_session, mapId, x, y), Times.Once);

        private void NoMapChangeShouldHaveBeenInvoked() =>
            _mapChangeService.Verify(s => s.ChangeMapAsync(
                It.IsAny<ClientSession>(), It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Never);

        private void PlayerShouldBeToldNotEnoughGold() =>
            Assert.IsTrue(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.NotEnoughGold));
    }
}
