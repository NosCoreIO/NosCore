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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.LandOfLifeService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class ChampionAreaTravelHandlerTests
    {
        private const int TowerNpcId = 100;
        private const int CelestialLairNpcId = 101;
        private const int GuardNpcId = 102;
        private const int SerizadNpcId = 103;
        private const short TowerDialog = 439;
        private const short SerizadDialog = 502;
        private const short Dragonveil = 2700;
        private const short InvadedWesternMinePlains = 265;
        private const short GrenigasTemple = 2539;
        private const short CelestialLairDialog = 540;
        private const short VolunteerDialog = 554;
        private const short RunePiece = 5919;
        private const int LandOfLifeNpcId = 104;
        private const short LandOfLifeDialog = 552;
        private const short LandOfLife = 2750;
        private const short AdvancedLandOfLife = 2751;
        private const short ExpertLandOfLife = 2758;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IMapChangeService> _mapChangeService;
        private List<TeleporterDto> _teleporters;
        private IItemGenerationService _itemProvider;
        private NpcTeleportHandler _handler;
        private NrunRunnerType _runner = NrunRunnerType.MoveToMap;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            World.Inject(new List<ItemDto> { new Item { VNum = RunePiece, Type = NoscorePocketType.Main } });
            World.Inject<IItemCatalog>(World.Create<ItemCatalog>());
            _itemProvider = World.GenerateItemProvider();
            _mapChangeService = World.Freeze<Mock<IMapChangeService>>();
            _teleporters = new List<TeleporterDto>
            {
                new() { MapNpcId = TowerNpcId, Runner = NrunRunnerType.MoveToMap, Index = Dragonveil, MapId = Dragonveil, MapX = 80, MapY = 60, MinimumHeroLevel = 1 },
                new() { MapNpcId = CelestialLairNpcId, Runner = NrunRunnerType.MoveToMap, Index = Dragonveil, MapId = Dragonveil, MapX = 80, MapY = 60, MinimumHeroLevel = 1, Fare = 25_000 },
                new() { MapNpcId = GuardNpcId, Runner = NrunRunnerType.MoveToMap, Index = InvadedWesternMinePlains, MapId = InvadedWesternMinePlains, MapX = 30, MapY = 40, MinimumHeroLevel = 60, Fare = 25_000 },
                new() { MapNpcId = TowerNpcId, Runner = NrunRunnerType.TravelToMap, Index = 279, MapId = 279, MapX = 10, MapY = 20 },
                new() { MapNpcId = TowerNpcId, Runner = NrunRunnerType.GoToNextDimension, Index = 296, MapId = 296, MapX = 15, MapY = 25 },
                new() { MapNpcId = SerizadNpcId, Runner = NrunRunnerType.GoToGrenigasTemple, Index = 0, MapId = GrenigasTemple, MapX = 50, MapY = 70, FareItemVNum = RunePiece, ArrivalMessage = Game18NConstString.UsedRunePieceToArriveAtTempleEntrance },
                new() { MapNpcId = LandOfLifeNpcId, Runner = NrunRunnerType.EnterLandOfLife, Index = 0, MapId = LandOfLife, MapX = 35, MapY = 45, MinimumHeroLevel = 30 },
                new() { MapNpcId = LandOfLifeNpcId, Runner = NrunRunnerType.EnterAdvancedLandOfLife, Index = 0, MapId = AdvancedLandOfLife, MapX = 36, MapY = 46, MinimumHeroLevel = 60 },
                new() { MapNpcId = LandOfLifeNpcId, Runner = NrunRunnerType.EnterExpertLandOfLife, Index = 0, MapId = ExpertLandOfLife, MapX = 37, MapY = 47, MinimumHeroLevel = 80 },
            };
            World.Inject(_teleporters);
            World.Inject(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1 } });
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            _session.Character.MapInstance.LoadNpcs(
                new List<MapNpcDto>
                {
                    Npc(TowerNpcId, TowerDialog),
                    Npc(CelestialLairNpcId, CelestialLairDialog),
                    Npc(GuardNpcId, VolunteerDialog),
                    Npc(SerizadNpcId, SerizadDialog),
                    Npc(LandOfLifeNpcId, LandOfLifeDialog),
                },
                World.Create<INpcMonsterCatalog>());
            _handler = World.Create<NpcTeleportHandler>();
        }

        [TestMethod]
        public async Task EveryRecordedMenuIsAnswered()
        {
            await new Spec("Each travel menu with a recorded destination is answered")
                .Then(Runner_ShouldBeAnswered, NrunRunnerType.MoveToMap)
                .And(Runner_ShouldBeAnswered, NrunRunnerType.TravelToMap)
                .And(Runner_ShouldBeAnswered, NrunRunnerType.GoToNextDimension)
                .And(Runner_ShouldBeAnswered, NrunRunnerType.GoToGrenigasTemple)
                .And(Runner_ShouldBeAnswered, NrunRunnerType.EnterLandOfLife)
                .And(Runner_ShouldBeAnswered, NrunRunnerType.EnterAdvancedLandOfLife)
                .And(Runner_ShouldBeAnswered, NrunRunnerType.EnterExpertLandOfLife)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTowerTakesAChampionToDragonveilForFree()
        {
            await new Spec("The teleportation tower's Dragonveil option is free and lands where it was recorded")
                .Given(ChampionLevelIs_, (byte)1)
                .And(CharacterGoldIs_, 0L)
                .WhenAsync(Option_IsPickedAtNpc_, Dragonveil, TowerNpcId)
                .Then(PlayerShouldBeSentTo_At_, Dragonveil, (short)80, (short)60)
                .And(CharacterGoldShouldBe_, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutAChampionLevelTheTowerCannotBeUsed()
        {
            await new Spec("A player without champion level is told the tower cannot be used")
                .Given(ChampionLevelIs_, (byte)0)
                .And(CharacterGoldIs_, 50_000L)
                .WhenAsync(Option_IsPickedAtNpc_, Dragonveil, TowerNpcId)
                .Then(NoMapChangeShouldHaveBeenInvoked)
                .And(CharacterGoldShouldBe_, 50_000L)
                .And(PlayerShouldBeToldItCannotBeUsed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCelestialLairJourneyCostsTwentyFiveThousand()
        {
            await new Spec("Journey to Celestial Lair takes the 25 000 gold its button names")
                .Given(ChampionLevelIs_, (byte)1)
                .And(CharacterGoldIs_, 30_000L)
                .WhenAsync(Option_IsPickedAtNpc_, Dragonveil, CelestialLairNpcId)
                .Then(CharacterGoldShouldBe_, 5_000L)
                .And(PlayerShouldBeSentTo_At_, Dragonveil, (short)80, (short)60)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFareIsNeeded()
        {
            await new Spec("Without the 25 000 gold the player is told so and stays")
                .Given(ChampionLevelIs_, (byte)1)
                .And(CharacterGoldIs_, 24_999L)
                .WhenAsync(Option_IsPickedAtNpc_, Dragonveil, CelestialLairNpcId)
                .Then(CharacterGoldShouldBe_, 24_999L)
                .And(NoMapChangeShouldHaveBeenInvoked)
                .And(PlayerShouldBeToldNotEnoughGold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task VolunteersNeedChampionLevelSixty()
        {
            await new Spec("The guard refuses a volunteer below champion level 60 with the client's own line")
                .Given(ChampionLevelIs_, (byte)59)
                .And(CharacterGoldIs_, 30_000L)
                .WhenAsync(Option_IsPickedAtNpc_, InvadedWesternMinePlains, GuardNpcId)
                .Then(NoMapChangeShouldHaveBeenInvoked)
                .And(CharacterGoldShouldBe_, 30_000L)
                .And(PlayerShouldBeToldTheChampionLevel_, 60)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AVolunteerOfChampionLevelSixtyPaysAndGoes()
        {
            await new Spec("At champion level 60 the volunteer pays 25 000 gold and is sent to the invaded mine plains")
                .Given(ChampionLevelIs_, (byte)60)
                .And(CharacterGoldIs_, 25_000L)
                .WhenAsync(Option_IsPickedAtNpc_, InvadedWesternMinePlains, GuardNpcId)
                .Then(CharacterGoldShouldBe_, 0L)
                .And(PlayerShouldBeSentTo_At_, InvadedWesternMinePlains, (short)30, (short)40)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMapTheMenuDoesNotOfferIsNotReached()
        {
            await new Spec("A map id with no destination recorded for this NPC takes nobody anywhere")
                .Given(ChampionLevelIs_, (byte)80)
                .And(CharacterGoldIs_, 50_000L)
                .WhenAsync(Option_IsPickedAtNpc_, InvadedWesternMinePlains, TowerNpcId)
                .Then(NoMapChangeShouldHaveBeenInvoked)
                .And(CharacterGoldShouldBe_, 50_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TravelToMapIsFree()
        {
            await new Spec("The railway trip to the Undercity under Biaron's rule is free")
                .Given(CharacterGoldIs_, 0L)
                .And(TheMenuIs_, NrunRunnerType.TravelToMap)
                .WhenAsync(Option_IsPickedAtNpc_, (short)279, TowerNpcId)
                .Then(PlayerShouldBeSentTo_At_, (short)279, (short)10, (short)20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNextDimensionIsFree()
        {
            await new Spec("Doctor Dimensio sends the player on to the next dimension for free")
                .Given(CharacterGoldIs_, 0L)
                .And(TheMenuIs_, NrunRunnerType.GoToNextDimension)
                .WhenAsync(Option_IsPickedAtNpc_, (short)296, TowerNpcId)
                .Then(PlayerShouldBeSentTo_At_, (short)296, (short)15, (short)25)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARunePieceTakesThePlayerToGrenigasTemple()
        {
            await new Spec("Serizad uses one Rune Piece and the client says the player arrived at the temple entrance")
                .Given(TheCharacterHas_RunePieces, (short)2)
                .And(TheMenuIs_, NrunRunnerType.GoToGrenigasTemple)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, SerizadNpcId)
                .Then(TheCharacterShouldHave_RunePieces, 1)
                .And(PlayerShouldBeSentTo_At_, GrenigasTemple, (short)50, (short)70)
                .And(PlayerShouldBeTold_, Game18NConstString.UsedRunePieceToArriveAtTempleEntrance)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutARunePieceSerizadSendsNobody()
        {
            await new Spec("Without a Rune Piece the player stays")
                .Given(TheMenuIs_, NrunRunnerType.GoToGrenigasTemple)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, SerizadNpcId)
                .Then(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionOfLevelThirtyEntersTheLandOfLife()
        {
            await new Spec("At champion level 30 the player is sent to the Land of Life for free")
                .Given(ChampionLevelIs_, (byte)30)
                .And(CharacterGoldIs_, 0L)
                .And(TheMenuIs_, NrunRunnerType.EnterLandOfLife)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, LandOfLifeNpcId)
                .Then(PlayerShouldBeSentTo_At_, LandOfLife, (short)35, (short)45)
                .And(CharacterGoldShouldBe_, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLandOfLifeRefusesAChampionBelowLevelThirty()
        {
            await new Spec("Below champion level 30 the player is told the requirement and stays")
                .Given(ChampionLevelIs_, (byte)29)
                .And(TheMenuIs_, NrunRunnerType.EnterLandOfLife)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, LandOfLifeNpcId)
                .Then(NoMapChangeShouldHaveBeenInvoked)
                .And(PlayerShouldBeToldTheChampionLevel_, 30)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLandOfLifeKeepsItsOwnRules()
        {
            await new Spec("A champion the land refuses stays where they are")
                .Given(ChampionLevelIs_, (byte)30)
                .And(TheLandOfLifeIsClosed)
                .And(TheMenuIs_, NrunRunnerType.EnterLandOfLife)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, LandOfLifeNpcId)
                .Then(NoMapChangeShouldHaveBeenInvoked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionOfLevelSixtyEntersTheAdvancedLandOfLife()
        {
            await new Spec("At champion level 60 the player is sent to the Advanced Land of Life")
                .Given(ChampionLevelIs_, (byte)60)
                .And(TheMenuIs_, NrunRunnerType.EnterAdvancedLandOfLife)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, LandOfLifeNpcId)
                .Then(PlayerShouldBeSentTo_At_, AdvancedLandOfLife, (short)36, (short)46)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheAdvancedLandOfLifeRefusesAChampionBelowLevelSixty()
        {
            await new Spec("Below champion level 60 the Advanced Land of Life tells the requirement")
                .Given(ChampionLevelIs_, (byte)59)
                .And(TheMenuIs_, NrunRunnerType.EnterAdvancedLandOfLife)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, LandOfLifeNpcId)
                .Then(NoMapChangeShouldHaveBeenInvoked)
                .And(PlayerShouldBeToldTheChampionLevel_, 60)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionOfLevelEightyEntersTheExpertLandOfLife()
        {
            await new Spec("At champion level 80 the player is sent to the Expert Land of Life")
                .Given(ChampionLevelIs_, (byte)80)
                .And(TheMenuIs_, NrunRunnerType.EnterExpertLandOfLife)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, LandOfLifeNpcId)
                .Then(PlayerShouldBeSentTo_At_, ExpertLandOfLife, (short)37, (short)47)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheExpertLandOfLifeRefusesAChampionBelowLevelEighty()
        {
            await new Spec("Below champion level 80 the Expert Land of Life tells the requirement")
                .Given(ChampionLevelIs_, (byte)79)
                .And(TheMenuIs_, NrunRunnerType.EnterExpertLandOfLife)
                .WhenAsync(Option_IsPickedAtNpc_, (short)0, LandOfLifeNpcId)
                .Then(NoMapChangeShouldHaveBeenInvoked)
                .And(PlayerShouldBeToldTheChampionLevel_, 80)
                .ExecuteAsync();
        }

        private MapNpcDto Npc(int id, short dialog) =>
            new() { MapNpcId = id, MapId = _session.Character.MapInstance.Map.MapId, VNum = 1, Dialog = dialog };

        private void Runner_ShouldBeAnswered(NrunRunnerType runner) => Assert.IsTrue(_handler.Handles(runner));

        private void TheMenuIs_(NrunRunnerType runner) => _runner = runner;

        private void ChampionLevelIs_(byte level) => _session.Character.HeroLevel = level;

        private void CharacterGoldIs_(long gold) => _session.Character.Gold = gold;

        private void TheCharacterHas_RunePieces(short amount) =>
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                _itemProvider.Create(RunePiece, amount), _session.Character.CharacterId));

        private Task Option_IsPickedAtNpc_(short type, int npcId)
        {
            _session.LastPackets.Clear();
            return _handler.HandleAsync(_session, _session.Character.MapInstance.EnumerateNpcs().First(s => s.VisualId == npcId),
                new NrunPacket { Runner = _runner, Type = type, VisualType = VisualType.Npc, VisualId = npcId });
        }

        private void CharacterGoldShouldBe_(long expected) => Assert.AreEqual(expected, _session.Character.Gold);

        private void TheLandOfLifeIsClosed()
        {
            var land = World.Freeze<Mock<ILandOfLifeService>>();
            land.Setup(s => s.IsLandOfLife(LandOfLife)).Returns(true);
            land.Setup(s => s.CanEnterAsync(_session)).ReturnsAsync(false);
            _handler = World.Create<NpcTeleportHandler>();
        }

        private void TheCharacterShouldHave_RunePieces(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(RunePiece));

        private void PlayerShouldBeSentTo_At_(short mapId, short x, short y) =>
            _mapChangeService.Verify(s => s.ChangeMapAsync(_session, mapId, x, y), Times.Once);

        private void NoMapChangeShouldHaveBeenInvoked() =>
            _mapChangeService.Verify(s => s.ChangeMapAsync(
                It.IsAny<ClientSession>(), It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()), Times.Never);

        private void PlayerShouldBeToldItCannotBeUsed() =>
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantBeUsed),
                _session.LastPackets.OfType<SayiPacket>().Single());

        private void PlayerShouldBeToldNotEnoughGold() =>
            Assert.IsTrue(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.NotEnoughGold));

        private void PlayerShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void PlayerShouldBeToldTheChampionLevel_(int level) =>
            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.YouMustBeChampionLevelOr,
                ArgumentType = 4,
                Game18NArguments = { level },
            }, _session.LastPackets.OfType<MsgiPacket>().Single());
    }
}
