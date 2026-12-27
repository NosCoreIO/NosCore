//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Wolverine;
using Act4RaidType = NosCore.Packets.Enumerations.Act4RaidType;
using Act4Raid = NosCore.GameObject.Services.Act4RaidService.Act4RaidService;

namespace NosCore.GameObject.Tests.Services.Act4RaidService
{
    [TestClass]
    public class Act4RaidRunTests
    {
        private TestWorld World;
        private MapSpotDto Gate => World.Spot(MapSpotType.Act4RaidGate);
        private ClientSession _session;
        private Mock<IMapChangeService> _mapChange;
        private Mock<IMessageBus> _bus;
        private Mock<IParcelPostService> _parcels;
        private Mock<ISaveService> _saves;
        private Act4Raid _service;
        private ScriptedInstanceRun _run;
        private MapInstance _room;
        private short _giftVNum;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.WorldConfiguration.Value.Act4Channel = true;
            _session = await World.CreateSessionAsync();
            _parcels = World.Freeze<Mock<IParcelPostService>>();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            _giftVNum = World.ItemList.First(i => i.Type == NoscorePocketType.Main).VNum;
            var gateMap = World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map
                {
                    MapId = Gate.MapId,
                    NameI18NKey = "gate",
                    Data = [4, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
                }, Guid.NewGuid(), false, MapInstanceType.BaseMapInstance);
            _session.Character.MapInstance = gateMap;
            _session.Character.PositionX = Gate.MapX;
            _session.Character.PositionY = Gate.MapY;
            _session.Character.Faction = FactionType.Angel;
            _session.Character.Level = 70;
            _session.Character.EarnContribution(500, World.Clock.GetCurrentInstant());
            _session.Character.Family = new Family { FamilyId = 3 };

            var factionWar = World.Freeze<Mock<IFactionWarService>>();
            factionWar.Setup(s => s.OpenRaid(FactionType.Angel)).Returns(Act4RaidType.Morcos);
            factionWar.Setup(s => s.RaidClosesAt(FactionType.Angel))
                .Returns(World.Clock.GetCurrentInstant() + Duration.FromMinutes(40));
            factionWar.Setup(s => s.RaidOpening(FactionType.Angel)).Returns(Guid.NewGuid());

            var script = new Mock<IInstanceScript>();
            script.SetupGet(s => s.Definition).Returns(new ScriptedInstanceDefinition
            {
                LevelMinimum = 50,
                GiftItems = [new InstanceGift(_giftVNum, 2)],
            });
            var instances = World.Freeze<Mock<IScriptedInstanceService>>();
            instances.Setup(s => s.LoadScriptAsync(Act4Raid.Script(Act4RaidType.Morcos))).ReturnsAsync(script.Object);
            instances.Setup(s => s.InstantiateAsync(script.Object, MapInstanceType.Act4Instance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) => NewRun(logic, host));
            instances.Setup(s => s.GetRun(It.IsAny<Guid>())).Returns(() => _run);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _bus = World.Freeze<Mock<IMessageBus>>();
            _saves = World.Freeze<Mock<ISaveService>>();
            _saves.Setup(s => s.SaveAsync(It.IsAny<ClientSession>(), It.IsAny<Func<Task<bool>>>()))
                .Returns((ClientSession _, Func<Task<bool>> alongside) => alongside());
            _service = World.Create<Act4Raid>();

            Assert.IsTrue(await _service.UseGateAsync(_session, confirmed: true));
            World.SessionRegistry.UpdateCharacter(_session.ConnectedChannel.Id, _session.Character.CharacterId, _room.MapInstanceId);
            _session.Character.MapInstance = World.GetBaseMap(0);
            _session.LastPackets.Clear();
        }

        private ScriptedInstanceRun NewRun(IInstanceScript script, IInstanceRunHost host)
        {
            _room = World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map
                {
                    MapId = 4202,
                    NameI18NKey = "raid",
                    Data = [4, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
                }, Guid.NewGuid(), false, MapInstanceType.Act4Instance);
            _run = World.CreateInstanceRun(host, script, new Dictionary<int, MapInstance> { [0] = _room });
            return _run;
        }

        [TestMethod]
        public void TheRunIsNamedAfterTheRaidAndCountsFromTheOpening()
        {
            World.Clock.AdvanceMinutes(3);

            Assert.AreEqual(Act4Raid.Script(Act4RaidType.Morcos), _run.Host.Name);
            Assert.AreEqual((GameObject.Services.FactionWarService.FactionWarService.RaidTime - Duration.FromMinutes(40) + Duration.FromMinutes(3)).ToTimeSpan(),
                _run.Host.AlreadyElapsed);
        }

