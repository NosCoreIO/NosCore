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
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.SheepFarm;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using SheepFarm = NosCore.GameObject.Services.SheepFarmService.SheepFarmService;

namespace NosCore.GameObject.Tests.Services.SheepFarmService
{
    [TestClass]
    public class SheepFarmRunTests
    {
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(40);

        private TestWorld World;
        private SheepFarm _service;
        private Mock<IMapChangeService> _mapChange;
        private Mock<ITransformationService> _transformation;
        private Mock<IBuffService> _buffs;
        private Mock<IItemDeliveryService> _delivery;
        private readonly Mock<ISessionGroup> _room = new();
        private MapInstance _map;
        private ClientSession _hunter;
        private ClientSession _other;
        private ScriptedInstanceRun? _run;
        private MonsterComponentBundle _sheep;

        private sealed class OneRoomFarm : InstanceScript
        {
            private readonly int _farm;

            public OneRoomFarm()
            {
                Definition = InstanceDefinitionBuilder.Named(0, SheepFarm.Script, SheepFarm.Script)
                    .WithRoom(TestWorld.TestMapId, out _farm)
                    .Build();
            }

            public override void OnFirstEnter(IInstanceRun run) => run.ShowCountdown(_farm, Wait);
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(TestWorld.TestMapId);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _transformation = World.Freeze<Mock<ITransformationService>>();
            _transformation.Setup(t => t.ChangeMonsterFormAsync(It.IsAny<ClientSession>(), It.IsAny<int>()))
                .Callback((ClientSession session, int morph) => session.Character.TakeMonsterForm(morph)).Returns(Task.CompletedTask);
            _transformation.Setup(t => t.RemoveMonsterFormAsync(It.IsAny<ClientSession>()))
                .Callback((ClientSession session) => session.Character.LeaveMonsterForm()).Returns(Task.CompletedTask);
            _transformation.Setup(t => t.RemoveSpAsync(It.IsAny<ClientSession>()))
                .Callback((ClientSession session) => session.Character.TransformBack()).Returns(Task.CompletedTask);
            _buffs = World.Freeze<Mock<IBuffService>>();
            _delivery = World.Freeze<Mock<IItemDeliveryService>>();
            World.Freeze<Mock<IItemGenerationService>>().Setup(g => g.Create(It.IsAny<short>(), It.IsAny<short>()))
                .Returns((short vNum, short amount) => Mock.Of<IItemInstance>(i => i.ItemVNum == vNum && i.Amount == amount));
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCard(SheepFarm.RevivalCard)).Returns(new CardDto { CardId = SheepFarm.RevivalCard });
            cards.Setup(c => c.GetCardBCards(SheepFarm.RevivalCard)).Returns([]);
            var scripts = World.Freeze<Mock<IScriptedInstanceService>>();
            var script = new OneRoomFarm();
            scripts.Setup(s => s.LoadScriptAsync(SheepFarm.Script)).ReturnsAsync(script);
            scripts.Setup(s => s.InstantiateAsync(script, MapInstanceType.SheepFarmInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) =>
                {
                    _run = new ScriptedInstanceRun(
                        host, logic, new Dictionary<int, MapInstance> { [logic.Definition.Rooms[0].Key] = _map },
                        new NpcMonsterCatalog([]), new RandomProvider(), World.Clock, World.Clock,
                        World.SessionRegistry, World.Create<AggroService>(),
                        World.Create<GameObject.Services.MapItemGenerationService.ItemThrowService>(), NullLogger.Instance,
                        World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30), World.ScriptVerbs);
                    return _run;
                });
            scripts.Setup(s => s.GetRun(It.IsAny<Guid>())).Returns(() => _run);
            _service = World.Create<SheepFarm>();

