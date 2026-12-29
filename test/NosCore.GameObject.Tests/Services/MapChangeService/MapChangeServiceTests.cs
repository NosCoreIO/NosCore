//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using Moq;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MovementService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Tests.Shared;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.GroupService;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using SpecLight;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.GameObject.Services.ChannelService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Tests.Services.MapChangeService
{
    [TestClass]
    public class MapChangeServiceTests
    {
        private TestWorld World;
        private static readonly ILogger<NosCore.GameObject.Services.MapChangeService.MapChangeService> Logger = new Mock<ILogger<NosCore.GameObject.Services.MapChangeService.MapChangeService>>().Object;
        private IMapChangeService Service;
        private ClientSession Session;
        private Mock<IMinilandService> MinilandService;
        private readonly Mock<GameObject.Services.ScriptedInstanceService.IScriptedInstanceService> ScriptedInstances = new();
        private readonly Mock<IChannelService> ChannelService = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(0);

            var minilandService = new Mock<IMinilandService>();
            MinilandService = minilandService;
            minilandService.Setup(s => s.GetMinilandPortals(It.IsAny<long>()))
                .Returns(new System.Collections.Generic.List<Map.Portal>());

            World.Inject(minilandService.Object);
            World.Inject(ScriptedInstances.Object);
            World.Inject(ChannelService.Object);
            World.Inject(new Mock<IGameEventDispatcher>().Object);
            World.Inject(new Mock<NosCore.GameObject.Services.BattleService.IBattleStatsProvider>().Object);
            World.Inject(new Mock<NosCore.GameObject.Services.FactionWarService.IFactionWarService>().Object);
            World.Inject<NosCore.GameObject.Services.BattleService.IRandomProvider>(new NosCore.GameObject.Services.BattleService.RandomProvider());
            World.Inject<NosCore.GameObject.Services.ExperienceService.ILevelService>(World.Create<NosCore.GameObject.Services.ExperienceService.LevelService>());
            World.Inject<NosCore.GameObject.Services.MateService.IPartnerSkillCatalog>(World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            Exchange = World.Create<NosCore.GameObject.Services.ExchangeService.ExchangeService>();
            World.Inject(Exchange);
            World.Inject(Logger);
            Service = World.Create<GameObject.Services.MapChangeService.MapChangeService>();
        }

        private NosCore.GameObject.Services.ExchangeService.IExchangeService Exchange;

        [TestMethod]
        [DataRow(0)]
        [DataRow(38_482)]
        public async Task ArrivalShowsTheCurrentFullnessEvenWhenEmpty(int points)
        {
            Session.Character.Fullness = points;
            Session.LastPackets.Clear();

            await Service.ChangeMapInstanceAsync(Session, World.GetBaseMap(1).MapInstanceId, 12, 12);

            PacketAssert.AreEqual(new FoodPacket { FoodValue = points }, Session.LastPackets.OfType<FoodPacket>().Single());
        }

        [TestMethod]
        public async Task ChangingMapClosesAnOpenTradeForBothSides()
        {
            var partner = await World.CreateSessionAsync();
            Assert.IsTrue(Exchange.OpenExchange(Session.Character, partner.Character));
            Session.LastPackets.Clear();
            partner.LastPackets.Clear();

            await Service.ChangeMapInstanceAsync(Session, World.GetBaseMap(1).MapInstanceId, 12, 12);

            Assert.IsFalse(Session.Character.InExchange);
            Assert.IsFalse(partner.Character.InExchange);
            var closed = new NosCore.Packets.ServerPackets.Exchanges.ExcClosePacket { Type = ExchangeResultType.Failure };
            PacketAssert.AreEqual(closed, Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Exchanges.ExcClosePacket>().Single());
            PacketAssert.AreEqual(closed, partner.LastPackets.OfType<NosCore.Packets.ServerPackets.Exchanges.ExcClosePacket>().Single());
        }

        [TestMethod]
        public async Task ChangingToNonExistentMapShouldNotChangeMapInstance()
        {
            await new Spec("Changing to non-existent map should not change map instance")
                .Given(CharacterIsOnMap)
                .WhenAsync(ChangingToNonExistentMap)
                .Then(MapInstanceShouldNotChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMapBeingTornDownLeavesThePlayerWhereTheyStandWithTheirTrade()
        {
            var before = Session.Character.MapInstance;
            Assert.IsTrue(Exchange.OpenExchange(Session.Character, (await World.CreateSessionAsync()).Character));
            World.GetBaseMap(1).Door.TryClose(() => true);

            await Service.ChangeMapInstanceAsync(Session, World.GetBaseMap(1).MapInstanceId, 12, 12);

            Assert.AreSame(before, Session.Character.MapInstance);
            Assert.IsTrue(Session.Character.InExchange);
        }

        [TestMethod]
        public async Task ADisconnectDuringTheTransferReportsFailureAndSkipsLocalEntry()
        {
            var before = Session.Character.MapInstance;
            ChannelService.Setup(s => s.TryMoveToHostAsync(Session, World.GetBaseMap(TestWorld.ShopMapId), 12, 25))
                .Callback(() => Session.Life.TryFire(SessionTrigger.Close)).ReturnsAsync(false);

            Assert.IsFalse(await Service.TryChangeMapAsync(Session, TestWorld.ShopMapId, 12, 25));
            Assert.AreSame(before, Session.Character.MapInstance);
        }

        [TestMethod]
        public async Task ATripToAClosedDestinationReportsFailure()
        {
            var before = Session.Character.MapInstance;
            World.GetBaseMap(TestWorld.ShopMapId).Door.TryClose(() => true);

            Assert.IsFalse(await Service.TryChangeMapAsync(Session, TestWorld.ShopMapId, 12, 25));
            Assert.AreSame(before, Session.Character.MapInstance);
        }

        [TestMethod]
        public async Task AMapStaysOpenUntilThePlayerComingInHasArrived()
        {
            var destination = World.GetBaseMap(1);
            var tornDown = false;
            MinilandService.Setup(s => s.GetMinilandPortals(It.IsAny<long>()))
                .Callback(() => tornDown |= destination.Door.TryClose(() => true)).Returns([]);

            await Service.ChangeMapInstanceAsync(Session, destination.MapInstanceId, 12, 12);

            Assert.IsFalse(tornDown);
            Assert.AreSame(destination, Session.Character.MapInstance);
            Assert.IsTrue(destination.Door.TryClose(() => true), "the door is let go once the player is in");
        }

        [TestMethod]
        public async Task AMapHostedByAnotherChannelMovesThePlayerThere()
        {
            await new Spec("A map hosted by another channel moves the player there")
                .Given(CharacterIsOnMap)
                .And(GlacernonIsHostedByTheAct4Channel)
                .WhenAsync(ChangingToGlacernon)
                .Then(ThePlayerIsSentToTheAct4ChannelOnGlacernon)
                .And(MapInstanceShouldNotChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMapThisChannelHostsIsEnteredHere()
        {
            await new Spec("A map this channel hosts is entered here")
                .Given(CharacterIsOnMap)
                .WhenAsync(ChangingToGlacernon)
                .Then(ThePlayerStaysOnThisChannel)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingMapWithNullCoordinatesShouldNotCrash()
        {
            await new Spec("Changing map with null coordinates should not crash")
                .WhenAsync(ChangingMapWithNullCoordinates)
                .Then(NoExceptionShouldBeThrown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ServiceCanBeConstructed()
        {
            await new Spec("Service can be constructed")
                .Then(ServiceShouldNotBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MapAccessorReturnsValidMaps()
        {
            await new Spec("Map accessor returns valid maps")
                .Then(Map0ShouldExist)
                .And(Map1ShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingToBaseMapInstanceUpdatesMapId()
        {
            await new Spec("Changing to a BaseMap instance makes the new map the character's own")
                .Given(CharacterIsOnMap)
                .WhenAsync(ChangingToBaseMap1)
                .Then(CharacterMapIdShouldBe_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingToNonBaseInstanceKeepsMapIdUnchanged()
        {
            await new Spec("Changing to a non-base instance leaves character.MapId at its previous base-map value")
                .Given(CharacterIsOnMap)
                .WhenAsync(ChangingToBaseMap1)
                .AndAsync(ChangingToMinilandInstance)
                .Then(CharacterMapIdShouldBe_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TimeSpaceStonesAreOnlyPlacedOnTheOpenWorld()
        {
            await ChangingToBaseMap1();
            ScriptedInstances.Verify(s => s.GenerateWp(1, It.IsAny<byte>(), It.IsAny<IReadOnlySet<short>>()), Times.Once);

            await ChangingToMinilandInstance();
            ScriptedInstances.Verify(s => s.GenerateWp(It.IsAny<short>(), It.IsAny<byte>(), It.IsAny<IReadOnlySet<short>>()), Times.Once);
        }

        private sealed class EmptyScript : NosCore.Instances.Abstractions.InstanceScript;

        private GameObject.Services.ScriptedInstanceService.ScriptedInstanceRun Run() =>
            new(World.CreateTimeSpaceRunHost(new GameObject.Services.ScriptedInstanceService.ScriptedInstance()),
                new EmptyScript(),
                new System.Collections.Generic.Dictionary<int, MapInstance>(),
                new GameObject.Services.BattleService.NpcMonsterCatalog([]),
                new GameObject.Services.BattleService.RandomProvider(), World.Clock, World.Clock, World.SessionRegistry,
                World.Create<GameObject.Services.BattleService.AggroService>(),
                World.Create<GameObject.Services.MapItemGenerationService.ItemThrowService>(), NullLogger.Instance, World.LogLanguageLocalizer, World.GameLanguageLocalizer, System.TimeSpan.FromSeconds(30), World.ScriptVerbs);

        [TestMethod]
        public async Task WalkingIntoTheNextRoomKeepsTheTimeSpaceRunning()
        {
            var run = Run();
            ScriptedInstances.Setup(s => s.GetRun(It.IsAny<System.Guid>())).Returns(run);

            await ChangingToBaseMap1();

            ScriptedInstances.Verify(s => s.DisposeIfEmptyAsync(It.IsAny<GameObject.Services.ScriptedInstanceService.ScriptedInstanceRun>(), null), Times.Never);
        }

        [TestMethod]
        public async Task LeavingATimeSpaceDisposesItsRunWhenEmpty()
        {
            var run = Run();
            var current = Session.Character.MapInstance.MapInstanceId;
            ScriptedInstances.Setup(s => s.GetRun(current)).Returns(run);

            await ChangingToBaseMap1();

            ScriptedInstances.Verify(s => s.DisposeIfEmptyAsync(run, null), Times.Once);
        }

        [TestMethod]
        public async Task AVisitLastsThroughTheRoomsOfTheRunAndEndsOutside()
        {
            var run = Run();
            var (first, second) = (World.GetBaseMap(1).MapInstanceId, Session.Character.MapInstance.MapInstanceId);
            ScriptedInstances.Setup(s => s.GetRun(first)).Returns(run);

            await Service.VisitAsync(Session, first, 12, 12);
            Assert.IsTrue(run.IsVisitedBy(Session.Character));

            ScriptedInstances.Setup(s => s.GetRun(second)).Returns(run);
            await Service.ChangeMapInstanceAsync(Session, second, 12, 12);
            Assert.IsTrue(run.IsVisitedBy(Session.Character));

            ScriptedInstances.Setup(s => s.GetRun(first)).Returns((GameObject.Services.ScriptedInstanceService.ScriptedInstanceRun?)null);
            await Service.ChangeMapInstanceAsync(Session, first, 12, 12);
            Assert.IsFalse(run.IsVisitedBy(Session.Character));
        }

        [TestMethod]
        public async Task APlayerOfTheRunWhoTeleportsInsideItStaysItsPlayer()
        {
            var run = Run();
            ScriptedInstances.Setup(s => s.GetRun(It.IsAny<System.Guid>())).Returns(run);

            await Service.VisitAsync(Session, World.GetBaseMap(1).MapInstanceId, 12, 12);

            Assert.IsFalse(run.IsVisitedBy(Session.Character));
        }

        [TestMethod]
        public async Task ARaidMemberWhoTeleportsToTheirTeamPlaysTheRaid()
        {
            var run = Run();
            var room = World.GetBaseMap(1).MapInstanceId;
            ScriptedInstances.Setup(s => s.GetRun(room)).Returns(run);
            Session.Character.Group.RaidRun = run;

            await Service.VisitAsync(Session, room, 12, 12);

            Assert.IsFalse(run.IsVisitedBy(Session.Character));
        }

        [TestMethod]
        public async Task WhatIsBeingDigestedSurvivesAMapChange()
        {
            await new Spec("The digestion state moves with the character to the new map")
                .Given(CharacterIsOnMap)
                .And(TheCharacterIsDigesting)
                .WhenAsync(ChangingToBaseMap1)
                .Then(TheSameDigestionStateShouldStillBeAttached)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingMapClosesEveryWarehouseWindow()
        {
            await new Spec("Changing map closes every warehouse window")
                .Given(CharacterIsOnMap)
                .And(EveryWarehouseWindowIsOpen)
                .WhenAsync(ChangingToBaseMap1)
                .Then(NoWarehouseWindowIsOpen)
                .ExecuteAsync();
        }

        private void EveryWarehouseWindowIsOpen()
        {
            Session.Character.OpenWarehouse(WarehouseType.Warehouse);
            Session.Character.OpenWarehouse(WarehouseType.PetWarehouse);
            Session.Character.OpenWarehouse(WarehouseType.FamilyWareHouse);
        }

        private void NoWarehouseWindowIsOpen()
        {
            Assert.IsFalse(Session.Character.IsWarehouseOpen(WarehouseType.Warehouse));
            Assert.IsFalse(Session.Character.IsWarehouseOpen(WarehouseType.PetWarehouse));
            Assert.IsFalse(Session.Character.IsWarehouseOpen(WarehouseType.FamilyWareHouse));
        }

        private DigestionState _digestion;

        private void TheCharacterIsDigesting()
        {
            _digestion = Session.Character.Digestion;
            Assert.IsNotNull(_digestion);
            _digestion.Snack.Add(50, 50);
        }

        private void TheSameDigestionStateShouldStillBeAttached()
        {
            Assert.AreSame(_digestion, Session.Character.Digestion);
            Assert.IsFalse(Session.Character.Digestion.Snack.IsEmpty);
        }

        [TestMethod]
        public async Task AMapChangeListsThePetInThePartyPanel()
        {
            var pet = TestMates.Pet(Session.Character.CharacterId);
            Session.Character.Mates[pet.MateTransportId] = pet;
            AlreadyOnAMap();

            await ChangingToBaseMap1();

            var pinit = Session.LastPackets.OfType<PinitPacket>().Last();
            Assert.IsTrue(pinit.PinitSubPackets.NotNull().Any(s => s.NotNull().VisualId == pet.MateTransportId));
            Assert.IsNotNull(pet.Entity, "the pet must be on the new map before the panel names it");
        }

        [TestMethod]
        public async Task EnteringTheGameHandsEachTeamMateToItsOwnerBeforeDrawingIt()
        {
            var pet = TestMates.Pet(Session.Character.CharacterId);
            Session.Character.Mates[pet.MateTransportId] = pet;
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var sent = Session.LastPackets.ToList();
            PacketAssert.AreEqual(new CtlPacket { Type = VisualType.Npc, PetId = pet.MateTransportId, Action = 3, Unknown = 0 },
                sent.OfType<CtlPacket>().Single());
            Assert.IsTrue(World.GetBaseMap(1).LastPackets.OfType<InPacket>()
                .Any(p => p.VisualType == VisualType.Npc && p.VisualId == pet.MateTransportId));
        }

        [TestMethod]
        public async Task EnteringTheGameLeavesThePartyPanelToTheWorldEntry()
        {
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            Assert.IsFalse(Session.LastPackets.OfType<PinitPacket>().Any());
        }

        [TestMethod]
        public async Task EnteringTheGameResetsTheCharacterInfoRightAfterIt()
        {
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var sent = Session.LastPackets.ToList();
            Assert.AreEqual(sent.FindIndex(p => p is CInfoPacket) + 1, sent.FindIndex(p => p is CInfoResetPacket));
        }

        [TestMethod]
        public async Task ChangingMapInGameNeitherResetsTheCharacterInfoNorSkipsThePanel()
        {
            AlreadyOnAMap();
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            Assert.IsFalse(Session.LastPackets.OfType<CInfoResetPacket>().Any());
            Assert.AreEqual(1, Session.LastPackets.OfType<PinitPacket>().Count());
        }

        [TestMethod]
        public async Task ChangingMapInGameDrawsTheTeamMateWithoutACtl()
        {
            var pet = TestMates.Pet(Session.Character.CharacterId);
            Session.Character.Mates[pet.MateTransportId] = pet;
            AlreadyOnAMap();
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            Assert.IsNotNull(pet.Entity);
            Assert.IsFalse(Session.LastPackets.OfType<CtlPacket>().Any());
        }

        [TestMethod]
        public async Task NosMatesAtHomeAreNotHandedToTheirOwnerOnEnteringTheGame()
        {
            var ownerId = Session.Character.CharacterId;
            MinilandService.Setup(s => s.GetMinilandFromMapInstanceId(World.MinilandId))
                .Returns(new Miniland { OwnerId = ownerId });
            var home = TestMates.Pet(ownerId, false);
            Session.Character.Mates[home.MateTransportId] = home;
            Session.LastPackets.Clear();

            await ChangingToMinilandInstance();

            Assert.IsNotNull(home.Entity);
            Assert.IsFalse(Session.LastPackets.OfType<CtlPacket>().Any());
        }

        [TestMethod]
        public async Task NosMatesAtHomeStandInTheOwnersMiniland()
        {
            var ownerId = Session.Character.CharacterId;
            MinilandService.Setup(s => s.GetMinilandFromMapInstanceId(World.MinilandId))
                .Returns(new Miniland { OwnerId = ownerId });
            var home = TestMates.Pet(ownerId, false);
            home.MapX = 4;
            home.MapY = 1;
            Session.Character.Mates[home.MateTransportId] = home;
            AlreadyOnAMap();

            await ChangingToMinilandInstance();

            Assert.IsNotNull(home.Entity);
            Assert.AreEqual(((short)4, (short)1), (home.Entity.NotNull().PositionX, home.Entity.NotNull().PositionY));
            Assert.IsFalse(Session.LastPackets.OfType<PinitPacket>().Last().PinitSubPackets.NotNull()
                .Any(s => s.NotNull().VisualId == home.MateTransportId), "a NosMate at home is not in the party panel");
        }

        [TestMethod]
        public async Task NosMatesAtHomeStayOffOtherMaps()
        {
            var home = TestMates.Pet(Session.Character.CharacterId, false);
            Session.Character.Mates[home.MateTransportId] = home;

            await ChangingToBaseMap1();

            Assert.IsNull(home.Entity);
        }

        [TestMethod]
        public async Task InAGroupThePanelArrivesBeforeTheMembersBars()
        {
            var other = await World.CreateSessionAsync();
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            Session.Character.JoinGroup(group);
            other.Character.JoinGroup(group);
            AlreadyOnAMap();
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var sent = Session.LastPackets.ToList();
            var panel = sent.FindLastIndex(p => p is PinitPacket);
            var firstBar = sent.FindIndex(p => p is PstPacket s && s.Type == VisualType.Player);
            Assert.IsTrue(panel >= 0 && firstBar > panel, "a pinit rebuilds the panel, so bars sent before it are lost");
        }

        [TestMethod]
        public async Task TheArrivingPlayerIsToldTheirOwnTitleSizeAndFamily()
        {
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var sent = Session.LastPackets.ToList();
            var me = Session.Character.VisualId;
            var titInfo = sent.FindIndex(p => p is TitleInfoPacket t && t.VisualId == me);
            var enteredMap = sent.FindIndex(p => p is CMapPacket { IsEntering: true });
            Assert.IsTrue(titInfo >= 0 && titInfo < enteredMap, "their own titinfo comes before the c_map that enters the map");
            PacketAssert.AreEqual(Session.Character.GenerateCharSc(), sent.OfType<CharScPacket>().Single(p => p.VisualId == me));
            PacketAssert.AreEqual(Session.Character.GenerateGidx(), sent.OfType<GidxPacket>().Single(p => p.VisualId == me));
        }

        [TestMethod]
        public async Task AMapShownOnAnotherMapsGridHasTheClientLoadThatGrid()
        {
            // The Grey Soulstone's room: at 2107, then c_map 0 2112 1.
            World.GetBaseMap(1).Map.GridMapId = 0;
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var sent = Session.LastPackets.ToList();
            Assert.AreEqual((short)0, sent.OfType<AtPacket>().Single().MapId);
            Assert.AreEqual((short)1, sent.OfType<CMapPacket>().Single(p => p.IsEntering).Id);
        }

        [TestMethod]
        public async Task ThePlayerArrivesFacingSouth()
        {
            Session.Character.Direction = 5;
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            Assert.AreEqual(Facing.South, Session.LastPackets.OfType<AtPacket>().Single().Direction);
            Assert.AreEqual(Facing.South, Session.Character.Direction);
        }

        [TestMethod]
        public async Task AMapWithItsOwnGridIsLoadedUnderItsOwnId()
        {
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            Assert.AreEqual((short)1, Session.LastPackets.OfType<AtPacket>().Single().MapId);
        }

        [TestMethod]
        public async Task EnteringTheGameLeavesNoMapBehind()
        {
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            Assert.IsFalse(Session.LastPackets.Any(p => p is CMapPacket { IsEntering: false } or MapOutPacket),
                "a player entering the game is not on a map, so no c_map leaves one and no mapout follows");
        }

        [TestMethod]
        public async Task APlayerOnAMapLeavesItBeforeArrivingOnTheNextOne()
        {
            var sessions = new Mock<ISessionGroup>();
            sessions.Setup(s => s.Remove(It.IsAny<IChannel>())).Returns(true);
            World.GetBaseMap(0).Sessions = sessions.Object;
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var sent = Session.LastPackets.ToList();
            var left = sent.FindIndex(p => p is CMapPacket { IsEntering: false, Id: 0 });
            var mapOut = sent.FindIndex(p => p is MapOutPacket);
            var info = sent.FindIndex(p => p is CInfoPacket);
            Assert.IsTrue(left >= 0 && left < mapOut && mapOut < info, "c_map 0 leaves the old map and mapout follows, both before c_info");
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AHiddenHatStaysHiddenAfterEnteringTheWorldOrChangingMap(bool wasOnMap)
        {
            if (wasOnMap)
            {
                AlreadyOnAMap();
            }

            var hat = new Item { VNum = 339, EquipmentSlot = EquipmentType.Hat };
            Session.Character.Hold(new ItemInstance(hat), NoscorePocketType.Wear, (short)EquipmentType.Hat);
            Session.Character.HatInvisible = true;
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var sent = Session.LastPackets.Where(p => p is EquipPacket or AtPacket or EqPacket or CMapPacket { IsEntering: true }).ToList();
            Assert.IsTrue(wasOnMap
                ? sent is [EquipPacket, AtPacket, EqPacket, CMapPacket]
                : sent is [EquipPacket, AtPacket, CMapPacket, EqPacket]);
            Assert.AreEqual(hat.VNum, sent.OfType<EquipPacket>().Single().Hat?.VNum);
            var look = sent.OfType<EqPacket>().Single().EqSubPacket.NotNull();
            Assert.AreEqual((short)0, look.Hat);
            Assert.AreEqual((short)0, look.CostumeHat);
            Assert.AreEqual(hat.VNum, ArrivalShownToOthers().Equipment?.Hat);
        }

        [TestMethod]
        public async Task APlayerEnteringTheGameArrivesInTheSummonCircle()
        {
            await ChangingToBaseMap1();

            Assert.IsFalse(ArrivalShownToOthers().HideSummonCircle);
        }

        [TestMethod]
        public async Task APlayerComingFromAnotherMapArrivesWithoutTheSummonCircle()
        {
            AlreadyOnAMap();

            await ChangingToBaseMap1();

            Assert.IsTrue(ArrivalShownToOthers().HideSummonCircle);
        }

        [TestMethod]
        public async Task ANewcomerIsShownThePlayersAlreadyOnTheMap()
        {
            var other = await World.CreateSessionAsync();
            await Service.ChangeMapInstanceAsync(other, World.GetBaseMap(1).MapInstanceId, 12, 12);
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var otherId = other.Character.VisualId;
            Assert.IsTrue(Session.LastPackets.OfType<InPacket>().Any(p => p.VisualType == VisualType.Player && p.VisualId == otherId));
            Assert.IsTrue(Session.LastPackets.OfType<GidxPacket>().Any(p => p.VisualId == otherId));
            Assert.IsFalse(Session.LastPackets.OfType<ShopPacket>().Any(), "nobody has a shop open");
        }

        [TestMethod]
        public async Task ANewcomerSeesAPlayersOpenShop()
        {
            var other = await World.CreateSessionAsync();
            await Service.ChangeMapInstanceAsync(other, World.GetBaseMap(1).MapInstanceId, 12, 12);
            Assert.IsTrue(other.Character.TryOpenShop(new NosCore.GameObject.Services.ShopService.Shop { ShopId = 3 }));
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var otherId = other.Character.VisualId;
            PacketAssert.AreEqual(other.Character.GeneratePFlag(), Session.LastPackets.OfType<PflagPacket>().Single(p => p.VisualId == otherId));
            PacketAssert.AreEqual(other.Character.GenerateShop(Session.Account.Language),
                Session.LastPackets.OfType<ShopPacket>().Single(p => p.VisualId == otherId));
        }

        [TestMethod]
        public async Task ANewcomerSeesThePetsOfThePlayersAlreadyThere()
        {
            var other = await World.CreateSessionAsync();
            var pet = TestMates.Pet(other.Character.CharacterId);
            other.Character.Mates[pet.MateTransportId] = pet;
            await Service.ChangeMapInstanceAsync(other, World.GetBaseMap(1).MapInstanceId, 12, 12);
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            Assert.IsTrue(Session.LastPackets.OfType<InPacket>().Any(p => p.VisualType == VisualType.Npc && p.VisualId == pet.MateTransportId));
        }

        private static readonly CardDto Wings = new() { CardId = 4002, Duration = 3000, HasLastingEffect = true };

        private static readonly BCardDto[] Shadows =
        [
            new()
            {
                Type = BCardEffect.SpecialEffectsShadowAppears.Type(),
                SubType = BCardEffect.SpecialEffectsShadowAppears.SubType(),
                FirstData = 3,
            },
        ];

        private async Task WearsWingsAndShadowsAsync(ClientSession wearer)
        {
            World.Freeze<Mock<IGameEventDispatcher>>();
            await World.Create<NosCore.GameObject.Services.BattleService.BuffService>()
                .ApplyAsync(wearer.Character, Wings, Shadows, null);
        }

        [TestMethod]
        public async Task ANewcomerSeesTheLastingEffectsAndShadowsOfThePlayersThere()
        {
            var other = await World.CreateSessionAsync();
            await Service.ChangeMapInstanceAsync(other, World.GetBaseMap(1).MapInstanceId, 12, 12);
            await WearsWingsAndShadowsAsync(other);
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var otherId = other.Character.VisualId;
            Assert.IsTrue(Session.LastPackets.OfType<BfePacket>().Any(p => p.VisualId == otherId && p.CardId == Wings.CardId && p.RemainingTime > 0));
            Assert.AreEqual(3U, Session.LastPackets.OfType<GuriPacket>().Single(p => p.Type == GuriPacketType.Shadow && p.EntityId == otherId).Value);
        }

        [TestMethod]
        public async Task AnArrivalShowsItsLastingEffectsAndShadowsToThePlayersThere()
        {
            await WearsWingsAndShadowsAsync(Session);
            var map = World.GetBaseMap(1);
            map.LastPackets.Clear();

            await ChangingToBaseMap1();

            var me = Session.Character.VisualId;
            Assert.IsTrue(map.LastPackets.OfType<BfePacket>().Any(p => p.VisualId == me && p.CardId == Wings.CardId && p.RemainingTime > 0));
            Assert.IsTrue(map.LastPackets.OfType<GuriPacket>().Any(p => p.Type == GuriPacketType.Shadow && p.EntityId == me && p.Value == 3));
        }

        [TestMethod]
        public async Task AnInvisibleArrivalKeepsItsLastingEffectsAndShadowsHidden()
        {
            await WearsWingsAndShadowsAsync(Session);
            Session.Character.Invisible = true;
            var map = World.GetBaseMap(1);
            map.LastPackets.Clear();

            await ChangingToBaseMap1();

            var me = Session.Character.VisualId;
            Assert.IsFalse(map.LastPackets.OfType<BfePacket>().Any(p => p.VisualId == me));
            Assert.IsFalse(map.LastPackets.OfType<GuriPacket>().Any(p => p.Type == GuriPacketType.Shadow && p.EntityId == me));
        }

        [TestMethod]
        public async Task AnInvisiblePlayersPetIsNotShownToANewcomer()
        {
            var other = await World.CreateSessionAsync();
            var pet = TestMates.Pet(other.Character.CharacterId);
            other.Character.Mates[pet.MateTransportId] = pet;
            await Service.ChangeMapInstanceAsync(other, World.GetBaseMap(1).MapInstanceId, 12, 12);
            other.Character.Invisible = true;
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            Assert.IsFalse(Session.LastPackets.OfType<InPacket>().Any(p => p.VisualType == VisualType.Npc && p.VisualId == pet.MateTransportId));
            Assert.IsTrue(Session.LastPackets.OfType<InPacket>().Any(p => p.VisualType == VisualType.Player && p.VisualId == other.Character.VisualId),
                "the player themselves is still listed, flagged hidden by their in packet");
        }

        [TestMethod]
        public async Task AnInvisibleArrivalIsAnnouncedWithoutItsFamilyBadge()
        {
            Session.Character.Invisible = true;
            var map = World.GetBaseMap(1);

            await ChangingToBaseMap1();

            var me = Session.Character.VisualId;
            Assert.IsTrue(map.LastPackets.OfType<InPacket>().Any(p => p.VisualType == VisualType.Player && p.VisualId == me));
            Assert.IsFalse(map.LastPackets.OfType<GidxPacket>().Any(p => p.VisualId == me));
        }

        [TestMethod]
        public async Task OnlyTheMinilandPortalsStandingOnTheNewMapAreDrawn()
        {
            var map1 = World.GetBaseMap(1);
            var characterId = Session.Character.CharacterId;
            MinilandService.Setup(s => s.GetMinilandPortals(characterId)).Returns(new List<Map.Portal>
            {
                new() { PortalId = 9001, SourceMapInstanceId = map1.MapInstanceId, DestinationMapInstanceId = World.MinilandId, SourceX = 3, SourceY = 4 },
                new() { PortalId = 9002, SourceMapInstanceId = World.GetBaseMap(0).MapInstanceId, DestinationMapInstanceId = World.MinilandId },
            });
            Session.LastPackets.Clear();

            await ChangingToBaseMap1();

            var portals = Session.LastPackets.OfType<GpPacket>().ToList();
            Assert.IsTrue(portals.Any(p => p.PortalId == 9001));
            Assert.IsFalse(portals.Any(p => p.PortalId == 9002), "that portal stands on another map");
        }

        private InCharacterSubPacket ArrivalShownToOthers() => World.GetBaseMap(1).LastPackets.OfType<InPacket>()
            .Single(p => p.VisualType == VisualType.Player && p.VisualId == Session.Character.VisualId)
            .InCharacterSubPacket.NotNull();

        private void AlreadyOnAMap()
        {
            var sessions = new Mock<ISessionGroup>();
            sessions.Setup(s => s.Remove(It.IsAny<IChannel>())).Returns(true);
            World.GetBaseMap(0).Sessions = sessions.Object;
        }

        private async Task ChangingToBaseMap1()
        {
            var map1 = World.GetBaseMap(1);
            await Service.ChangeMapInstanceAsync(Session, map1.MapInstanceId, 10, 10);
        }

        private async Task ChangingToMinilandInstance()
        {
            await Service.ChangeMapInstanceAsync(Session, World.MinilandId, 5, 8);
        }

        private void CharacterMapIdShouldBe_(short expected)
        {
            Assert.AreEqual(expected, Session.Character.MapId);
        }

        private short OriginalMapId;
        private bool OperationCompleted;

        private void CharacterIsOnMap()
        {
            OriginalMapId = Session.Character.MapInstance.Map.MapId;
        }

        private async Task ChangingToNonExistentMap()
        {
            await Service.ChangeMapAsync(Session, 9999, 10, 20);
            OperationCompleted = true;
        }

        private async Task ChangingMapWithNullCoordinates()
        {
            await Service.ChangeMapAsync(Session, null, null, null);
            OperationCompleted = true;
        }

        private void GlacernonIsHostedByTheAct4Channel()
        {
            ChannelService.Setup(s => s.TryMoveToHostAsync(Session, It.Is<MapInstance>(m => m.IsAct4), 12, 40))
                .ReturnsAsync(true);
        }

        private async Task ChangingToGlacernon()
        {
            World.GetBaseMap(1).IsAct4 = true;
            await Service.ChangeMapAsync(Session, 1, 12, 40);
        }

        private void ThePlayerIsSentToTheAct4ChannelOnGlacernon()
        {
            ChannelService.Verify(s => s.TryMoveToHostAsync(Session, World.GetBaseMap(1), 12, 40), Times.Once);
        }

        private void ThePlayerStaysOnThisChannel()
        {
            Assert.AreEqual(World.GetBaseMap(1).MapInstanceId, Session.Character.MapInstance.MapInstanceId);
        }

        private void MapInstanceShouldNotChange()
        {
            Assert.AreEqual(OriginalMapId, Session.Character.MapInstance.Map.MapId);
        }

        private void NoExceptionShouldBeThrown()
        {
            Assert.IsTrue(OperationCompleted);
        }

        private void ServiceShouldNotBeNull()
        {
            Assert.IsNotNull(Service);
        }

        private void Map0ShouldExist()
        {
            var map0 = World.GetBaseMap(0);
            Assert.IsNotNull(map0);
        }

        private void Map1ShouldExist()
        {
            var map1 = World.GetBaseMap(1);
            Assert.IsNotNull(map1);
        }
    }
}
