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
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using Family = NosCore.GameObject.Services.FamilyService.Family;
using LandService = NosCore.GameObject.Services.LandOfLifeService.LandOfLifeService;

namespace NosCore.GameObject.Tests.Services.LandOfLifeService
{
    [TestClass]
    public class LandOfLifeServiceTests
    {
        private const int PortalNpcId = 104;
        private const short PortalX = 5;
        private const short PortalY = 6;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IMapChangeService> _mapChange;
        private LandService _service;
        private bool _allowed;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Family = new Family { FamilyId = 1, Name = "Testers" };
            var map = _session.Character.MapInstance;
            World.Inject(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1 } });
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            map.LoadNpcs(
                [new MapNpcDto { MapNpcId = PortalNpcId, VNum = 1, MapId = map.Map.MapId, MapX = PortalX, MapY = PortalY }],
                World.Create<INpcMonsterCatalog>());
            World.Inject(new List<MapTypeMapDto> { new() { MapId = map.Map.MapId, MapTypeId = MapTypeType.LandOfLife } });
            World.Inject(new List<TeleporterDto>
            {
                new() { MapNpcId = PortalNpcId, Runner = NrunRunnerType.EnterLandOfLife, MapId = map.Map.MapId },
            });
            var maps = World.Freeze<Mock<IMapInstanceRegistry>>();
            maps.Setup(m => m.GetAll()).Returns([map]);
            maps.Setup(m => m.GetBaseMapById(map.Map.MapId)).Returns(map);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _service = World.Create<LandService>();
            TheLocalHourIs_(12);
        }

        [TestMethod]
        public async Task FamilyMembersGetInWhileTheLandIsOpen()
        {
            await new Spec("A family member with time left gets in during an open hour")
                .WhenAsync(ThePlayerAsksToGoIn)
                .Then(ThePlayerMayGoIn_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWithoutAFamilyIsRefused()
        {
            await new Spec("Only family members can enter")
                .Given(ThePlayerHasNoFamily)
                .WhenAsync(ThePlayerAsksToGoIn)
                .Then(ThePlayerMayGoIn_, false)
                .And(ThePlayerShouldBeTold_, Game18NConstString.LandOfLifeOnlyFamilyMember)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyGetsInWhileAsgobasHunts()
        {
            await new Spec("The land is closed every other hour")
                .Given(TheLocalHourIs_, 13)
                .WhenAsync(ThePlayerAsksToGoIn)
                .Then(ThePlayerMayGoIn_, false)
                .And(ThePlayerShouldBeTold_, Game18NConstString.NotAuthorised)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(12, 1)]
        [DataRow(13, 2)]
        [DataRow(14, 1)]
        public void ExperienceIsDoubledWhileAsgobasHunts(int hour, int rate)
        {
            TheLocalHourIs_(hour);
            _service.RefreshExperienceRate();
            Assert.AreEqual(rate, _session.Character.MapInstance.XpRate);
        }

        [TestMethod]
        public async Task TheTimeLeftIsShownInTheChat()
        {
            await new Spec("Each minute inside comes off the two hours of the day")
                .GivenAsync(_MinutesArePassedInside, 30)
                .WhenAsync(ThePlayerAsksForTheTimeLeft)
                .Then(TheTimeLeftShouldBe_, 90)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoHoursADayAreAllowed()
        {
            await new Spec("After two hours the player is told why and sent back to the portal, and cannot go in again that day")
                .GivenAsync(_MinutesArePassedInside, 119)
                .And(ThePlayerShouldHaveBeenSentToThePortal_Times, 0)
                .WhenAsync(_MinutesArePassedInside, 1)
                .Then(ThePlayerShouldBeTold_, Game18NConstString.MustLeaveLandOfLife)
                .And(ThePlayerShouldHaveBeenSentToThePortal_Times, 1)
                .WhenAsync(ThePlayerAsksToGoIn)
                .Then(ThePlayerMayGoIn_, false)
                .And(ThePlayerShouldBeTold_, Game18NConstString.YouCannotEnterLandOfLife)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewDayGivesTheTimeBack()
        {
            await new Spec("The two hours are back the next day")
                .GivenAsync(_MinutesArePassedInside, 120)
                .And(ADayPasses)
                .WhenAsync(ThePlayerAsksToGoIn)
                .Then(ThePlayerMayGoIn_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenPlayerIsSentOutOnceTheyStand()
        {
            await new Spec("A fallen player answers their revival before being sent out")
                .Given(ThePlayerIsAlive_, false)
                .WhenAsync(_MinutesArePassedInside, 121)
                .Then(ThePlayerShouldHaveBeenSentToThePortal_Times, 0)
                .Given(ThePlayerIsAlive_, true)
                .WhenAsync(_MinutesArePassedInside, 1)
                .Then(ThePlayerShouldHaveBeenSentToThePortal_Times, 1)
                .ExecuteAsync();
        }

        private void TheLocalHourIs_(int hour) =>
            World.Clock.Reset(new LocalDateTime(2026, 12, 2, hour, 0).InZoneLeniently(DateTimeZoneProviders.Tzdb.GetSystemDefault()).ToInstant());

        private void ADayPasses() => World.Clock.AdvanceDays(1);

        private void ThePlayerHasNoFamily() => _session.Character.Family = null;

        private void ThePlayerIsAlive_(bool alive) => _session.Character.IsAlive = alive;

        private async Task ThePlayerAsksToGoIn() => _allowed = await _service.CanEnterAsync(_session);

        private Task ThePlayerAsksForTheTimeLeft() => _service.ShowTimeLeftAsync(_session);

        private async Task _MinutesArePassedInside(int minutes)
        {
            for (var i = 0; i < minutes; i++)
            {
                await _service.SpendMinuteAsync(_session);
            }
        }

        private void ThePlayerMayGoIn_(bool allowed) => Assert.AreEqual(allowed, _allowed);

        private void TheTimeLeftShouldBe_(int minutes) =>
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.RemainingLandOfLifeTime, 4, minutes),
                _session.LastPackets.OfType<SayiPacket>().Single());

        private void ThePlayerShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void ThePlayerShouldHaveBeenSentToThePortal_Times(int times)
        {
            var mapId = _session.Character.MapInstance.Map.MapId;
            _mapChange.Verify(s => s.ChangeMapAsync(_session, mapId, PortalX, PortalY, It.IsAny<MsgiPacket>()), Times.Exactly(times));
        }
    }
}