            _hunter = await PlayerAtAsync(10, 10);
            _other = await PlayerAtAsync(11, 11);
            _map.Sessions = _room.Object;
            _sheep = _map.SummonMonster(new NpcMonsterDto { NpcMonsterVNum = 9, MaxHp = 292 }, 12, 10, false);
        }

        [TestMethod]
        public async Task ThePlayersOnTheWorldMapAreAskedToJoin()
        {
            await new Spec("When the sign-up opens a player on a world map is asked whether to join the Sheep Farm raid")
                .WhenAsync(TheSignUpOpensAsync)
                .Then(_ShouldBeAskedToJoin, _hunter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SigningUpShowsTheWait()
        {
            await new Spec("A player who says yes sees the wait window with the time left")
                .GivenAsync(TheSignUpOpensAsync)
                .WhenAsync(_SignsUpAsync, _hunter)
                .Then(_ShouldSeeTheWaitWindow_, _hunter, BsInfoMode.Open)
                .And(_ShouldBeToldTheEventIsOn, _hunter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidTeamMemberCannotSignUp()
        {
            await new Spec("A player in a raid team is refused and stays out of the farm")
                .GivenAsync(TheSignUpOpensAsync)
                .And(_IsInARaidTeam, _hunter)
                .AndAsync(_SignsUpAsync, _hunter)
                .AndAsync(_SignsUpAsync, _other)
                .WhenAsync(TheSignUpClosesAsync)
                .Then(_ShouldBeTold_, _hunter, Game18NConstString.YouCantRegisterWhileYoureOnRaid)
                .And(_ShouldNotBeAHunter, _hunter)
                .And(_ShouldBeAHunter, _other)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhoJoinsARaidTeamAfterSigningUpStaysOut()
        {
            await new Spec("A player who signs up and then joins a raid team is not taken into the farm and hears why")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(_SignsUpAsync, _hunter)
                .AndAsync(_SignsUpAsync, _other)
                .And(_IsInARaidTeam, _hunter)
                .WhenAsync(TheSignUpClosesAsync)
                .Then(_ShouldNotBeAHunter, _hunter)
                .And(_ShouldBeTold_, _hunter, Game18NConstString.YouCantRegisterWhileYoureOnRaid)
                .And(_ShouldBeAHunter, _other)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhoWaitsForAnotherMiniGameCannotSignUp()
        {
            await new Spec("A player signed up for another mini-game is told so and stays out of the farm")
                .GivenAsync(TheSignUpOpensAsync)
                .And(_WaitsForAnotherMiniGame, _hunter)
                .AndAsync(_SignsUpAsync, _hunter)
                .AndAsync(_SignsUpAsync, _other)
                .WhenAsync(TheSignUpClosesAsync)
                .Then(_ShouldBeTold_, _hunter, Game18NConstString.YouAreAlreadyRegisteredForAnotherMiniGame)
                .And(_ShouldNotBeAHunter, _hunter)
                .And(_ShouldBeAHunter, _other)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithdrawingClosesTheWaitAndKeepsThePlayerOut()
        {
            await new Spec("A player who withdraws is told so and is not taken to the farm")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(_SignsUpAsync, _hunter)
                .AndAsync(_SignsUpAsync, _other)
                .WhenAsync(_WithdrawsAsync, _hunter)
                .AndAsync(TheSignUpClosesAsync)
                .Then(_ShouldSeeTheWaitWindow_, _hunter, BsInfoMode.Close)
                .And(_ShouldBeTold_, _hunter, Game18NConstString.RegistrationForTheSheepFarmWasWithdrawn)
                .And(_ShouldNotBeAHunter, _hunter)
                .And(_ShouldBeAHunter, _other)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoLogsBackInBeforeTheSignUpClosesIsStillTakenIn()
        {
            await new Spec("A player who signed up, lost the connection and is back before the sign-up closes goes in with the others")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(_SignsUpAsync, _hunter)
                .AndAsync(_SignsUpAsync, _other)
                .AndAsync(TheHunterLogsBackInAsync)
                .WhenAsync(TheSignUpClosesAsync)
                .Then(TheHunterShouldBeOnTheNewConnectionInTheFarm)
                .And(_ShouldBeAHunter, _other)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerStillLoadingInWhenTheSignUpClosesIsLeftOut()
        {
            await new Spec("A player who signed up and is still loading in on a new connection when the sign-up closes stays where they are")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(_SignsUpAsync, _hunter)
                .AndAsync(_SignsUpAsync, _other)
                .AndAsync(TheHunterIsLoadingBackInAsync)
                .WhenAsync(TheSignUpClosesAsync)
                .Then(TheHunterShouldBeOutsideTheFarm)
                .And(_ShouldBeAHunter, _other)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryoneWhoSignedUpGoesInAsASheep()
        {
            await new Spec("The players who signed up lose their buffs, take the raid's look and are moved to the farm with an empty ranking")
                .WhenAsync(TheRaidBeginsAsync)
                .Then(_ShouldHaveTakenTheRaidLook, _hunter)
                .And(_ShouldHaveLostTheirBuffs, _hunter)
                .And(_ShouldHaveBeenMovedToTheFarm, _hunter)
                .And(_ShouldSeeTheRanking_, _hunter, SrlstType.Open)
                .And(_ShouldSeeTheWaitWindow_, _hunter, BsInfoMode.Close)
                .And(_ShouldHave_Points_SheepAnd_Kills, _hunter, 0, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerOnASpecialistCardTakesItOff()
        {
            await new Spec("A player who signed up while transformed is taken out of the specialist card first")
                .Given(_IsTransformed, _hunter)
                .WhenAsync(TheRaidBeginsAsync)
                .Then(_ShouldHaveLeftTheSpecialistCard, _hunter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheStartIsCountedDown()
        {
            await new Spec("Thirty seconds before the catching opens the farm is told so")
                .GivenAsync(TheRaidBeginsAsync)
                .WhenAsync(TheWaitRunsDownTo_SecondsAsync, 30)
                .Then(TheFarmShouldBeWarnedOf_Seconds, 30)
                .And(TheCatchingShouldNotBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCatchingOpensWhenTheWaitIsOver()
        {
            await new Spec("Once the wait is over the ranking starts and the catching opens")
                .GivenAsync(TheRaidBeginsAsync)
                .WhenAsync(TheCatchingOpensAsync)
                .Then(TheFarmShouldSeeTheRanking_, SrlstType.Start)
                .And(TheCatchingShouldBeOpen)
                .And(TheFarmShouldBeTold_, Game18NConstString.TheSheepFarmRaidStartsSoon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NothingIsCaughtBeforeTheCatchingOpens()
        {
            await new Spec("A catch tried during the wait does nothing")
                .GivenAsync(TheRaidBeginsAsync)
                .WhenAsync(_TriesToCatchTheSheepAsync, _hunter)
                .Then(TheSheepShouldStillBeThere)
                .And(_ShouldHave_Points_SheepAnd_Kills, _hunter, 0, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASheepTwoCellsAwayIsCaught()
        {
            await new Spec("A sheep two cells away is caught: five points, the ranking says so and the sheep is gone")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .WhenAsync(_CatchesTheSheepAsync, _hunter)
                .Then(_ShouldHave_Points_SheepAnd_Kills, _hunter, 5, 1, 0)
                .And(TheFarmShouldSee_Ranked_With_SheepAnd_Kills, _hunter, 5, 1, 0)
                .And(TheFarmShouldSee_Catch, _hunter)
                .And(TheSheepShouldBeGone)
                .And(_ShouldBeKeptFromCatching, _hunter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASheepThreeCellsAwayIsTooFar()
        {
            await new Spec("A sheep three cells away is not caught and the player is told it is too far")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .And(TheSheepStandsAt_, (short)13, (short)10)
                .WhenAsync(_TriesToCatchTheSheepAsync, _hunter)
                .ThenAsync(_ShouldEventuallyBeToldItIsTooFar, _hunter)
                .And(TheSheepShouldStillBeThere)
                .And(_ShouldHave_Points_SheepAnd_Kills, _hunter, 0, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACatchClosesTheCatchingForTenSeconds()
        {
            await new Spec("For ten seconds after a catch the player catches nothing more, then the catching opens again")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .AndAsync(_CatchesTheSheepAsync, _hunter)
                .And(AnotherSheepStandsBesideThePlayers)
                .WhenAsync(_TriesToCatchTheSheepAsync, _hunter)
                .Then(TheSheepShouldStillBeThere)
                .AndAsync(TheCooldownPassesAsync)
                .Then(_ShouldBeLetCatchAgain, _hunter)
                .AndAsync(_CatchesTheSheepAsync, _hunter)
                .Then(_ShouldHave_Points_SheepAnd_Kills, _hunter, 10, 2, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task StrikingAPlayerTakesTwentyPointsFromThem()
        {
            await new Spec("A player struck from one cell away falls and loses twenty points, which the striker gains with a kill")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .WhenAsync(_Strikes_Async, _hunter, _other)
                .Then(_ShouldHave_Points_SheepAnd_Kills, _hunter, 20, 0, 1)
                .And(_ShouldHave_Points_SheepAnd_Kills, _other, -20, 0, 0)
                .And(_ShouldBeDown, _other)
                .And(_ShouldHaveLostTheirBuffs, _other)
                .And(_ShouldBeToldTheyStandUpInTwentySeconds, _other)
                .And(_ShouldBeTold_, _hunter, Game18NConstString.TheEnemyIsAlreadyDefeated)
                .And(TheFarmShouldSee_FallTo_, _other, _hunter)
                .And(TheFarmShouldSee_Ranked_With_SheepAnd_Kills, _other, -20, 0, 0)
                .And(TheFarmShouldSee_Ranked_With_SheepAnd_Kills, _hunter, 20, 0, 1)
                .And(_ShouldBeKeptFromCatching, _hunter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenPlayerNeitherCatchesNorIsStruckAgain()
        {
            await new Spec("A player who is down catches nothing and cannot be struck a second time")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .AndAsync(_Strikes_Async, _hunter, _other)
                .AndAsync(TheCooldownPassesAsync)
                .WhenAsync(_TriesToCatchTheSheepAsync, _other)
                .AndAsync(_TriesToStrike_Async, _hunter, _other)
                .Then(TheSheepShouldStillBeThere)
                .And(_ShouldHave_Points_SheepAnd_Kills, _other, -20, 0, 0)
                .And(_ShouldHave_Points_SheepAnd_Kills, _hunter, 20, 0, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenPlayerStandsUpElsewhereAfterTwentySeconds()
        {
            await new Spec("Twenty seconds after the fall the player stands up on another cell with the revival card")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .AndAsync(_Strikes_Async, _hunter, _other)
                .WhenAsync(TheDownTimePassesAsync)
                .Then(_ShouldBeStanding, _other)
                .And(TheFarmShouldSee_StandUpAndMove, _other)
                .And(_ShouldCarryTheRevivalCard, _other)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoFallsToSomethingElseStandsUpAfterTwentySecondsWithTheirPoints()
        {
            await new Spec("A fall that is not a catch costs no points and ends twenty seconds later")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .AndAsync(_FallsAsync, _other)
                .WhenAsync(TheDownTimePassesAsync)
                .Then(_ShouldBeStanding, _other)
                .And(_ShouldBeToldTheyStandUpInTwentySeconds, _other)
                .And(_ShouldHave_Points_SheepAnd_Kills, _other, 0, 0, 0)
                .And(_ShouldWearTheRaidLook, _other)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoFallsWhileTheOthersAreTakenInStaysOut()
        {
            await new Spec("A player who falls after the sign-up closed but before their turn to be moved is left where they are")
                .Given(WhoeverIsNotMovedFirstFalls)
                .AndAsync(TheSignUpOpensAsync)
                .AndAsync(_SignsUpAsync, _hunter)
                .AndAsync(_SignsUpAsync, _other)
                .WhenAsync(TheSignUpClosesForTheFirstPlayerAsync)
                .Then(OnlyOnePlayerShouldBeAHunter)
                .And(TheOneLeftOutShouldSeeTheWaitClose)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoCannotBeMovedKeepsTheirOwnLook()
        {
            await new Spec("A player whose move to the field does not happen sees the wait close and gets their own look back")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(_SignsUpAsync, _hunter)
                .AndAsync(_SignsUpAsync, _other)
                .And(_StandsOnAMapTheyCannotLeave, _hunter)
                .WhenAsync(TheSignUpClosesAsync)
                .Then(_ShouldSeeTheWaitWindow_, _hunter, BsInfoMode.Close)
                .And(_ShouldNotBeAHunter, _hunter)
                .And(_ShouldBeInTheirOwnLook, _hunter)
                .And(_ShouldBeAHunter, _other)
                .ExecuteAsync();
        }

        private void _StandsOnAMapTheyCannotLeave(ClientSession session) =>
            session.Character.MapInstance = World.GetBaseMap(TestWorld.ShopMapId);

        private void _ShouldBeInTheirOwnLook(ClientSession session) => Assert.IsFalse(session.Character.InMonsterForm);

        private void TheOneLeftOutShouldSeeTheWaitClose() =>
            _ShouldSeeTheWaitWindow_(new[] { _hunter, _other }.Single(session => session.Character.SheepFarm == null), BsInfoMode.Close);

        [TestMethod]
        public async Task TheCatchingStaysClosedOnceTheRankingIsOut()
        {
            await new Spec("A cooldown that runs out after the final ranking does not open the catching again")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .AndAsync(_CatchesTheSheepAsync, _hunter)
                .WhenAsync(TheRaidEndsAsync)
                .AndAsync(TheCooldownPassesAsync)
                .Then(_ShouldNotBeLetCatchAgain, _hunter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheEndClosesTheRanking()
        {
            await new Spec("When the raid ends the farm is sent the final ranking and nothing more is caught")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .WhenAsync(TheRaidEndsAsync)
                .AndAsync(_TriesToCatchTheSheepAsync, _hunter)
                .Then(TheFarmShouldSeeTheRanking_, SrlstType.End)
                .And(TheSheepShouldStillBeThere)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBestRankedAreGivenTheMost()
        {
            await new Spec("Players are paid by their rank on the final ranking")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .And(_HasScored_AtSecond_, _hunter, 40, 100)
                .And(_HasScored_AtSecond_, _other, 60, 200)
                .WhenAsync(TheRaidEndsAsync)
                .Then(_ShouldBeGiven_GiftBoxesAnd_Coins, _other, (short)3, (short)15)
                .And(_ShouldBeGiven_GiftBoxesAnd_Coins, _hunter, (short)2, (short)10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OfTwoEqualScoresTheFirstReachedRanksHigher()
        {
            await new Spec("Of two players with the same score the one who reached it first is ranked higher")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .And(_HasScored_AtSecond_, _hunter, 40, 200)
                .And(_HasScored_AtSecond_, _other, 40, 100)
                .WhenAsync(TheRaidEndsAsync)
                .Then(_ShouldBeGiven_GiftBoxesAnd_Coins, _other, (short)3, (short)15)
                .And(_ShouldBeGiven_GiftBoxesAnd_Coins, _hunter, (short)2, (short)10)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(-20)]
        public async Task APlayerWithoutPointsIsGivenNothing(int score)
        {
            await new Spec("A player who ends on no points is given nothing, even in second place")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .And(_HasScored_AtSecond_, _hunter, 40, 100)
                .And(_HasScored_AtSecond_, _other, score, 100)
                .WhenAsync(TheRaidEndsAsync)
                .Then(_ShouldBeGiven_GiftBoxesAnd_Coins, _hunter, (short)3, (short)15)
                .And(_ShouldBeGivenNothing, _other)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(1, 3, 15)]
        [DataRow(2, 2, 10)]
        [DataRow(3, 1, 10)]
        [DataRow(4, 1, 7)]
        [DataRow(9, 1, 7)]
        public void EachRankHasItsPrize(int rank, int giftBoxes, int coins) =>
            Assert.AreEqual(((short)giftBoxes, (short)coins), SheepFarm.Prize(rank));

        [TestMethod]
        public async Task TheLastMinuteIsAnnouncedOnce()
        {
            await new Spec("Four minutes after the catching opened the farm is told once that a minute is left")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheCatchingOpensAsync)
                .WhenAsync(_SecondsPassAsync, 230)
                .Then(TheLastMinuteShouldHaveBeenTold_Times, 0)
                .AndAsync(_SecondsPassAsync, 10)
                .AndAsync(_SecondsPassAsync, 1)
                .Then(TheLastMinuteShouldHaveBeenTold_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GoingBackGivesThePlayerTheirOwnLookAgain()
        {
            await new Spec("A player sent back leaves the raid's look and ranking behind and returns to their map")
                .GivenAsync(TheRaidBeginsAsync)
                .And(_ShouldWearTheRaidLook, _hunter)
                .WhenAsync(_IsSentBackAsync, _hunter)
                .Then(_ShouldNotBeAHunter, _hunter)
                .And(_ShouldHaveLeftTheRaidLook, _hunter)
                .And(_ShouldSeeTheRanking_, _hunter, SrlstType.Close)
                .And(_ShouldSeeTheRaidWindowsClear, _hunter)
                .And(_ShouldHaveBeenSentHome, _hunter)
                .ExecuteAsync();
        }

        private async Task TheHunterLogsBackInAsync() => _hunter = At(await World.LogBackInAsync(_hunter), 10, 10);

        private async Task TheHunterIsLoadingBackInAsync() =>
            _hunter = At(await World.LogBackInAsync(_hunter, isLoadingIn: true), 10, 10);

        private void TheHunterShouldBeOutsideTheFarm() => Assert.AreSame(_map, _hunter.Character.MapInstance);

        private void TheHunterShouldBeOnTheNewConnectionInTheFarm() => _ShouldBeAHunter(_hunter);

        private async Task<ClientSession> PlayerAtAsync(short x, short y) => At(await World.CreateSessionAsync(), x, y);

        private ClientSession At(ClientSession session, short x, short y)
        {
            session.Character.MapInstance = _map;
            session.Character.PositionX = x;
            session.Character.PositionY = y;
            World.SessionRegistry.UpdateCharacter(session.ConnectedChannel.Id, session.Character.CharacterId, _map.MapInstanceId);
            return session;
        }

        private int _armed;

        private async Task TheSignUpOpensAsync()
        {
            _armed = World.Clock.ArmedTimers;
            Assert.IsTrue(_service.TryStart(false));
            await UntilAsync(() => new[] { _hunter, _other }.All(s => s.LastPackets.OfType<QnamliPacket>().Any()));
        }

        private Task _SignsUpAsync(ClientSession session) => _service.SignUpAsync(session);

        private Task _WithdrawsAsync(ClientSession session) => _service.CancelAsync(session);

        private async Task TheSignUpClosesAsync()
        {
            // The sign-up wait is armed after the question has gone out; a clock moved before that is missed.
            await World.Clock.WhenArmedAsync(_armed);
            World.Clock.AdvanceSeconds((int)SheepFarm.SignUpTime.TotalSeconds + 1);
            await UntilAsync(() => _other.LastPackets.OfType<SrlstPacket>().Any(p => p.Type == SrlstType.Open));
            _map.MapInstanceType = MapInstanceType.SheepFarmInstance;
        }

        private async Task TheRaidBeginsAsync()
        {
            await TheSignUpOpensAsync();
            await _SignsUpAsync(_hunter);
            await _SignsUpAsync(_other);
            await TheSignUpClosesAsync();
            await UntilAsync(() => _run is { IsUnderWay: true });
            // Queued behind the start, so the script's countdown has reached the host once this returns.
            await _run.NotNull().RunHostAsync(() => Task.CompletedTask);
        }

        private void _IsTransformed(ClientSession session) => Assert.IsTrue(session.Character.Transform());

        private async Task TheWaitRunsDownTo_SecondsAsync(int left)
        {
            World.Clock.AdvanceSeconds((int)Wait.TotalSeconds - left);
            await _run.NotNull().Host.TickAsync(_run.NotNull());
        }

        private Task TheCatchingOpensAsync() => TheWaitRunsDownTo_SecondsAsync(0);

        private async Task _TriesToCatchTheSheepAsync(ClientSession session)
        {
            await _service.CatchAsync(session, VisualType.Monster, _sheep.VisualId);
            await Task.Delay(100);
        }

        private void _WaitsForAnotherMiniGame(ClientSession session)
        {
            var id = session.Character.CharacterId;
            World.Create<ISignUpService>().Add(Mock.Of<ISignUpList>(l => l.SignedUpAs == Engagement.SignedUpForMiniGame && l.Holds(id)));
        }

        private void _IsInARaidTeam(ClientSession session) => session.Character.Group.Raid = new ScriptedInstance();

        private async Task _CatchesTheSheepAsync(ClientSession session)
        {
            var sheep = _sheep;
            await _service.CatchAsync(session, VisualType.Monster, sheep.VisualId);
            await UntilAsync(() => !sheep.IsAlive);
        }

        private async Task _Strikes_Async(ClientSession striker, ClientSession struck)
        {
            await _service.CatchAsync(striker, VisualType.Player, struck.Character.CharacterId);
            await UntilAsync(() => !struck.Character.IsAlive
                && striker.LastPackets.OfType<ShClosePacket>().Any());
        }

        private async Task _TriesToStrike_Async(ClientSession striker, ClientSession struck)
        {
            await _service.CatchAsync(striker, VisualType.Player, struck.Character.CharacterId);
            await Task.Delay(100);
        }

        private void TheSheepStandsAt_(short x, short y)
        {
            _sheep.PositionX = x;
            _sheep.PositionY = y;
        }

        private void AnotherSheepStandsBesideThePlayers() =>
            _sheep = _map.SummonMonster(new NpcMonsterDto { NpcMonsterVNum = 9, MaxHp = 292 }, 11, 10, false);

        private Task TheCooldownPassesAsync()
        {
            World.Clock.AdvanceSeconds((int)SheepFarm.CatchCooldown.TotalSeconds);
            return _run.NotNull().Host.HudTickAsync(_run.NotNull());
        }

        private static void LoseAllHealth(ClientSession session) =>
            session.Character.Update(static (ref HealthComponent health) =>
            {
                health.Hp = 0;
                health.IsAlive = false;
            });

        private void WhoeverIsNotMovedFirstFalls() =>
            _mapChange.Setup(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()))
                .Callback((ClientSession moved, Guid _, int? _, int? _) => LoseAllHealth(moved == _hunter ? _other : _hunter))
                .Returns(Task.CompletedTask);

        private async Task TheSignUpClosesForTheFirstPlayerAsync()
        {
            await World.Clock.WhenArmedAsync(_armed);
            World.Clock.AdvanceSeconds((int)SheepFarm.SignUpTime.TotalSeconds + 1);
            await UntilAsync(() => _run is { IsUnderWay: true });
        }

        private void OnlyOnePlayerShouldBeAHunter()
        {
            var hunter = new[] { _hunter, _other }.Single(session => session.Character.SheepFarm != null);
            Assert.IsTrue(hunter.Character.IsAlive);
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);
        }

        // The fall takes a monster's look away, as it does outside the raid.
        private async Task _FallsAsync(ClientSession session)
        {
            LoseAllHealth(session);
            session.Character.LeaveMonsterForm();
            await _service.PlayerDownAsync(session.Character);
            await UntilAsync(() => session.Character.SheepFarm is { RevivesAt: not null });
        }

        private Task TheDownTimePassesAsync()
        {
            World.Clock.AdvanceSeconds((int)SheepFarm.DownTime.TotalSeconds);
            return _run.NotNull().Host.HudTickAsync(_run.NotNull());
        }

        private void _HasScored_AtSecond_(ClientSession session, int score, int second) =>
            session.Character.SheepFarm = new SheepFarmHunter(score, ScoredAt: Instant.FromUnixTimeSeconds(second));

        private async Task _SecondsPassAsync(int seconds)
        {
            World.Clock.AdvanceSeconds(seconds);
            await _run.NotNull().Host.TickAsync(_run.NotNull());
        }

        private void TheLastMinuteShouldHaveBeenTold_Times(int times) =>
            Assert.AreEqual(times, Broadcast().OfType<MsgiPacket>().Count(p => p.Message == Game18NConstString.ServerWillShutdownInAMinute));

        private void _ShouldBeGiven_GiftBoxesAnd_Coins(ClientSession session, short giftBoxes, short coins)
        {
            var id = session.Character.CharacterId;
            foreach (var (vNum, amount) in new[] { (SheepFarm.GiftBox, giftBoxes), (SheepFarm.Coin, coins) })
            {
                _delivery.Verify(d => d.GiveAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == id),
                    It.Is<IItemInstance>(i => i.ItemVNum == vNum && i.Amount == amount), It.IsAny<IPacket>()), Times.Once);
            }
        }

        private void _ShouldBeGivenNothing(ClientSession session)
        {
            var id = session.Character.CharacterId;
            _delivery.Verify(d => d.GiveAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == id),
                It.IsAny<IItemInstance>(), It.IsAny<IPacket>()), Times.Never);
        }

        private Task TheRaidEndsAsync()
        {
            _run.NotNull().Succeed();
            return _run.NotNull().TickAsync();
        }

        private Task _IsSentBackAsync(ClientSession session) => _run.NotNull().Host.ReturnAsync(session);

        private void _ShouldBeAskedToJoin(ClientSession session)
        {
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.EventRegistration, Game18NConstString.CanNowRegisterForTheSheepFarmRaid),
                session.LastPackets.OfType<MsgiPacket>().Single(p => p.Type == MessageType.EventRegistration));
            var question = session.LastPackets.OfType<QnamliPacket>().Single();
            Assert.IsTrue(question.IsValid);
            Assert.AreEqual(QnamlType.SheepFarm, question.Type);
            Assert.AreEqual(GuriPacketType.SheepFarmJoin, ((NosCore.Packets.ClientPackets.UI.GuriPacket)question.YesPacket.NotNull()).Type);
            Assert.AreEqual(Game18NConstString.WantToJoinTheSheepFarmRaid, question.Question);
        }

        private void _ShouldSeeTheWaitWindow_(ClientSession session, BsInfoMode mode)
        {
            var window = session.LastPackets.OfType<BSInfoPacket>().Last();
            Assert.AreEqual(mode, window.Mode);
            Assert.AreEqual(BscPacketType.SheepFarm, window.Title);
            if (mode == BsInfoMode.Open)
            {
                Assert.AreEqual((short)SheepFarm.SignUpTime.TotalSeconds, window.Time);
            }
        }

        private void _ShouldBeToldTheEventIsOn(ClientSession session) =>
            Assert.IsTrue(session.LastPackets.OfType<EsfPacket>().Any(p => p.Event == EsfEventType.SheepFarm));

        private void _ShouldBeTold_(ClientSession session, Game18NConstString message) =>
            Assert.IsTrue(session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void _ShouldBeAHunter(ClientSession session) => Assert.IsNotNull(session.Character.SheepFarm);

        private void _ShouldNotBeAHunter(ClientSession session) => Assert.IsNull(session.Character.SheepFarm);

        private void _ShouldHaveTakenTheRaidLook(ClientSession session) =>
            _transformation.Verify(t => t.ChangeMonsterFormAsync(session, SheepFarm.PlayerMorph), Times.Once);

        private void _ShouldHaveLeftTheSpecialistCard(ClientSession session) =>
            _transformation.Verify(t => t.RemoveSpAsync(session), Times.Once);

        private void _ShouldHaveLostTheirBuffs(ClientSession session)
        {
            var id = session.Character.CharacterId;
            _buffs.Verify(b => b.ClearAsync(It.Is<IAliveEntity>(e => e.VisualId == id)), Times.AtLeastOnce);
        }

        private void _ShouldHaveBeenMovedToTheFarm(ClientSession session) =>
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(session, _map.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);

        private void _ShouldSeeTheRanking_(ClientSession session, SrlstType type) =>
            Assert.IsTrue(session.LastPackets.OfType<SrlstPacket>().Any(p => p.Type == type));

        private void _ShouldHave_Points_SheepAnd_Kills(ClientSession session, int score, int sheep, int kills)
        {
            var hunter = session.Character.SheepFarm.NotNull();
            Assert.AreEqual((score, sheep, kills), (hunter.Score, hunter.Sheep, hunter.Kills));
        }

        private void TheFarmShouldBeWarnedOf_Seconds(int seconds)
        {
            var warning = Broadcast().OfType<SayiPacket>().Single();
            Assert.IsNull(warning.VisualId);
            Assert.AreEqual(SayColorType.Yellow, warning.Type);
            Assert.AreEqual(Game18NConstString.TheSheepFarmRaidStartsSoon, warning.Message);
            Assert.AreEqual(10, warning.ArgumentType);
            Assert.AreEqual(((int)Game18NConstString.InSeconds).ToString(), warning.Game18NArguments[0]?.ToString());
            Assert.AreEqual(seconds.ToString(), warning.Game18NArguments[1]?.ToString());
        }

        private void TheCatchingShouldNotBeOpen() => Assert.IsFalse(Broadcast().OfType<ShOpenPacket>().Any());

        private void TheCatchingShouldBeOpen() => Assert.IsTrue(Broadcast().OfType<ShOpenPacket>().Any());

        private void TheFarmShouldSeeTheRanking_(SrlstType type) =>
            Assert.IsTrue(Broadcast().OfType<SrlstPacket>().Any(p => p.Type == type));

        private void TheFarmShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(Broadcast().OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheFarmShouldSee_Ranked_With_SheepAnd_Kills(ClientSession session, int score, int sheep, int kills) =>
            PacketAssert.AreEqual(new SrlstPacket
            {
                Type = SrlstType.Score,
                CharacterId = session.Character.CharacterId,
                Name = session.Character.Name,
                Score = score,
                Sheep = sheep,
                Kills = kills,
            }, Broadcast().OfType<SrlstPacket>().Last(p => p.CharacterId == session.Character.CharacterId));

        private void TheFarmShouldSee_Catch(ClientSession session) =>
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.CharacterAnimation,
                Argument = (uint)VisualType.Player,
                EntityId = session.Character.CharacterId,
                Value = 11,
                SecondValue = 0,
            }, Broadcast().OfType<GuriPacket>().Single());

        private void TheFarmShouldSee_FallTo_(ClientSession fallen, ClientSession striker) =>
            PacketAssert.AreEqual(new DiePacket
            {
                VisualType = VisualType.Player,
                VisualId = fallen.Character.CharacterId,
                TargetVisualType = VisualType.Player,
                TargetId = striker.Character.CharacterId,
            }, Broadcast().OfType<DiePacket>().Single());

        private void TheSheepShouldStillBeThere() => Assert.IsTrue(_sheep.IsAlive);

        private void TheSheepShouldBeGone() => Assert.IsFalse(_sheep.IsAlive);

        private void _ShouldBeKeptFromCatching(ClientSession session) =>
            Assert.IsTrue(session.LastPackets.OfType<ShClosePacket>().Any());

        private void _ShouldBeLetCatchAgain(ClientSession session) =>
            Assert.IsTrue(session.LastPackets.OfType<ShOpenPacket>().Any());

        private void _ShouldNotBeLetCatchAgain(ClientSession session) =>
            Assert.IsFalse(session.LastPackets.OfType<ShOpenPacket>().Any());

        private Task _ShouldEventuallyBeToldItIsTooFar(ClientSession session) => UntilAsync(() =>
            session.LastPackets.OfType<MsgiPacket>().Any(p => p is
            {
                Type: MessageType.Center, Message: Game18NConstString.ToFarAway, ArgumentType: 4,
            } && p.Game18NArguments[0]?.ToString() == SheepFarm.CatchRange.ToString()));

        private void _ShouldBeDown(ClientSession session)
        {
            Assert.IsFalse(session.Character.IsAlive);
            Assert.AreEqual(0, session.Character.Hp);
            Assert.IsNotNull(session.Character.SheepFarm.NotNull().RevivesAt);
        }

        private void _ShouldBeToldTheyStandUpInTwentySeconds(ClientSession session) =>
            Assert.IsTrue(session.LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.WillReviveInTwentySeconds));

        private void _ShouldBeStanding(ClientSession session)
        {
            Assert.IsTrue(session.Character.IsAlive);
            Assert.AreEqual(session.Character.MaxHp, session.Character.Hp);
            Assert.IsNull(session.Character.SheepFarm.NotNull().RevivesAt);
        }

        private void TheFarmShouldSee_StandUpAndMove(ClientSession session)
        {
            Assert.IsTrue(Broadcast().OfType<RevivePacket>().Any(p => p.VisualId == session.Character.CharacterId));
            Assert.IsTrue(Broadcast().OfType<TpPacket>().Any(p => p.VisualId == session.Character.CharacterId));
        }

        private void _ShouldCarryTheRevivalCard(ClientSession session)
        {
            var id = session.Character.CharacterId;
            _buffs.Verify(b => b.ApplyAsync(It.Is<IAliveEntity>(e => e.VisualId == id),
                It.Is<CardDto>(c => c.CardId == SheepFarm.RevivalCard), It.IsAny<IReadOnlyList<BCardDto>>(),
                It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.Once);
        }

        private void _ShouldWearTheRaidLook(ClientSession session)
        {
            Assert.IsTrue(session.Character.InMonsterForm);
            Assert.AreEqual(SheepFarm.PlayerMorph, session.Character.MonsterMorph);
        }

        private void _ShouldHaveLeftTheRaidLook(ClientSession session) =>
            Assert.IsFalse(session.Character.InMonsterForm);

        private void _ShouldSeeTheRaidWindowsClear(ClientSession session) =>
            Assert.IsTrue(session.LastPackets.OfType<EventPacket>().Any(p => p.Type == EventPacketType.ClearTimeSpaceUI));

        private void _ShouldHaveBeenSentHome(ClientSession session)
        {
            var (map, x, y) = (session.Character.MapId, session.Character.MapX, session.Character.MapY);
            _mapChange.Verify(m => m.ChangeMapAsync(session, map, x, y), Times.Once);
        }

        private IEnumerable<IPacket> Broadcast() =>
            _room.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        private static async Task UntilAsync(Func<bool> condition)
        {
            for (var i = 0; i < 300 && !condition(); i++)
            {
                await Task.Delay(10);
            }

            Assert.IsTrue(condition());
        }
    }
}