        [TestMethod]
        public async Task BeatingTheBossPaysEveryPlayerReputationAndTheGifts()
        {
            var reputation = _session.Character.Reputation;

            await _run.Host.EndedAsync(_run, EndStateType.Success);

            Assert.AreEqual(reputation + Act4Raid.Reputation, _session.Character.Reputation);
            Assert.AreEqual(2, _session.Character.Inventory.CountItem(_giftVNum));
            Assert.IsTrue(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.ReceivedThisItem));
        }

        [TestMethod]
        public async Task TheWinIsStoredWithTheWinnersReward()
        {
            await _run.Host.EndedAsync(_run, EndStateType.Success);
            Assert.AreEqual(0, (await World.Act4RaidWinDao.LoadAllAsync()).Count());

            await _service.StoreWinsAsync();
            await _service.StoreWinsAsync();

            _saves.Verify(s => s.SaveAsync(_session, It.IsAny<Func<Task<bool>>>()), Times.Once);
            Assert.AreEqual(3, (await World.Act4RaidWinDao.LoadAllAsync()).Single().FamilyId);
        }

        [TestMethod]
        public async Task APlayerAlreadyLeavingGetsNoPartOfTheReward()
        {
            var reputation = _session.Character.Reputation;
            await _session.Departure.StartAsync(TimeSpan.FromSeconds(5));

            await _run.Host.EndedAsync(_run, EndStateType.Success);

            Assert.AreEqual(reputation, _session.Character.Reputation);
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(_giftVNum));
        }

        [TestMethod]
        public async Task AQuickWinWithoutLossIsAnnouncedToTheFamilyMissions()
        {
            World.Clock.AdvanceMinutes(5);

            await _run.Host.EndedAsync(_run, EndStateType.Success);

            _bus.Verify(b => b.PublishAsync(new GlacernonRaidWonEvent(3, Act4RaidType.Morcos, true, true), It.IsAny<DeliveryOptions?>()),
                Times.Once);
        }

        [TestMethod]
        public async Task ASlowWinWithALossIsAnnouncedAsSuch()
        {
            await _run.Host.PlayerDownAsync(_run, _session.Character);
            World.Clock.AdvanceMinutes(11);

            await _run.Host.EndedAsync(_run, EndStateType.Success);

            _bus.Verify(b => b.PublishAsync(new GlacernonRaidWonEvent(3, Act4RaidType.Morcos, false, false), It.IsAny<DeliveryOptions?>()),
                Times.Once);
        }

        [TestMethod]
        public async Task AFailedRunPaysNothing()
        {
            var reputation = _session.Character.Reputation;

            await _run.Host.EndedAsync(_run, EndStateType.Timeout);

            Assert.AreEqual(reputation, _session.Character.Reputation);
            _bus.Verify(b => b.PublishAsync(It.IsAny<GlacernonRaidWonEvent>(), It.IsAny<DeliveryOptions?>()), Times.Never);
        }

        [TestMethod]
        public async Task AGiftThatDoesNotFitIsSentAsAParcel()
        {
            World.WorldConfiguration.Value.BackpackSize = 0;
            while (World.InventoryService.AddItemToPocket(_session.Character, GameObject.Services.InventoryService.InventoryItemInstance.Create(
                World.Create<GameObject.Services.ItemGenerationService.IItemGenerationService>().Create(_giftVNum, 999), _session.Character.CharacterId)) is { Count: > 0 })
            {
            }

            await _run.Host.EndedAsync(_run, EndStateType.Success);

            var id = _session.Character.CharacterId;
            _parcels.Verify(p => p.SendAsync(It.Is<PlayerComponentBundle>(c => c.CharacterId == id),
                It.Is<IItemInstance>(item => item.ItemVNum == _giftVNum), 2), Times.Once);
        }

        [TestMethod]
        public async Task AFallenPlayerIsAskedToPayForTheRevival()
        {
            await ThePlayerFallsWithAsync(1000);

            PacketAssert.AreEqual(new DlgiPacket
            {
                YesPacket = new RevivalPacket { Type = RevivalType.InPlace },
                NoPacket = new RevivalPacket { Type = RevivalType.AtSavePoint },
                Question = Game18NConstString.AmountOfReputationNeededToRevive,
                ArgumentType = 4,
                Game18NArguments = { 1000 },
            }, _session.LastPackets.OfType<DlgiPacket>().Single());
            Assert.IsFalse(_session.Character.IsAlive);
        }

        [TestMethod]
        public async Task PayingStandsThePlayerUpOnTheSpot()
        {
            await ThePlayerFallsWithAsync(1200);

            await _run.RevivalAnsweredAsync(_session.Character, RevivalType.InPlace);
            await _run.RevivalAnsweredAsync(_session.Character, RevivalType.InPlace);

            Assert.IsTrue(_session.Character.IsAlive);
            Assert.AreEqual(_session.Character.MaxHp, _session.Character.Hp);
            Assert.AreEqual(200, _session.Character.Act4Points);
            PacketAssert.AreEqual(new ScrPacket { MonthlyCombatPoints = 1700, CombatPointsLeft = 200 },
                _session.LastPackets.OfType<ScrPacket>().Single());
            VerifySentBack(Times.Never());
        }

        [TestMethod]
        public async Task APlayerWhoCannotPayLeavesTheRaid()
        {
            await ThePlayerFallsWithAsync(999);

            await _run.RevivalAnsweredAsync(_session.Character, RevivalType.InPlace);

            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.NotEnoughReputationToRevived));
            Assert.AreEqual(999, _session.Character.Act4Points);
            VerifySentBack(Times.Once());
        }

        [TestMethod]
        public async Task APlayerWhoRefusesToPayLeavesTheRaid()
        {
            await ThePlayerFallsWithAsync(1000);

            await _run.RevivalAnsweredAsync(_session.Character, RevivalType.AtSavePoint);

            Assert.AreEqual(1000, _session.Character.Act4Points);
            VerifySentBack(Times.Once());
        }

        [TestMethod]
        public async Task NoAnswerForThirtySecondsCountsAsARefusal()
        {
            await ThePlayerFallsWithAsync(1000);

            World.Clock.AdvanceSeconds(29);
            await _run.Host.HudTickAsync(_run);
            VerifySentBack(Times.Never());

            World.Clock.AdvanceSeconds(1);
            await _run.Host.HudTickAsync(_run);
            VerifySentBack(Times.Once());
        }

        [TestMethod]
        public async Task WinnersHaveThirtySecondsToPickUpTheLoot()
        {
            _session.Character.MapInstance = _room;
            _run.Succeed();
            await _run.TickAsync();

            World.Clock.AdvanceSeconds(29);
            await _run.TickAsync();
            VerifySentBack(Times.Never());

            World.Clock.AdvanceSeconds(1);
            await _run.TickAsync();
            VerifySentBack(Times.Once());
        }

        [TestMethod]
        public async Task APlayerDownWhenTheBossFallsStandsUpBeforeTheReturn()
        {
            _session.Character.Hp = 0;
            _session.Character.IsAlive = false;
            await _run.Host.PlayerDownAsync(_run, _session.Character);
            _run.Succeed();

            World.Clock.AdvanceSeconds(20);
            await _run.Host.HudTickAsync(_run);

            Assert.IsTrue(_session.Character.IsAlive);
        }

        [TestMethod]
        public async Task APlayerAlreadyBackOnTheirFeetIsNotHealedWhenTheirRevivalComesDue()
        {
            await _run.Host.PlayerDownAsync(_run, _session.Character);
            _session.Character.Hp = 1;

            World.Clock.AdvanceSeconds(20);
            await _run.Host.HudTickAsync(_run);

            Assert.AreEqual(1, _session.Character.Hp);
        }

        [TestMethod]
        public async Task LeavingRevivesAndSendsThePlayerBesideTheGate()
        {
            _session.Character.Hp = 0;
            _session.Character.IsAlive = false;

            await _run.Host.ReturnAsync(_session);

            Assert.IsTrue(_session.Character.IsAlive);
            VerifySentBack(Times.Once());
        }

        private Task ThePlayerFallsWithAsync(int points)
        {
            Assert.IsTrue(GameObject.Services.MapChangeService.MapChangeService.MovePlayer(_session, World.GetBaseMap(0), _room, 1, 1));
            _session.Character.EarnContribution(points, World.Clock.GetCurrentInstant());
            _session.Character.Hp = 0;
            _session.Character.IsAlive = false;
            return _run.PlayerDownAsync(_session.Character);
        }

        private void VerifySentBack(Times times)
        {
            var back = World.Spot(MapSpotType.Act4RaidReturn);
            _mapChange.Verify(s => s.ChangeMapAsync(_session, back.MapId, back.MapX, back.MapY), times);
        }
    }
}
