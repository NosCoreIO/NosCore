//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using Moq;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Tests.Shared;
using SpecLight;
using Wolverine;

namespace NosCore.GameObject.Tests.Services.FactionWarService
{
    [TestClass]
    public class FactionWarServiceTests
    {
        private TestWorld World;
        private GameObject.Services.FactionWarService.FactionWarService _service;
        private ClientSession _angel;
        private ClientSession _demon;
        private ClientSession _elsewhere;
        private MapInstance _camp;
        private Mock<IMessageBus> _bus;
        private (Act4RaidType? Raid, System.Guid? Opening) _openRaid;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.WorldConfiguration.Value.Act4Channel = true;
            _angel = await World.CreateSessionAsync();
            _demon = await World.CreateSessionAsync();
            _elsewhere = await World.CreateSessionAsync();
            var glacernon = World.GetBaseMap(TestWorld.TestMapId);
            glacernon.IsAct4 = true;
            _angel.Character.MapInstance = glacernon;
            _demon.Character.MapInstance = glacernon;
            _elsewhere.Character.MapInstance = World.GetBaseMap(TestWorld.ShopMapId);
            _angel.Character.Faction = FactionType.Angel;
            _demon.Character.Faction = FactionType.Demon;
            _angel.Character.Level = 50;
            _demon.Character.Level = 55;
            _camp = glacernon;
            var maps = World.Freeze<Mock<IMapInstanceAccessorService>>();
            maps.Setup(m => m.GetBaseMapById(It.IsAny<short>())).Returns(glacernon);
            maps.Setup(m => m.GetMapInstance(glacernon.MapInstanceId)).Returns(glacernon);
            World.Inject(new List<NpcMonsterDto>
            {
                new() { NpcMonsterVNum = 556, Role = MonsterRole.FactionGuardian, MaxHp = 1000, Level = 70 },
            });
            World.MapSpots.Single(s => s.MapSpotType == MapSpotType.Act4RaidGate).MapId = TestWorld.TestMapId;
            World.Inject(new List<MapTypeMapDto> { new() { MapId = TestWorld.ShopMapId, MapTypeId = MapTypeType.Act42 } });
            _bus = World.Freeze<Mock<IMessageBus>>();
            _service = World.Create<GameObject.Services.FactionWarService.FactionWarService>();
        }

