//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;
using SpecLight;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class TeleporterParserTests
    {
        private Mock<IDao<TeleporterDto, short>> _teleporterDao;
        private List<TeleporterDto> _existing;
        private List<TeleporterDto> _saved;
        private TeleporterParser _parser;
        private List<NpcTalkButtonDto> _buttons;

        [TestInitialize]
        public void Setup()
        {
            _existing = [];
            _saved = [];
            _teleporterDao = DaoMock.Create<TeleporterDto, short>();
            _teleporterDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(() => _existing);
            _teleporterDao.Setup(x => x.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<TeleporterDto>>()))
                .Callback<IEnumerable<TeleporterDto>>(t => _saved.AddRange(t))
                .ReturnsAsync(true);
            var mapNpcDao = DaoMock.Create<MapNpcDto, int>();
            mapNpcDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(new List<MapNpcDto>
            {
                new() { MapNpcId = 1899, MapId = 1, VNum = 330, Dialog = 11 },
                new() { MapNpcId = 2022, MapId = 1, VNum = 330, Dialog = 11 },
                new() { MapNpcId = 9821, MapId = 177, VNum = 955, Dialog = 453 },
                new() { MapNpcId = 1903, MapId = 1, VNum = 331, Dialog = 12 },
                new() { MapNpcId = 3963, MapId = 20, VNum = 956, Dialog = 440 },
                new() { MapNpcId = 5980, MapId = 49, VNum = 856, Dialog = 1, MapX = 21, MapY = 56 },
                new() { MapNpcId = 5981, MapId = 49, VNum = 856, Dialog = 1, MapX = 113, MapY = 54 },
                new() { MapNpcId = 6103, MapId = 49, VNum = 856, Dialog = 1, MapX = 21, MapY = 56 },
                new() { MapNpcId = 6104, MapId = 49, VNum = 856, Dialog = 1, MapX = 113, MapY = 54 },
                new() { MapNpcId = 6105, MapId = 49, VNum = 856, Dialog = 1, MapX = 60, MapY = 60 },
            });
            _buttons = [];
            var buttonDao = DaoMock.Create<NpcTalkButtonDto, Guid>();
            buttonDao.Setup(x => x.LoadAllAsync()).ReturnsAsync(() => _buttons);
            _parser = new TeleporterParser(_teleporterDao.Object, mapNpcDao.Object, buttonDao.Object,
                new Mock<ILogger<TeleporterParser>>().Object, TestLocalizers.Log);
        }

        [TestMethod]
        [DataRow((short)13, (short)97)]
        [DataRow((short)7, (short)88)]
        public async Task AFreeTripIsStoredAtTheTownsPlaceWhereverItWasRecordedLanding(short landedX, short landedY)
        {
            await _parser.InsertTeleportersAsync([Captured.Talk(NrunRunnerType.Teleport, 1, 1899), Captured.Arrival(20, landedX, landedY)]);

            var trip = _saved.First(t => t.MapNpcId == 1899);
            Assert.AreEqual(((short)20, (short)9, (short)92), (trip.MapId, trip.MapX, trip.MapY));
        }

        [TestMethod]
        public async Task TheCelestialSpireGuardLeadsToTheGroundFloor()
        {
            await _parser.InsertTeleportersAsync([
                Captured.Talk(NrunRunnerType.EnterCelestialSpireGroundFloor, 0, 1899),
                Captured.Arrival(2644, 6, 56),
            ]);

            var guard = _saved.First(t => t.MapNpcId == 1899);
            Assert.AreEqual((2644, 6, 56), ((int)guard.MapId, (int)guard.MapX, (int)guard.MapY));
        }

        [TestMethod]
        [DataRow(NrunRunnerType.GoToShip)]
        [DataRow(NrunRunnerType.GoToAncelloansWill)]
        [DataRow(NrunRunnerType.GoToCylloan)]
        public async Task ACylloanAirshipCaptainLeadsWhereThePassengerLanded(NrunRunnerType runner)
        {
            await _parser.InsertTeleportersAsync([
                Captured.Talk(runner, 0, 1899),
                Captured.Arrival(248, 10, 20),
            ]);

            var captain = _saved.Single(t => t.MapNpcId == 1899);
            Assert.AreEqual((runner, 248, 10, 20), (captain.Runner, (int)captain.MapId, (int)captain.MapX, (int)captain.MapY));
        }

        [TestMethod]
        public async Task TheArrivalAfterATeleportIsTheDestination()
        {
            await _parser.InsertTeleportersAsync([
                Captured.Talk(NrunRunnerType.Teleport, 1, 1899),
                new CClosePacket(),
                Captured.Arrival(20, 8, 87),
            ]);

            var teleporter = _saved.Single(s => s.MapNpcId == 1899);
            Assert.AreEqual(1, teleporter.Index);
            Assert.AreEqual(20, teleporter.MapId);
            Assert.AreEqual(9, teleporter.MapX);
            Assert.AreEqual(92, teleporter.MapY);
            Assert.AreEqual(TeleporterType.Teleporter, teleporter.Type);
        }

        [TestMethod]
        public async Task AStonesBarNamesItsDestinationAcrossTheMap()
        {
            await _parser.InsertTeleportersAsync([
                new RequestNpcPacket { Type = VisualType.Npc, TargetId = 9821 },
                new DelayPacket
                {
                    Delay = 5000,
                    Type = DelayPacketType.Button,
                    Packet = new GuriMapTeleporterPacket { DestinationX = 22, DestinationY = 72, NpcId = 9821 }
                },
            ]);

            var teleporter = _saved.Single();
            Assert.AreEqual(9821, teleporter.MapNpcId);
            Assert.AreEqual((short)177, teleporter.MapId);
            Assert.AreEqual((short)22, teleporter.MapX);
            Assert.AreEqual((short)72, teleporter.MapY);
            Assert.IsNull(teleporter.Runner);
            Assert.AreEqual(TeleporterType.TeleporterOnMapAfterBar, teleporter.Type);
        }

        [TestMethod]
        public async Task EachStoneKeepsItsOwnDestinationAndOnlyItsCopiesShareIt()
        {
            await _parser.InsertTeleportersAsync([StoneBar(5980, 22, 72), StoneBar(5981, 112, 39)]);

            Assert.AreEqual(((short)22, (short)72), Destination(5980));
            Assert.AreEqual(((short)112, (short)39), Destination(5981));
            Assert.AreEqual(((short)22, (short)72), Destination(6103));
            Assert.AreEqual(((short)112, (short)39), Destination(6104));
            Assert.IsFalse(_saved.Any(s => s.MapNpcId == 6105), "a stone standing elsewhere takes no bar of another");
        }

        private static DelayPacket StoneBar(long stoneId, short x, short y) => new()
        {
            Delay = 5000,
            Type = DelayPacketType.Button,
            Packet = new GuriMapTeleporterPacket { DestinationX = x, DestinationY = y, NpcId = stoneId }
        };

        private (short X, short Y) Destination(int mapNpcId) =>
            _saved.Where(s => s.MapNpcId == mapNpcId).Select(s => (s.MapX, s.MapY)).Single();

        [TestMethod]
        public async Task ADestinationOnTheSameMapIsMarkedSo()
        {
            await _parser.InsertTeleportersAsync([Captured.Talk(NrunRunnerType.TeleportActV, 1, 9821), Captured.Arrival(177, 148, 71)]);

            Assert.AreEqual(TeleporterType.TeleporterOnMap, _saved.Single().Type);
        }

        [TestMethod]
        public async Task OtherRunnersAndUnknownNpcsAreIgnored()
        {
            await _parser.InsertTeleportersAsync([
                Captured.Talk(NrunRunnerType.GoToArena, 0, 1899), Captured.Arrival(2006, 20, 20),
                Captured.Talk(NrunRunnerType.Teleport, 0, 5555), Captured.Arrival(1, 80, 110),
            ]);

            Assert.AreEqual(0, _saved.Count);
        }

        [TestMethod]
        public async Task AnOptionNeverTakenAtOneNpcLeadsWhereTheSameOptionLedAtAnother()
        {
            _buttons.Add(new NpcTalkButtonDto { DialogId = 12, Runner = NrunRunnerType.Teleport, Argument = 1 });
            _buttons.Add(new NpcTalkButtonDto { DialogId = 440, Runner = NrunRunnerType.Teleport, Argument = 1 });

            await _parser.InsertTeleportersAsync([Captured.Talk(NrunRunnerType.Teleport, 1, 1899), Captured.Arrival(20, 8, 87)]);

            var trip = _saved.Single(s => s.MapNpcId == 1903);
            Assert.AreEqual(((short)20, (short)9, (short)92), (trip.MapId, trip.MapX, trip.MapY));
            Assert.AreEqual(TeleporterType.Teleporter, trip.Type);
            Assert.AreEqual(TeleporterType.TeleporterOnMap, _saved.Single(s => s.MapNpcId == 3963).Type);
        }

        [TestMethod]
        public async Task AMapIdMenuOptionIsNotSharedBetweenNpcs()
        {
            _buttons.Add(new NpcTalkButtonDto { DialogId = 12, Runner = NrunRunnerType.MoveToMap, Argument = 2700 });

            await _parser.InsertTeleportersAsync([Captured.Talk(NrunRunnerType.MoveToMap, 2700, 1899), Captured.Arrival(2700, 80, 60)]);

            Assert.IsFalse(_saved.Any(s => s.MapNpcId == 1903));
        }

        [TestMethod]
        public async Task OnlyTheFirstArrivalCounts()
        {
            await _parser.InsertTeleportersAsync([
                Captured.Talk(NrunRunnerType.Teleport, 1, 1899), Captured.Arrival(20, 8, 87),
                Captured.Talk(NrunRunnerType.Teleport, 1, 1899), Captured.Arrival(145, 9, 90),
            ]);

            Assert.AreEqual(20, _saved.Single(s => s.MapNpcId == 1899).MapId);
        }

        [TestMethod]
        public async Task AMapIdMenuRecordsTheArrivalOnTheMapItNames()
        {
            await _parser.InsertTeleportersAsync([Captured.Talk(NrunRunnerType.MoveToMap, 2700, 1899), Captured.Arrival(2700, 80, 60)]);

            var teleporter = _saved.Single(s => s.MapNpcId == 1899);
            Assert.AreEqual(NrunRunnerType.MoveToMap, teleporter.Runner);
            Assert.AreEqual((short)2700, teleporter.Index);
            Assert.AreEqual((short)2700, teleporter.MapId);
        }

        [TestMethod]
        public async Task AnArrivalElsewhereIsNotTheDestinationOfAMapIdMenu()
        {
            await _parser.InsertTeleportersAsync([Captured.Talk(NrunRunnerType.MoveToMap, 2700, 1899), Captured.Arrival(20, 8, 87)]);

            Assert.AreEqual(0, _saved.Count);
        }

        [TestMethod]
        public async Task AnAtWithoutATeleportBeforeItIsNotADestination()
        {
            await _parser.InsertTeleportersAsync([Captured.Arrival(20, 8, 87), Captured.Talk(NrunRunnerType.Teleport, 1, 1899)]);

            Assert.AreEqual(0, _saved.Count);
        }

        [TestMethod]
        public async Task CopiesOfTheSameNpcShareItsDestinations()
        {
            await _parser.InsertTeleportersAsync([Captured.Talk(NrunRunnerType.Teleport, 1, 1899), Captured.Arrival(20, 8, 87)]);

            var copy = _saved.Single(s => s.MapNpcId == 2022);
            Assert.AreEqual(1, copy.Index);
            Assert.AreEqual(20, copy.MapId);
        }

        [TestMethod]
        public async Task AStoredTeleporterTakesTheCapturedDestinationInPlace()
        {
            _existing.Add(new TeleporterDto { TeleporterId = 7, MapNpcId = 1899, Runner = NrunRunnerType.Teleport, Index = 1, MapId = 20, MapX = 1, MapY = 1 });

            await _parser.InsertTeleportersAsync([Captured.Npc(330, 1899, 10, 10), Captured.Talk(NrunRunnerType.Teleport, 1, 1899), Captured.Arrival(20, 8, 87)]);

            var teleporter = _saved.Single(s => s.MapNpcId == 1899);
            Assert.AreEqual((short)7, teleporter.TeleporterId);
            Assert.AreEqual((short)9, teleporter.MapX);
            _teleporterDao.Verify(x => x.TryDeleteAsync(It.Is<IEnumerable<short>>(ids => !ids.Any())), Times.Once);
        }

        [TestMethod]
        public async Task TheTownTeleporterIsFree()
        {
            await _parser.InsertTeleportersAsync([
                Captured.Talk(NrunRunnerType.Teleport, 2, 1899),
                Captured.Arrival(20, 8, 87),
            ]);

            var teleporter = _saved.Single(s => s.MapNpcId == 1899);
            Assert.AreEqual(0L, teleporter.Fare);
            Assert.IsNull(teleporter.FareItemVNum);
            Assert.AreEqual((byte)0, teleporter.MinimumHeroLevel);
        }

        [TestMethod]
        public async Task AStoredTeleporterWithAStaleFareTakesItsFareInPlace()
        {
            _existing.Add(new TeleporterDto { TeleporterId = 7, MapNpcId = 1899, Runner = NrunRunnerType.Teleport, Index = 1, MapId = 20, MapX = 9, MapY = 92, Fare = 1_000 });

            await _parser.InsertTeleportersAsync([Captured.Npc(330, 1899, 10, 10), Captured.Talk(NrunRunnerType.Teleport, 1, 1899), Captured.Arrival(20, 8, 87)]);

            var teleporter = _saved.Single(s => s.MapNpcId == 1899);
            Assert.AreEqual((short)7, teleporter.TeleporterId);
            Assert.AreEqual(0L, teleporter.Fare);
        }

        [TestMethod]
        public void EachMenuChargesWhatItsButtonsName()
        {
            Assert.AreEqual((0L, (short?)null), TeleporterFares.Of(NrunRunnerType.TeleportActV, 1, null));
            Assert.AreEqual((0L, (short?)null), TeleporterFares.Of(NrunRunnerType.Teleport, 2, null));
            Assert.AreEqual((500L, (short?)null), TeleporterFares.Of(NrunRunnerType.GoToWeddingGazebo, 0, null));
            Assert.AreEqual((0L, (short?)null), TeleporterFares.Of(NrunRunnerType.GoToGlacerusCave, 2, null));
            Assert.AreEqual((25_000L, (short?)null), TeleporterFares.Of(NrunRunnerType.MoveToMap, 2700, TeleporterFares.CelestialLairJourneyDialog));
            Assert.AreEqual((0L, (short?)null), TeleporterFares.Of(NrunRunnerType.MoveToMap, 2700, 439));
            Assert.AreEqual((0L, (short?)TeleporterFares.RunePieceVNum), TeleporterFares.Of(NrunRunnerType.GoToGrenigasTemple, 0, null));
        }

        [TestMethod]
        public async Task TheGrenigasTempleTripTellsThePlayerTheyUsedARunePiece()
        {
            _existing.Add(new TeleporterDto { TeleporterId = 7, MapNpcId = 1899, Runner = NrunRunnerType.GoToGrenigasTemple, Index = 0, MapId = 2539, MapX = 50, MapY = 70, FareItemVNum = TeleporterFares.RunePieceVNum });

            await _parser.InsertTeleportersAsync([Captured.Npc(330, 1899, 10, 10), Captured.Talk(NrunRunnerType.GoToGrenigasTemple, 0, 1899), Captured.Arrival(2539, 50, 70)]);

            var teleporter = _saved.Single(s => s.MapNpcId == 1899);
            Assert.AreEqual((short)7, teleporter.TeleporterId);
            Assert.AreEqual(Game18NConstString.UsedRunePieceToArriveAtTempleEntrance, teleporter.ArrivalMessage);
            Assert.IsNull(TeleporterFares.ArrivalMessage(NrunRunnerType.Teleport));
        }

        [TestMethod]
        public void ChampionMenusAskForAChampionLevel()
        {
            Assert.AreEqual((byte)1, TeleporterFares.MinimumHeroLevel(NrunRunnerType.MoveToMap, 439));
            Assert.AreEqual((byte)60, TeleporterFares.MinimumHeroLevel(NrunRunnerType.MoveToMap, TeleporterFares.VolunteerDialog));
            Assert.AreEqual((byte)0, TeleporterFares.MinimumHeroLevel(NrunRunnerType.TravelToMap, null));
        }

        [TestMethod]
        public async Task ALandOfLifeEntryIsRecordedForFree()
        {
            await _parser.InsertTeleportersAsync([Captured.Talk(NrunRunnerType.EnterAdvancedLandOfLife, 0, 1899), Captured.Arrival(2751, 40, 50)]);

            var teleporter = _saved.Single(s => s.MapNpcId == 1899);
            Assert.AreEqual(NrunRunnerType.EnterAdvancedLandOfLife, teleporter.Runner);
            Assert.AreEqual((short)2751, teleporter.MapId);
            Assert.AreEqual((byte)0, teleporter.MinimumHeroLevel, "the level is the map's own rule");
            Assert.AreEqual(0L, teleporter.Fare);
        }

        [TestMethod]
        public async Task AStoredDestinationTheCaptureDoesNotShowForItsNpcIsRemoved()
        {
            _existing.Add(new TeleporterDto { TeleporterId = 7, MapNpcId = 1899, Runner = NrunRunnerType.Teleport, Index = 3, MapId = 20, MapX = 1, MapY = 1 });

            await _parser.InsertTeleportersAsync([Captured.Npc(330, 1899, 10, 10), Captured.Talk(NrunRunnerType.Teleport, 1, 1899), Captured.Arrival(20, 8, 87)]);

            _teleporterDao.Verify(x => x.TryDeleteAsync(It.Is<IEnumerable<short>>(ids => ids.SequenceEqual(new short[] { 7 }))), Times.Once);
        }

        [TestMethod]
        public async Task AStoredDestinationOfAnNpcTheCaptureDoesNotShowIsKept()
        {
            _existing.Add(new TeleporterDto { TeleporterId = 7, MapNpcId = 9821, Runner = NrunRunnerType.Teleport, Index = 3, MapId = 20, MapX = 1, MapY = 1 });

            await _parser.InsertTeleportersAsync([Captured.Talk(NrunRunnerType.Teleport, 1, 1899), Captured.Arrival(20, 8, 87)]);

            _teleporterDao.Verify(x => x.TryDeleteAsync(It.Is<IEnumerable<short>>(ids => ids.Any())), Times.Never);
        }

        [TestMethod]
        public async Task TheMenuOfADestinationIsStored()
        {
            await new Spec("A destination is stored with the runner of the menu it was picked from")
                .WhenAsync(TheTraceIs_, new IPacket[] { Captured.Talk(NrunRunnerType.TeleportActV, 1, 9821), Captured.Arrival(177, 148, 71) })
                .Then(TheDestinationOf_Option_ShouldBeUnder_, 9821, (short)1, NrunRunnerType.TeleportActV)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSameOptionOfTwoMenusIsKeptApart()
        {
            await new Spec("The same option index under two menus of one NPC gives two destinations")
                .WhenAsync(TheTraceIs_, new IPacket[]
                {
                    Captured.Talk(NrunRunnerType.Teleport, 1, 9821), Captured.Arrival(20, 8, 87),
                    Captured.Talk(NrunRunnerType.TeleportActV, 1, 9821), Captured.Arrival(177, 148, 71),
                })
                .Then(TheDestinationOf_Option_ShouldBeUnder_, 9821, (short)1, NrunRunnerType.Teleport)
                .And(TheDestinationOf_Option_ShouldBeUnder_, 9821, (short)1, NrunRunnerType.TeleportActV)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStoredDestinationWithoutAMenuTakesTheCapturedOne()
        {
            await new Spec("A destination stored without its menu is given the captured runner instead of a duplicate")
                .Given(ADestinationWithoutAMenuIsStoredFor_Option_, 1899, (short)1)
                .WhenAsync(TheTraceIs_, new IPacket[] { Captured.Talk(NrunRunnerType.Teleport, 1, 1899), Captured.Arrival(20, 8, 87) })
                .Then(TheStoredDestinationShouldNowBeUnder_, NrunRunnerType.Teleport)
                .And(DestinationsSavedFor_ShouldBe_, 1899, 1)
                .ExecuteAsync();
        }

        private const short StoredTeleporterId = 7;

        private void ADestinationWithoutAMenuIsStoredFor_Option_(int npcId, short index) =>
            _existing.Add(new TeleporterDto
            {
                TeleporterId = StoredTeleporterId, MapNpcId = npcId, Index = index, MapId = 20, MapX = 9, MapY = 92
            });

        private Task TheTraceIs_(IPacket[] packets) => _parser.InsertTeleportersAsync(packets);

        private void TheDestinationOf_Option_ShouldBeUnder_(int npcId, short index, NrunRunnerType runner) =>
            Assert.AreEqual(1, _saved.Count(s => s.MapNpcId == npcId && s.Index == index && s.Runner == runner));

        private void TheStoredDestinationShouldNowBeUnder_(NrunRunnerType runner) =>
            Assert.AreEqual(runner, _saved.Single(s => s.TeleporterId == StoredTeleporterId).Runner);

        private void DestinationsSavedFor_ShouldBe_(int npcId, int count) =>
            Assert.AreEqual(count, _saved.Count(s => s.MapNpcId == npcId));
    }
}