        [TestMethod]
        public async Task AFullSideCallsLordMukraju()
        {
            await new Spec("At one hundred percent the side's bar empties and Lord Mukraju appears in its camp")
                .WhenAsync(TheAngelKillsTheDemon_Times, 100)
                .Then(TheAngelSideShouldBeIn_, Act4WarMode.Guardian)
                .And(TheAngelSideShouldBeAt_, 0)
                .And(LordMukrajuShouldStandInTheCamp_, true)
                .And(GlacernonShouldBeToldMukrajuAppearedInTheAngelCamp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKillInTheFirstMinuteOfAMonthCountsForThatMonth()
        {
            await new Spec("A kill made before the monthly job has run starts the month and stays in it")
                .Given(BothSidesFoughtLastMonth)
                .WhenAsync(TheAngelKillsTheDemon_Times, 1)
                .Then(OnlyTheNewKillIsOnRecord)
                .ExecuteAsync();
        }

        private void BothSidesFoughtLastMonth()
        {
            foreach (var character in new[] { _angel.Character, _demon.Character })
            {
                character.Act4ResetAt = World.Clock.GetCurrentInstant() - NodaTime.Duration.FromDays(40);
                character.Act4Points = 500;
                character.MonthlyAct4Points = 1000;
                character.Act4Kill = 20;
                character.Act4Dead = 20;
            }
        }

        private void OnlyTheNewKillIsOnRecord()
        {
            Assert.AreEqual((1, 0), (_angel.Character.Act4Kill, _angel.Character.Act4Dead));
            Assert.AreEqual((0, 1, 0), (_demon.Character.Act4Kill, _demon.Character.Act4Dead, _demon.Character.Act4Points));
            Assert.IsTrue(_angel.Character.Act4Points is > 0 and < 500);
            Assert.AreEqual(_angel.Character.Act4Points, _angel.Character.MonthlyAct4Points);
            Assert.AreEqual(0, _demon.Character.MonthlyAct4Points);
            Assert.IsFalse(_angel.Character.ResetAct4IfDue(World.Clock.GetCurrentInstant()), "the monthly job has nothing left to clear");
        }

        [TestMethod]
        public async Task KillsDoNotCountWhileMukrajuIsOut()
        {
            await new Spec("A side waiting on Lord Mukraju gains nothing from more kills")
                .GivenAsync(TheAngelKillsTheDemon_Times, 100)
                .WhenAsync(TheAngelKillsTheDemon_Times, 3)
                .Then(TheAngelSideShouldBeAt_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillingMukrajuOpensARaid()
        {
            await new Spec("Killing Lord Mukraju opens one of the four raids to his side for an hour")
                .GivenAsync(TheAngelKillsTheDemon_Times, 100)
                .WhenAsync(LordMukrajuIsKilled)
                .Then(TheAngelSideShouldBeIn_, Act4WarMode.RaidOpen)
                .And(TheHudShouldShowTheOpenRaidFor_Seconds, 3600)
                .And(TheDemonSideShouldBeIn_, Act4WarMode.Gathering)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MukrajuLeavesWhenNotKilledInTime()
        {
            await new Spec("Lord Mukraju leaves after five minutes and the side starts gathering again")
                .GivenAsync(TheAngelKillsTheDemon_Times, 100)
                .WhenAsync(_MinutesPass, 5)
                .Then(TheAngelSideShouldBeIn_, Act4WarMode.Gathering)
                .And(LordMukrajuShouldStandInTheCamp_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChangingSideSwapsTheBarAndTheRaidGate()
        {
            await new Spec("A player who changes side sees the new side's bar, loses the old raid gate and gets the new one")
                .GivenAsync(TheAngelKillsTheDemon_Times, 100)
                .AndAsync(LordMukrajuIsKilled)
                .WhenAsync(TheAngelBecomesADemon)
                .Then(TheAngelShouldSeeTheDemonBar)
                .And(TheRaidGateShownLastTo_ShouldBeClosed_, "angel", true)
                .WhenAsync(TheDemonBecomesAnAngel)
                .Then(TheRaidGateShownLastTo_ShouldBeClosed_, "demon", false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRaidClosesAfterAnHour()
        {
            await new Spec("An open raid closes after an hour and the side starts gathering again")
                .GivenAsync(TheAngelKillsTheDemon_Times, 100)
                .AndAsync(LordMukrajuIsKilled)
                .WhenAsync(_MinutesPass, 60)
                .Then(TheAngelSideShouldBeIn_, Act4WarMode.Gathering)
                .And(NoRaidShouldBeOpenForTheAngels)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBarsOutliveARestart()
        {
            await new Spec("After a restart each side stands where it stood, and keeps gathering from there")
                .GivenAsync(TheAngelKillsTheDemon_Times, 42)
                .AndAsync(_MinutesPass, 0)
                .WhenAsync(TheServerRestarts)
                .Then(TheAngelSideShouldBeAt_, 4200)
                .And(TheDemonSideShouldBeAt_, 0)
                .WhenAsync(TheAngelKillsTheDemon_Times, 1)
                .AndAsync(_MinutesPass, 0)
                .AndAsync(TheServerRestarts)
                .Then(TheAngelSideShouldBeAt_, 4300)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LordMukrajuIsBackAfterARestart()
        {
            await new Spec("A restart while Lord Mukraju is out brings him back for his full five minutes")
                .GivenAsync(TheAngelKillsTheDemon_Times, 100)
                .AndAsync(_MinutesPass, 4)
                .And(LordMukrajuIsGoneWithTheServer)
                .WhenAsync(TheServerRestarts)
                .AndAsync(_MinutesPass, 4)
                .Then(TheAngelSideShouldBeIn_, Act4WarMode.Guardian)
                .And(LordMukrajuShouldStandInTheCamp_, true)
                .WhenAsync(LordMukrajuIsKilled)
                .Then(TheAngelSideShouldBeIn_, Act4WarMode.RaidOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOpenRaidIsOpenAgainAfterARestart()
        {
            await new Spec("A restart while a raid is open opens the same raid again for a full hour")
                .GivenAsync(TheAngelKillsTheDemon_Times, 100)
                .AndAsync(LordMukrajuIsKilled)
                .AndAsync(_MinutesPass, 50)
                .And(TheOpenRaidIsNoted)
                .WhenAsync(TheServerRestarts)
                .Then(TheHudShouldShowTheOpenRaidFor_Seconds, 3600)
                .And(TheSameRaidShouldBeOpen)
                .WhenAsync(_MinutesPass, 60)
                .AndAsync(TheServerRestarts)
                .Then(TheAngelSideShouldBeIn_, Act4WarMode.Gathering)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherServersWarIsLeftAlone()
        {
            await new Spec("A server with another number does not take over this one's war")
                .GivenAsync(TheAngelKillsTheDemon_Times, 42)
                .AndAsync(_MinutesPass, 0)
                .And(TheServerGetsAnotherNumber)
                .WhenAsync(TheServerRestarts)
                .Then(TheAngelSideShouldBeAt_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWarOnAnOrdinaryChannelLeavesTheStoredOneAlone()
        {
            await new Spec("Glacernon fought over on an ordinary channel changes nothing of the Act 4 channel's war")
                .GivenAsync(TheAngelKillsTheDemon_Times, 42)
                .AndAsync(_MinutesPass, 0)
                .And(ThisIsAnOrdinaryChannel)
                .AndAsync(TheServerRestarts)
                .WhenAsync(TheAngelKillsTheDemon_Times, 1)
                .AndAsync(_MinutesPass, 0)
                .Then(TheAngelSideShouldBeAt_, 100)
                .AndAsync(TheStoredAngelSideShouldBeAt_, 4200)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEnemyKillMovesTheKillersSideOnePercent()
        {
            await new Spec("Killing an enemy moves the killer's side one percent closer to its raid")
                .WhenAsync(TheAngelKillsTheDemon_Times, 3)
                .Then(TheAngelSideShouldBeAt_, 300)
                .And(TheDemonSideShouldBeAt_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProgressCountsUpToTheRaid()
        {
            await new Spec("A side one kill short of its raid stands at ninety-nine percent")
                .WhenAsync(TheAngelKillsTheDemon_Times, 99)
                .Then(TheAngelSideShouldBeAt_, 9900)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MonsterKillsMoveTheKillersSide()
        {
            await new Spec("Each monster killed moves the killer's side a twentieth of a percent")
                .WhenAsync(TheAngelKills_Monsters, 20)
                .Then(TheAngelSideShouldBeAt_, 100)
                .And(TheDemonSideShouldBeAt_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHudOnlyHearsOfWholePercents()
        {
            await new Spec("Glacernon is only sent the progress once a monster kill moves the shown percentage")
                .WhenAsync(TheAngelKills_Monsters, 19)
                .Then(TheDemonShouldHaveBeenSent_Huds, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHudShowsEachWholePercentFromMonsters()
        {
            await new Spec("The monster kill that completes a percent sends Glacernon the new progress")
                .WhenAsync(TheAngelKills_Monsters, 20)
                .Then(TheHudOf_ShouldShowTheAngelsAt_, "demon", (byte)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MonsterKillsCanCallLordMukraju()
        {
            await new Spec("Monster kills alone can fill the bar and call Lord Mukraju")
                .WhenAsync(TheAngelKills_Monsters, 2000)
                .Then(TheAngelSideShouldBeIn_, Act4WarMode.Guardian)
                .And(LordMukrajuShouldStandInTheCamp_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANeutralMonsterKillChangesNothing()
        {
            await new Spec("A player without a side moves no bar")
                .Given(TheAngelIsNeutral)
                .WhenAsync(TheAngelKills_Monsters, 20)
                .Then(TheAngelSideShouldBeAt_, 0)
                .And(TheDemonSideShouldBeAt_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKillIsCountedForBothPlayers()
        {
            await new Spec("The killer scores a kill and a hundred points, the victim a death and loses a point")
                .Given(TheDemonHas_Points, 5)
                .WhenAsync(TheAngelKillsTheDemon_Times, 1)
                .Then(TheAngelShouldHave_Kills_Deaths_Points, 1, 0, 100)
                .And(TheDemonShouldHave_Deaths_PointsEarnedAnd_Left, 1, 5, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFarWeakerVictimGivesNoPoints()
        {
            await new Spec("A victim more than ten levels away from the killer gives no points")
                .Given(TheDemonIsLevel_, (byte)30)
                .WhenAsync(TheAngelKillsTheDemon_Times, 1)
                .Then(TheAngelShouldHave_Kills_Deaths_Points, 1, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStrongerChampionGivesMorePoints()
        {
            await new Spec("A champion who defeats a stronger champion earns more points")
                .Given(TheirChampionLevelsAre_And_, (byte)10, (byte)20)
                .WhenAsync(TheAngelKillsTheDemon_Times, 1)
                .Then(TheAngelShouldHave_Kills_Deaths_Points, 1, 0, 200)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterInBitorenTundraGivesPoints()
        {
            await new Spec("Each monster killed in Bitoren Tundra earns thirty points")
                .WhenAsync(TheAngelKills_Monsters, 2)
                .Then(TheAngelShouldHave_Kills_Deaths_Points, 0, 0, 60)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterInTheUnknownLandGivesMorePoints()
        {
            await new Spec("Each monster killed in the Unknown Land earns seventy-five points")
                .Given(TheAngelIsOnMap_, TestWorld.ShopMapId)
                .WhenAsync(TheAngelKills_Monsters, 2)
                .Then(TheAngelShouldHave_Kills_Deaths_Points, 0, 0, 150)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterElsewhereGivesNoPoints()
        {
            await new Spec("A monster killed on any other map of Glacernon earns no points")
                .Given(TheRaidGateIsOnAnotherMap)
                .WhenAsync(TheAngelKills_Monsters, 2)
                .Then(TheAngelShouldHave_Kills_Deaths_Points, 0, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PointsDoNotGoBelowZero()
        {
            await new Spec("A victim without points stays at zero")
                .WhenAsync(TheAngelKillsTheDemon_Times, 1)
                .Then(TheDemonShouldHave_Deaths_PointsEarnedAnd_Left, 1, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASameFactionKillChangesNothing()
        {
            await new Spec("A kill between two players of one faction is not part of the war")
                .Given(TheDemonIsAnAngel)
                .WhenAsync(TheAngelKillsTheDemon_Times, 1)
                .Then(TheAngelSideShouldBeAt_, 0)
                .And(NoRecordBoxShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GlacernonHearsOfTheKill()
        {
            await new Spec("Each side in Glacernon reads about its own player only and gets the new progress")
                .WhenAsync(TheAngelKillsTheDemon_Times, 1)
                .Then(_ShouldOnlyRead_About_In_, "angel", Game18NConstString.SomeoneDefeatDemon, "angel", SayColorType.Green)
                .And(_ShouldOnlyRead_About_In_, "demon", Game18NConstString.SomeonePowerStolenByAngel, "demon", SayColorType.Red)
                .And(TheHudOf_ShouldShowTheAngelsAt_, "demon", (byte)1)
                .And(NobodyOutsideGlacernonShouldHearOfIt)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GlacernonHearsOfADemonsKill()
        {
            await new Spec("A demon's kill names an angel as the defeated side and a devil as the thief")
                .WhenAsync(TheDemonKillsTheAngel)
                .Then(_ShouldOnlyRead_About_In_, "demon", Game18NConstString.SomeoneDefeatAngel, "demon", SayColorType.Green)
                .And(_ShouldOnlyRead_About_In_, "angel", Game18NConstString.SomeonePowerStolenByDevil, "angel", SayColorType.Red)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKillCountsTowardsTheKillersFamilyMissions()
        {
            await new Spec("An enemy defeated by a family member counts towards that family's Glacernon missions")
                .Given(TheAngelIsInFamily_, 4L)
                .WhenAsync(TheAngelKillsTheDemon_Times, 2)
                .Then(Family_ShouldHaveBeenToldOf_DefeatedEnemies, 4L, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKillOutsideTheWarCountsForNoFamily()
        {
            await new Spec("A kill between two players of one faction counts towards no family mission")
                .Given(TheAngelIsInFamily_, 4L)
                .And(TheDemonIsAnAngel)
                .WhenAsync(TheAngelKillsTheDemon_Times, 1)
                .Then(Family_ShouldHaveBeenToldOf_DefeatedEnemies, 4L, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public void TheHudCountsDownToTheMonthlyReset()
        {
            World.Clock.Reset(ServerTime.At(2026, 11, 30, 23, 0));
            var fc = _service.GenerateFc(_demon.Character);
            Assert.AreEqual(FactionType.Demon, fc.Faction);
            Assert.AreEqual(60, fc.MinutesUntilReset);
            Assert.AreEqual(Act4WarMode.Gathering, fc.Angel?.Mode);
            Assert.AreEqual(Act4WarMode.Gathering, fc.Demon?.Mode);
        }

        private void TheAngelIsInFamily_(long familyId) => _angel.Character.Family = new Family { FamilyId = familyId };

        private void Family_ShouldHaveBeenToldOf_DefeatedEnemies(long familyId, int kills)
        {
            var killer = _angel.Character.CharacterId;
            _bus.Verify(b => b.PublishAsync(new GlacernonEnemyDefeatedEvent(familyId, killer), It.IsAny<DeliveryOptions?>()), Times.Exactly(kills));
        }

        private async Task TheAngelKillsTheDemon_Times(int kills)
        {
            for (var i = 0; i < kills; i++)
            {
                await _service.RecordKillAsync(_angel.Character, _demon.Character);
            }
        }

        private async Task TheAngelKills_Monsters(int kills)
        {
            for (var i = 0; i < kills; i++)
            {
                await _service.RecordMonsterKillAsync(_angel.Character);
            }
        }

        private Task TheAngelBecomesADemon() => ChangeSideAsync(_angel, FactionType.Demon);

        private Task TheDemonBecomesAnAngel() => ChangeSideAsync(_demon, FactionType.Angel);

        private Task ChangeSideAsync(ClientSession session, FactionType faction)
        {
            var previous = session.Character.Faction;
            session.Character.Faction = faction;
            session.LastPackets.Clear();
            return _service.ShowNewSideAsync(session.Character, previous);
        }

        private void TheAngelShouldSeeTheDemonBar() =>
            Assert.AreEqual(FactionType.Demon, _angel.LastPackets.OfType<FcPacket>().Single().Faction);

        private void TheRaidGateShownLastTo_ShouldBeClosed_(string who, bool closed)
        {
            var gate = Named(who).LastPackets.OfType<GpPacket>().Single();
            Assert.AreEqual(PortalType.BlueRaid, gate.PortalType);
            Assert.AreEqual(closed, gate.IsDisabled);
        }

        private void TheAngelIsNeutral() => _angel.Character.Faction = FactionType.Neutral;

        private void TheDemonShouldHaveBeenSent_Huds(int count) =>
            Assert.AreEqual(count, _demon.LastPackets.OfType<FcPacket>().Count());

        private MonsterComponentBundle? Mukraju() => _camp.FindMonster(m =>
            m.NpcMonster.Role == MonsterRole.FactionGuardian && m.IsAlive);

        private async Task LordMukrajuIsKilled()
        {
            Assert.IsTrue(Mukraju() is { } mukraju && await _service.GuardianDiedAsync(mukraju));
        }

        private async Task _MinutesPass(int minutes)
        {
            World.Clock.AdvanceMinutes(minutes);
            await _service.TickAsync();
        }

        private async Task TheServerRestarts()
        {
            _service = World.Create<GameObject.Services.FactionWarService.FactionWarService>();
            await _service.RestoreAsync();
        }

        private void LordMukrajuIsGoneWithTheServer()
        {
            if (Mukraju() is { } mukraju)
            {
                mukraju.IsAlive = false;
            }
        }

        private void ThisIsAnOrdinaryChannel() => World.WorldConfiguration.Value.Act4Channel = false;

        private async Task TheStoredAngelSideShouldBeAt_(int progress) =>
            Assert.AreEqual(progress, (await World.FactionWarSideDao.LoadAllAsync()).Single(s => s.Faction == FactionType.Angel).Progress);

        private void TheServerGetsAnotherNumber() => World.WorldConfiguration.Value.ServerId++;

        private void TheOpenRaidIsNoted() => _openRaid = (_service.OpenRaid(FactionType.Angel), _service.RaidOpening(FactionType.Angel));

        private void TheSameRaidShouldBeOpen()
        {
            Assert.IsNotNull(_openRaid.Opening);
            Assert.AreEqual(_openRaid, (_service.OpenRaid(FactionType.Angel), _service.RaidOpening(FactionType.Angel)));
        }

        private void TheAngelSideShouldBeIn_(Act4WarMode mode) => Assert.AreEqual(mode, _service.Mode(FactionType.Angel));

        private void TheDemonSideShouldBeIn_(Act4WarMode mode) => Assert.AreEqual(mode, _service.Mode(FactionType.Demon));

        private void LordMukrajuShouldStandInTheCamp_(bool standing) => Assert.AreEqual(standing, Mukraju() != null);

        private void GlacernonShouldBeToldMukrajuAppearedInTheAngelCamp() =>
            Assert.IsTrue(_demon.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == Game18NConstString.LordMukrajuHasAppearedInThe));

        private void TheHudShouldShowTheOpenRaidFor_Seconds(int seconds)
        {
            var raid = _service.OpenRaid(FactionType.Angel);
            Assert.IsNotNull(raid);
            var angel = _service.GenerateFc(_angel.Character).Angel;
            Assert.AreEqual((short)seconds, angel?.SecondsLeft);
            Assert.AreEqual((short)seconds, angel?.TotalSeconds);
            Assert.AreEqual(raid == Act4RaidType.Morcos, angel?.IsMorcos);
            Assert.AreEqual(raid == Act4RaidType.Hatus, angel?.IsHatus);
            Assert.AreEqual(raid == Act4RaidType.Calvina, angel?.IsCalvina);
            Assert.AreEqual(raid == Act4RaidType.Berios, angel?.IsBerios);
        }

        private void NoRaidShouldBeOpenForTheAngels() => Assert.IsNull(_service.OpenRaid(FactionType.Angel));

        private void TheDemonHas_Points(int points) => _demon.Character.EarnContribution(points, World.Clock.GetCurrentInstant());

        private void TheDemonIsLevel_(byte level) => _demon.Character.Level = level;

        private void TheirChampionLevelsAre_And_(byte angel, byte demon)
        {
            _angel.Character.HeroLevel = angel;
            _demon.Character.HeroLevel = demon;
        }

        private void TheAngelIsOnMap_(short mapId) => _angel.Character.MapInstance = World.GetBaseMap(mapId);

        private void TheRaidGateIsOnAnotherMap()
        {
            World.MapSpots.Single(s => s.MapSpotType == MapSpotType.Act4RaidGate).MapId = 134;
            _service = World.Create<GameObject.Services.FactionWarService.FactionWarService>();
        }

        private void TheDemonIsAnAngel() => _demon.Character.Faction = FactionType.Angel;

        private void TheAngelSideShouldBeAt_(int progress) =>
            Assert.AreEqual(progress, _service.Progress(FactionType.Angel));

        private void TheDemonSideShouldBeAt_(int progress) =>
            Assert.AreEqual(progress, _service.Progress(FactionType.Demon));

        private void TheAngelShouldHave_Kills_Deaths_Points(int kills, int deaths, int points) =>
            AssertCounters(_angel, kills, deaths, points, points);

        private void TheDemonShouldHave_Deaths_PointsEarnedAnd_Left(int deaths, int earned, int left) =>
            AssertCounters(_demon, 0, deaths, earned, left);

        private void NoRecordBoxShouldBeSent()
        {
            foreach (var session in new[] { _angel, _demon })
            {
                Assert.AreEqual(0, session.Character.Act4Kill);
                Assert.AreEqual(0, session.Character.Act4Dead);
                Assert.AreEqual(0, session.Character.Act4Points);
            }

            Assert.IsFalse(_angel.LastPackets.OfType<ScrPacket>().Any());
            Assert.IsFalse(_demon.LastPackets.OfType<ScrPacket>().Any());
        }

        private static void AssertCounters(ClientSession session, int kills, int deaths, int earned, int left)
        {
            Assert.AreEqual(kills, session.Character.Act4Kill);
            Assert.AreEqual(deaths, session.Character.Act4Dead);
            Assert.AreEqual(left, session.Character.Act4Points);
            PacketAssert.AreEqual(new ScrPacket { Kills = kills, Deaths = deaths, MonthlyCombatPoints = earned, CombatPointsLeft = left },
                session.LastPackets.OfType<ScrPacket>().Last());
        }

        private ClientSession Named(string who) => who == "angel" ? _angel : _demon;

        private Task TheDemonKillsTheAngel() => _service.RecordKillAsync(_demon.Character, _angel.Character);

        private void _ShouldOnlyRead_About_In_(string who, Game18NConstString message, string about, SayColorType color)
        {
            var say = Named(who).LastPackets.OfType<Sayi2Packet>().Single();
            var speaker = Named(about).Character;
            Assert.AreEqual(message, say.Message);
            Assert.AreEqual(color, say.Type);
            Assert.AreEqual(speaker.VisualId, say.VisualId);
            CollectionAssert.AreEqual(new object[] { speaker.Name }, say.Game18NArguments.ToArray());
        }

        private void TheHudOf_ShouldShowTheAngelsAt_(string who, byte percentage) =>
            Assert.AreEqual(percentage, Named(who).LastPackets.OfType<FcPacket>().Single().Angel?.Percentage);

        private void NobodyOutsideGlacernonShouldHearOfIt()
        {
            Assert.IsFalse(_elsewhere.LastPackets.OfType<Sayi2Packet>().Any());
            Assert.IsFalse(_elsewhere.LastPackets.OfType<FcPacket>().Any());
        }
    }
}
