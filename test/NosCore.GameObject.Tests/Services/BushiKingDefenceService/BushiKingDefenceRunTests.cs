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
using NosCore.Data.Enumerations.Map;
using NosCore.Data.EventPackets;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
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
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using BushiKing = NosCore.GameObject.Services.BushiKingDefenceService.BushiKingDefenceService;

namespace NosCore.GameObject.Tests.Services.BushiKingDefenceService
{
    [TestClass]
    public class BushiKingDefenceRunTests
    {
        private const int KingHp = 193262;
        private const int SoldierHp = 385;
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(35);

        private TestWorld World;
        private BushiKing _service;
        private Mock<IMapChangeService> _mapChange;
        private Mock<ITransformationService> _transformation;
        private Mock<IBuffService> _buffs;
        private Mock<IItemThrowService> _items;
        private Mock<IItemDeliveryService> _delivery;
        private readonly Mock<ISessionGroup> _room = new();
        private MapInstance _map;
        private ClientSession[] _players;
        private ScriptedInstanceRun? _run;
        private int _waveRoll;
        private int _dropRoll = 1;
        private int _armed;
        private int _seen;
        private ClientSession _beaten;

        private sealed class OneField : InstanceScript
        {
            private readonly int _field;

            public OneField()
            {
                Definition = InstanceDefinitionBuilder.Named(0, BushiKing.Script, BushiKing.Script)
                    .WithRoom(TestWorld.TestMapId, out _field)
                    .Build();
            }

            public override void OnFirstEnter(IInstanceRun run) => run.ShowCountdown(_field, Wait);
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(TestWorld.TestMapId);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _transformation = World.Freeze<Mock<ITransformationService>>();
            _buffs = World.Freeze<Mock<IBuffService>>();
            _items = World.Freeze<Mock<IItemThrowService>>();
            _delivery = World.Freeze<Mock<IItemDeliveryService>>();
            World.Freeze<Mock<IItemGenerationService>>().Setup(g => g.Create(It.IsAny<short>(), It.IsAny<short>()))
                .Returns((short vNum, short amount) => Mock.Of<IItemInstance>(i => i.ItemVNum == vNum && i.Amount == amount));
            var cards = World.Freeze<Mock<ICardCatalog>>();
            foreach (var id in new[] { BushiKing.ArrivalCard, BushiKing.SkillCard })
            {
                cards.Setup(c => c.GetCard(id)).Returns(new CardDto { CardId = id });
                cards.Setup(c => c.GetCardBCards(id)).Returns([]);
            }

            var monsters = World.Freeze<Mock<INpcMonsterCatalog>>();
            monsters.Setup(m => m.GetNpcMonster(It.IsAny<int>())).Returns((int vNum) => new NpcMonsterDto
            {
                NpcMonsterVNum = (short)vNum,
                MaxHp = vNum == BushiKing.King ? KingHp : SoldierHp,
                Speed = (byte)(vNum == BushiKing.Runner ? 10 : 8),
                CanWalk = vNum != BushiKing.King,
                IsHostile = true,
            });
            World.Random.Setup(r => r.Next(0, 100)).Returns(() => _waveRoll);
            World.Random.Setup(r => r.Next(0, BushiKing.DropOdds)).Returns(() => _dropRoll);
            World.Random.Setup(r => r.Next(30, 59)).Returns(42);
            World.Random.Setup(r => r.Next(BushiKing.FirstDrop, BushiKing.LastDrop + 1)).Returns(5953);
            var scripts = World.Freeze<Mock<IScriptedInstanceService>>();
            var script = new OneField();
            scripts.Setup(s => s.LoadScriptAsync(BushiKing.Script)).ReturnsAsync(script);
            scripts.Setup(s => s.InstantiateAsync(script, MapInstanceType.BushiKingDefenceInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) =>
                {
                    _run = new ScriptedInstanceRun(
                        host, logic, new Dictionary<int, MapInstance> { [logic.Definition.Rooms[0].Key] = _map },
                        new NpcMonsterCatalog([]), new RandomProvider(), World.Clock, World.Clock,
                        World.SessionRegistry, World.Create<AggroService>(),
                        World.Create<ItemThrowService>(), NullLogger.Instance,
                        World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30), World.ScriptVerbs);
                    return _run;
                });
            scripts.Setup(s => s.GetRun(It.IsAny<Guid>())).Returns(() => _run);
            _service = World.Create<BushiKing>();

            _players = [await PlayerAtAsync(20, 20), await PlayerAtAsync(21, 21), await PlayerAtAsync(22, 22)];
            _map.Sessions = _room.Object;
        }

        [TestMethod]
        public async Task ThePlayersOnTheWorldMapAreAskedToJoin()
        {
            await new Spec("When the sign-up opens a player on a world map is told so and asked whether to join the raid")
                .WhenAsync(TheSignUpOpensAsync)
                .Then(EveryPlayerShouldBeAskedToJoin)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SigningUpShowsTheWait()
        {
            await new Spec("A player who says yes is told the event is on and sees the wait window with the time left")
                .GivenAsync(TheSignUpOpensAsync)
                .WhenAsync(Player_SignsUpAsync, 0)
                .Then(Player_ShouldSeeTheWaitWindow_, 0, BsInfoMode.Open)
                .And(Player_ShouldBeToldTheEventIsOn, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithdrawingKeepsThePlayerOut()
        {
            await new Spec("A player who withdraws sees the wait window close and is not taken to the field")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(EveryPlayerSignsUpAsync)
                .WhenAsync(Player_WithdrawsAsync, 0)
                .AndAsync(TheSignUpClosesOnARaidAsync)
                .Then(Player_ShouldSeeTheWaitWindow_, 0, BsInfoMode.Close)
                .And(Player_ShouldNotBeInTheRaid, 0)
                .And(Player_ShouldBeInTheRaid, 1)
                .And(Player_ShouldBeInTheRaid, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayersWhoFallWhileTheFirstIsTakenInStayOut()
        {
            await new Spec("Players who fall after the sign-up closed but before their turn to be moved are left where they are")
                .Given(WhoeverIsNotMovedFirstFalls)
                .WhenAsync(TheRaidBeginsAsync)
                .Then(OnlyOnePlayerShouldBeInTheRaid)
                .And(EveryPlayersWaitShouldHaveClosed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoLogsBackInBeforeTheSignUpClosesIsStillTakenIn()
        {
            await new Spec("A player who signed up, lost the connection and is back before the sign-up closes goes in with the others")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(EveryPlayerSignsUpAsync)
                .AndAsync(Player_LogsBackInAsync, 0)
                .WhenAsync(TheSignUpClosesOnARaidAsync)
                .Then(Player_ShouldBeInTheRaid, 0)
                .And(Player_ShouldBeInTheRaid, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnePlayerIsTooFew()
        {
            await new Spec("With a single player signed up the raid is called off: they are told so, the wait closes and nobody moves")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(Player_SignsUpAsync, 0)
                .WhenAsync(TheSignUpClosesOnNothingAsync)
                .Then(Player_ShouldBeTold_, 0, Game18NConstString.NotEnoughPlayersRegistered)
                .And(Player_ReadsTheRefusalInRed, 0)
                .And(Player_ShouldSeeTheWaitWindow_, 0, BsInfoMode.Close)
                .And(Player_ShouldNotBeInTheRaid, 0)
                .And(NobodyShouldHaveBeenMoved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePlayersAreDealtIntoTwoSidesAndMovedToTheirEnds()
        {
            await new Spec("The players who signed up are dealt out red, blue, red and each is moved to their side's end of the field")
                .WhenAsync(TheRaidBeginsAsync)
                .Then(TheSidesShouldHold_RedAnd_Blue, 2, 1)
                .And(TheRedPlayersShouldHaveBeenMovedTo__, 35, 13)
                .And(TheBluePlayersShouldHaveBeenMovedTo__, 38, 59)
                .And(Player_ShouldSeeTheWaitWindow_, 0, BsInfoMode.Close)
                .And(NoPlayerShouldCarryTheArrivalCard)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryPlayerIsGivenOneOfTheRaidsLooks()
        {
            await new Spec("Each player moved into the raid is turned into one of the looks the raid gives its players")
                .WhenAsync(TheRaidBeginsAsync)
                .Then(EveryPlayerShouldWearOneOfTheRaidsLooks)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerOnASpecialistCardTakesItOff()
        {
            await new Spec("A player who signed up while transformed is taken out of the specialist card first")
                .Given(Player_IsTransformed, 0)
                .WhenAsync(TheRaidBeginsAsync)
                .Then(Player_ShouldHaveLeftTheSpecialistCard, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheStartIsCountedDown()
        {
            await new Spec("Thirty seconds before the kings appear the field is told so")
                .GivenAsync(TheRaidBeginsAsync)
                .WhenAsync(TheWaitRunsDownTo_SecondsAsync, 30)
                .Then(TheFieldShouldBeWarnedOf_Seconds, 30)
                .And(TheButtonsShouldNotBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheKingsAppearWhenTheWaitIsOver()
        {
            await new Spec("Once the wait is over the clock line and both buttons are sent and a king stands at each end, marked with its side")
                .GivenAsync(TheRaidBeginsAsync)
                .WhenAsync(TheKingsAppearAsync)
                .Then(TheFieldShouldSeeTheStartClock)
                .And(TheButtonsShouldBeOpen)
                .And(AKingOfSide_ShouldStandAt__Facing_, BushiKingSide.Blue, 66, 36, 3)
                .And(AKingOfSide_ShouldStandAt__Facing_, BushiKingSide.Red, 6, 36, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, 1, BushiKing.RedSoldier, BushiKing.BlueSoldier)]
        [DataRow(49, 1, BushiKing.RedSoldier, BushiKing.BlueSoldier)]
        [DataRow(50, 2, BushiKing.RedSoldier, BushiKing.BlueSoldier)]
        [DataRow(81, 2, BushiKing.RedSoldier, BushiKing.BlueSoldier)]
        [DataRow(82, 1, BushiKing.Runner, BushiKing.Runner)]
        [DataRow(92, 1, BushiKing.Heavy, BushiKing.Heavy)]
        public async Task ASecondAfterTheStartEachSideSendsItsSoldiers(int roll, int count, short red, short blue)
        {
            await new Spec("A second after the kings appear each side sends one or two soldiers from its own end, marked with its side")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheKingsAppearAsync)
                .And(TheWaveRollIs_, roll)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(_SoldiersOfKind_AndSide_ShouldHaveLeft__, count, red, BushiKingSide.Red, 10, 35)
                .And(_SoldiersOfKind_AndSide_ShouldHaveLeft__, count, blue, BushiKingSide.Blue, 62, 37)
                .And(TheFieldShouldSeeBothKingsAtFullHp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNextSoldiersLeaveThreeSecondsLater()
        {
            await new Spec("Nothing more leaves for two seconds, and the next soldiers leave on the third")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheKingsAppearAsync)
                .AndAsync(_SecondsPassAsync, 1)
                .AndAsync(_SecondsPassAsync, 1)
                .AndAsync(_SecondsPassAsync, 1)
                .Then(_SoldiersShouldBeOnTheField, 2)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(_SoldiersShouldBeOnTheField, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASoldierWalksFourCellsASecondTowardsTheOtherKing()
        {
            await new Spec("Each second a common soldier walks four cells along its row towards the other side's king, half as fast again as its data says")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheKingsAppearAsync)
                .AndAsync(_SecondsPassAsync, 1)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheSoldierOfSide_ShouldHaveWalkedTo__AtSpeed_, BushiKingSide.Red, 14, 35, 12)
                .And(TheSoldierOfSide_ShouldHaveWalkedTo__AtSpeed_, BushiKingSide.Blue, 58, 37, 12)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASoldierEndsItsWalkOnTheCellBeforeTheKing()
        {
            await new Spec("A soldier within a stride of the king stops on the king's row, one cell before it")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheKingsAppearAsync)
                .AndAsync(_SecondsPassAsync, 1)
                .And(TheSoldierOfSide_StandsAt__, BushiKingSide.Red, 62, 35)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheSoldierOfSide_ShouldHaveWalkedTo__AtSpeed_, BushiKingSide.Red, 65, 36, 12)
                .And(TheKingOfSide_ShouldHave_Hp, BushiKingSide.Blue, KingHp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASoldierThatReachesTheKingStrikesItOnceAndFalls()
        {
            await new Spec("A common soldier standing before the other king takes a 150th of its full HP with one blow and falls")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheKingsAppearAsync)
                .AndAsync(_SecondsPassAsync, 1)
                .And(TheSoldierOfSide_StandsAt__, BushiKingSide.Red, 65, 36)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheKingOfSide_ShouldHave_Hp, BushiKingSide.Blue, KingHp - 1288)
                .And(TheFieldShouldSeeTheBlueKingStruckFor_Leaving_, 1288, KingHp - 1288)
                .And(TheSoldierOfSide_ShouldHaveFallen, BushiKingSide.Red)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(BushiKing.RedSoldier, 1288)]
        [DataRow(BushiKing.BlueSoldier, 1288)]
        [DataRow(BushiKing.Heavy, 6442)]
        [DataRow(BushiKing.Runner, 19326)]
        [DataRow((short)2204, 12884)]
        [DataRow((short)2205, 10171)]
        [DataRow((short)2206, 5223)]
        [DataRow((short)2207, 3865)]
        [DataRow((short)2208, 24157)]
        public void EachKindOfSoldierTakesFromAKingWhatThePacketTraceShows(short vNum, int damage) =>
            Assert.AreEqual(damage, KingHp / BushiKing.KingDamageDivisor(vNum));

        [TestMethod]
        [DataRow(8, 12, 4)]
        [DataRow(7, 10, 4)]
        [DataRow(9, 13, 5)]
        [DataRow(10, 15, 5)]
        public void ASoldierWalksAtTheSpeedAndStrideOfThePacketTrace(int speed, int marchSpeed, int stride)
        {
            Assert.AreEqual(marchSpeed, BushiKing.MarchSpeed((byte)speed));
            Assert.AreEqual(stride, BushiKing.Stride((byte)marchSpeed));
        }

        [TestMethod]
        public async Task AStrikeFromFourCellsTakesHalfACommonSoldier()
        {
            await new Spec("The attack button on a soldier of the other side four cells away takes 192 HP from it, and a soldier left standing adds no points")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(ARedPlayerStands_CellsFromTheBlueSoldier, 4)
                .WhenAsync(TheRedPlayerStrikesTheBlueSoldierAsync)
                .Then(TheBlueSoldierShouldHave_Hp, SoldierHp - 192)
                .And(TheFieldShouldSeeTheStrikeFor_Leaving_Percent, 192, 64)
                .And(TheFieldShouldSeeTheRedPlayerSwing)
                .And(TheRedPlayerShouldHave_ActionPoints, 0)
                .And(TheRedPlayerShouldNotHaveBeenShownTheirPoints)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSecondStrikeFellsACommonSoldier()
        {
            await new Spec("A second strike leaves a common soldier with 1 HP, is shown leaving 1%, and the soldier falls: the striker has ten points and is shown them")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(ARedPlayerStands_CellsFromTheBlueSoldier, 4)
                .AndAsync(TheRedPlayerStrikesTheBlueSoldierAsync)
                .And(TheStrikeCooldownPasses)
                .WhenAsync(TheRedPlayerStrikesTheBlueSoldierAsync)
                .Then(TheBlueSoldierShouldHaveFallen)
                .And(TheFieldShouldSeeTheStrikeFor_Leaving_Percent, 192, 1)
                .And(TheRedPlayerShouldHave_ActionPoints, 10)
                .And(TheRedPlayerShouldHaveBeenShown_Points, 10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheAttackButtonShutsWithAStrikeAndOpensAgainHalfASecondLater()
        {
            await new Spec("A strike that lands shuts the striker's attack button, which opens again half a second later")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(ARedPlayerStands_CellsFromTheBlueSoldier, 4)
                .WhenAsync(TheRedPlayerStrikesTheBlueSoldierAsync)
                .Then(TheRedPlayersAttackButtonShouldHaveShut_TimesAndOpened_, 1, 0)
                .WhenAsync(TheAttackButtonOpensAgainAsync)
                .Then(TheRedPlayersAttackButtonShouldHaveShut_TimesAndOpened_, 1, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((short)2204, 96)]
        [DataRow((short)2205, 64)]
        [DataRow((short)2206, 48)]
        [DataRow(BushiKing.Heavy, 25)]
        [DataRow(BushiKing.Runner, 77)]
        [DataRow(BushiKing.RedSoldier, 192)]
        [DataRow(BushiKing.BlueSoldier, 192)]
        public void AStrikeTakesFromEachKindOfSoldierWhatThePacketTraceShows(short vNum, int damage) =>
            Assert.AreEqual(damage, BushiKing.StrikeDamage(vNum));

        [TestMethod]
        public async Task AStrikeIsNotTakenAgainAtOnce()
        {
            await new Spec("A second strike sent before the button has opened again does nothing")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(ARedPlayerStands_CellsFromTheBlueSoldier, 4)
                .AndAsync(TheRedPlayerStrikesTheBlueSoldierAsync)
                .WhenAsync(TheRedPlayerTriesToStrikeTheBlueSoldierAsync)
                .Then(TheBlueSoldierShouldHave_Hp, SoldierHp - 192)
                .And(TheRedPlayerShouldHave_ActionPoints, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASoldierSevenCellsAwayIsTooFar()
        {
            await new Spec("The attack button on a soldier seven cells away does nothing but tell the player it is further than six, and the button stays open")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(ARedPlayerStands_CellsFromTheBlueSoldier, 7)
                .WhenAsync(TheRedPlayerTriesToStrikeTheBlueSoldierAsync)
                .Then(TheBlueSoldierShouldHave_Hp, SoldierHp)
                .And(TheRedPlayerShouldBeToldTheSoldierIsFurtherThan_, 6)
                .And(TheRedPlayersAttackButtonShouldHaveShut_TimesAndOpened_, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(6, 0)]
        [DataRow(5, 4)]
        public async Task ASoldierWithinSixCellsIsStruck(int along, int across)
        {
            await new Spec("The attack button reaches a soldier six cells along the row, and one five along and four across")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(ARedPlayerStands_Along_AcrossFromTheBlueSoldier, along, across)
                .WhenAsync(TheRedPlayerStrikesTheBlueSoldierAsync)
                .Then(TheBlueSoldierShouldHave_Hp, SoldierHp - 192)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASoldierSixAlongAndFourAcrossIsTooFar()
        {
            await new Spec("The attack button does not reach a soldier six cells along the row and four across")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(ARedPlayerStands_Along_AcrossFromTheBlueSoldier, 6, 4)
                .WhenAsync(TheRedPlayerTriesToStrikeTheBlueSoldierAsync)
                .Then(TheBlueSoldierShouldHave_Hp, SoldierHp)
                .And(TheRedPlayerShouldBeToldTheSoldierIsFurtherThan_, 6)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerCannotStrikeTheirOwnSoldiersOrAKing()
        {
            await new Spec("The attack button does nothing to a soldier of the player's own side nor to either king")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(ARedPlayerStandsBesideTheRedSoldierAndTheBlueKing)
                .WhenAsync(TheRedPlayerTriesToStrikeTheRedSoldierAndTheBlueKingAsync)
                .Then(TheSoldierOfSide_ShouldHave_Hp, BushiKingSide.Red, SoldierHp)
                .And(TheKingOfSide_ShouldHave_Hp, BushiKingSide.Blue, KingHp)
                .And(TheRedPlayerShouldHave_ActionPoints, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenSoldierMayLeaveADrop()
        {
            await new Spec("One fallen soldier in eight leaves one of the raid's items on the row beside the lane of the side that felled it")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(ARedPlayerStands_CellsFromTheBlueSoldier, 4)
                .And(TheNextFallenSoldierLeavesADrop)
                .AndAsync(TheRedPlayerStrikesTheBlueSoldierAsync)
                .And(TheStrikeCooldownPasses)
                .WhenAsync(TheRedPlayerStrikesTheBlueSoldierAsync)
                .Then(Item_ShouldLieAt__, (short)5953, 42, 33)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASoldierFelledByTheBlueSideLeavesItsDropOnTheBlueRow()
        {
            await new Spec("What a soldier felled by a blue player leaves lies on row 39, the blue side's")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(TheBluePlayerStands_CellsFromTheRedSoldier, 4)
                .And(TheNextFallenSoldierLeavesADrop)
                .AndAsync(TheBluePlayerStrikesTheRedSoldierAsync)
                .And(TheStrikeCooldownPasses)
                .WhenAsync(TheBluePlayerStrikesTheRedSoldierAsync)
                .Then(Item_ShouldLieAt__, (short)5953, 42, 39)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASoldierThatFallsToAStrikeUsuallyLeavesNothing()
        {
            await new Spec("A fallen soldier leaves nothing when the roll goes against it")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(ARedPlayerStands_CellsFromTheBlueSoldier, 4)
                .AndAsync(TheRedPlayerStrikesTheBlueSoldierAsync)
                .And(TheStrikeCooldownPasses)
                .WhenAsync(TheRedPlayerStrikesTheBlueSoldierAsync)
                .Then(NothingShouldLieOnTheField)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((short)5952, (short)2204)]
        [DataRow((short)5953, (short)2205)]
        [DataRow((short)5956, (short)2208)]
        public async Task PickingUpADropCallsInASoldierForThePlayersSide(short item, short soldier)
        {
            await new Spec("A player who picks up what a soldier dropped has one more soldier leave their own side's end")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheKingsAppearAsync)
                .WhenAsync(TheRedPlayerPicksUp_Async, item)
                .Then(_SoldiersOfKind_AndSide_ShouldHaveLeft__, 1, soldier, BushiKingSide.Red, 10, 35)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSkillTakesPartOfAnEnemyPlayersHp()
        {
            await new Spec("The skill button on a player of the other side takes a fifth of their full HP and leaves them under its card")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheKingsAppearAsync)
                .And(TheRedAndBluePlayersStand_CellsApart, 6)
                .WhenAsync(TheRedPlayerUsesTheSkillOnTheBluePlayerAsync)
                .Then(TheBluePlayerShouldHaveTaken_HitsOfTheSkill, 1)
                .And(TheFieldShouldSeeTheSkillOnTheBluePlayer)
                .And(TheBluePlayerShouldCarryTheSkillCard)
                .And(TheFieldShouldSeeTheRedPlayerSwing)
                .And(TheRedPlayerShouldHave_ActionPoints, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePlayerWhoseLastHpTheSkillTakesIsHeldInPlace()
        {
            await new Spec("A player whose last HP the skill takes is held in place and can neither strike nor be struck again")
                .GivenAsync(TheBluePlayerIsBeatenAsync)
                .Then(TheBluePlayerShouldBeHeldInPlace)
                .WhenAsync(_SecondsOfTheRaidPassAsync, 1)
                .Then(TheFieldShouldSeeTheBluePlayerHeld)
                .And(TheBluePlayerShouldBeHeldInPlace)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABeatenPlayerFallsAfterTenSeconds()
        {
            await new Spec("Ten seconds after being beaten the player falls and is told so")
                .GivenAsync(TheBluePlayerIsBeatenAsync)
                .WhenAsync(_SecondsOfTheRaidPassAsync, 10)
                .Then(TheBluePlayerShouldBeDown)
                .And(TheBluePlayerShouldBeToldTheyAreDefeated)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(290, 285)]
        [DataRow(0, 0)]
        public async Task AFallenPlayerStandsUpAtTheirEndWithFewerPoints(int before, int after)
        {
            await new Spec("Ten seconds after the fall the player stands up at their side's end with full HP and five points less")
                .GivenAsync(TheBluePlayerIsBeatenAsync)
                .And(TheBluePlayerHas_ActionPoints, before)
                .AndAsync(_SecondsOfTheRaidPassAsync, 10)
                .WhenAsync(_SecondsOfTheRaidPassAsync, 10)
                .Then(TheBluePlayerShouldStandAtTheirEnd)
                .And(TheBluePlayerShouldBeToldTheyHave_Points, after)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerSentHomeWhileHeldCanMoveAgain()
        {
            await new Spec("A player sent home while held in place is free again")
                .GivenAsync(TheBluePlayerIsBeatenAsync)
                .WhenAsync(TheBluePlayerIsSentBackAsync)
                .Then(TheBluePlayerShouldBeFree)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSkillWaitsTwelveSeconds()
        {
            await new Spec("The skill does nothing again until twelve seconds have passed")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheKingsAppearAsync)
                .And(TheRedAndBluePlayersStand_CellsApart, 6)
                .AndAsync(TheRedPlayerUsesTheSkillOnTheBluePlayerAsync)
                .WhenAsync(TheRedPlayerTriesTheSkillOnTheBluePlayerAsync)
                .Then(TheBluePlayerShouldHaveTaken_HitsOfTheSkill, 1)
                .And(_SecondsGoBy, 12)
                .AndAsync(TheRedPlayerUsesTheSkillOnTheBluePlayerAsync)
                .Then(TheBluePlayerShouldHaveTaken_HitsOfTheSkill, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSkillDoesNothingToATeamMateOrFromTooFar()
        {
            await new Spec("The skill does nothing to a player of the same side, nor to an enemy nine cells away")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheKingsAppearAsync)
                .And(TheRedAndBluePlayersStand_CellsApart, 9)
                .WhenAsync(TheRedPlayerTriesTheSkillOnTheBluePlayerAsync)
                .AndAsync(TheRedPlayerTriesTheSkillOnTheirTeamMateAsync)
                .Then(TheBluePlayerShouldHaveTaken_HitsOfTheSkill, 0)
                .And(TheOtherRedPlayerShouldHaveAllTheirHp)
                .And(TheRedPlayerShouldHave_ActionPoints, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRaidEndsWhenAKingFalls()
        {
            await new Spec("The blow that takes the blue king's last HP ends the raid: red has won, the field is cleared and the idle are told so")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(TheKingOfSide_Has_Hp, BushiKingSide.Blue, 1000)
                .And(TheSoldierOfSide_StandsAt__, BushiKingSide.Red, 65, 36)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheFieldShouldBeTold_, Game18NConstString.RedTeamWon)
                .And(TheFieldShouldSeeTheBlueKingStruckFor_Leaving_, 1288, 0)
                .And(EveryMonsterShouldBeGone)
                .And(TheFieldShouldSeeTheBlueKingAtZero)
                .And(EveryPlayerShouldBeToldTheyDidTooLittle)
                .And(NobodyShouldHaveBeenPaid)
                .And(TheRaidShouldBeOver)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoFelledASoldierIsNotToldTheyDidTooLittle()
        {
            await new Spec("A player who felled a soldier is not told they did too little when the raid ends")
                .GivenAsync(ARedAndABluePlayerHaveEachFelledASoldierAsync)
                .And(TheKingOfSide_Has_Hp, BushiKingSide.Blue, 1000)
                .And(TheSoldierOfSide_StandsAt__, BushiKingSide.Red, 65, 36)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheRedPlayerShouldNotBeToldTheyDidTooLittle)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerAlreadyLeavingAtTheEndIsNotPaid()
        {
            await new Spec("A player whose connection is already closing as the raid ends is paid nothing, and the others are paid as usual")
                .GivenAsync(ARedAndABluePlayerHaveEachFelledASoldierAsync)
                .And(TheKingOfSide_Has_Hp, BushiKingSide.Blue, 1000)
                .And(TheSoldierOfSide_StandsAt__, BushiKingSide.Red, 65, 36)
                .AndAsync(TheRedPlayerIsLeavingAsync)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheRedPlayerShouldHaveReceivedNothing)
                .And(TheBluePlayerShouldHaveReceived_Of_ToldBy_, 5, (short)5947, Game18NConstString.YouWillReceiveTheFollowingObjectX)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSideThatWonIsPaidMoreThanTheOther()
        {
            await new Spec("When red wins, a red player who felled a soldier receives two of item 5957 and ten of item 5947, and a blue one five of item 5947")
                .GivenAsync(ARedAndABluePlayerHaveEachFelledASoldierAsync)
                .And(TheKingOfSide_Has_Hp, BushiKingSide.Blue, 1000)
                .And(TheSoldierOfSide_StandsAt__, BushiKingSide.Red, 65, 36)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheRedPlayerShouldHaveReceived_Of_ToldBy_, 2, (short)5957, Game18NConstString.ReceivedThisItem)
                .And(TheRedPlayerShouldHaveReceived_Of_ToldBy_, 10, (short)5947, Game18NConstString.YouWillReceiveTheFollowingObjectX)
                .And(TheBluePlayerShouldHaveReceived_Of_ToldBy_, 5, (short)5947, Game18NConstString.YouWillReceiveTheFollowingObjectX)
                .And(TheBluePlayerShouldNotHaveReceivedItem_, (short)5957)
                .And(TheOtherRedPlayerShouldHaveReceivedNothing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NothingIsStruckOnceTheRaidIsOver()
        {
            await new Spec("Once a king has fallen the buttons do nothing and no more soldiers leave")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(TheRedAndBluePlayersStand_CellsApart, 6)
                .And(TheKingOfSide_Has_Hp, BushiKingSide.Blue, 1000)
                .And(TheSoldierOfSide_StandsAt__, BushiKingSide.Red, 65, 36)
                .AndAsync(_SecondsPassAsync, 1)
                .WhenAsync(TheRedPlayerTriesTheSkillOnTheBluePlayerAsync)
                .AndAsync(_SecondsPassAsync, 3)
                .Then(TheBluePlayerShouldHaveTaken_HitsOfTheSkill, 0)
                .And(_SoldiersShouldBeOnTheField, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TimesUpIsSaidNineteenSecondsAfterTheEnd()
        {
            await new Spec("Nineteen seconds after a king falls the field is told the time is up, once")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(TheKingOfSide_Has_Hp, BushiKingSide.Blue, 1000)
                .And(TheSoldierOfSide_StandsAt__, BushiKingSide.Red, 65, 36)
                .AndAsync(_SecondsPassAsync, 1)
                .AndAsync(_SecondsPassAfterTheEndAsync, 18)
                .Then(TheFieldShouldHaveBeenToldTheTimeIsUp_Times, 0)
                .WhenAsync(_SecondsPassAfterTheEndAsync, 1)
                .AndAsync(_SecondsPassAfterTheEndAsync, 1)
                .Then(TheFieldShouldHaveBeenToldTheTimeIsUp_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(5000, 9000, Game18NConstString.BlueTeamWon)]
        [DataRow(9000, 5000, Game18NConstString.RedTeamWon)]
        [DataRow(7000, 7000, Game18NConstString.Draw)]
        public async Task WhenNeitherKingFallsTheOneWithMoreHpLeftWins(int red, int blue, Game18NConstString line)
        {
            await new Spec("A raid the script ends with both kings standing goes to the side whose king has more HP left")
                .GivenAsync(ASoldierOfEachSideIsOnTheFieldAsync)
                .And(TheKingOfSide_Has_Hp, BushiKingSide.Red, red)
                .And(TheKingOfSide_Has_Hp, BushiKingSide.Blue, blue)
                .WhenAsync(TheScriptEndsTheRaidAsync)
                .Then(TheFieldShouldBeTold_, line)
                .And(EveryMonsterShouldBeGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GoingBackClosesTheButtons()
        {
            await new Spec("A player sent back leaves the raid, has both buttons shut and returns to their map with the arrival card")
                .GivenAsync(TheRaidBeginsAsync)
                .WhenAsync(Player_IsSentBackAsync, 0)
                .Then(Player_ShouldNotBeInTheRaid, 0)
                .And(Player_ShouldSeeTheRaidWindowsClear, 0)
                .And(Player_ShouldSeeBothButtonsShut, 0)
                .And(Player_ShouldHaveBeenSentHome, 0)
                .ExecuteAsync();
        }

        private ClientSession Red => _players.First(p => p.Character.BushiKing?.Side == BushiKingSide.Red);

        private ClientSession OtherRed => _players.Last(p => p.Character.BushiKing?.Side == BushiKingSide.Red);

        private ClientSession Blue => _players.First(p => p.Character.BushiKing?.Side == BushiKingSide.Blue);

        private ScriptedInstanceRun Run => _run.NotNull();

        private MonsterComponentBundle King(BushiKingSide side) =>
            _map.EnumerateMonsters().Single(m => m.VNum == BushiKing.King && m.PositionX == (side == BushiKingSide.Red ? 6 : 66));

        private MonsterComponentBundle Soldier(BushiKingSide side) =>
            _map.EnumerateMonsters().Where(m => m.VNum == (side == BushiKingSide.Red ? BushiKing.RedSoldier : BushiKing.BlueSoldier))
                .OrderByDescending(m => m.IsAlive).First();

        private async Task Player_LogsBackInAsync(int player) =>
            _players[player] = At(await World.LogBackInAsync(_players[player]), 20, 20);

        private async Task<ClientSession> PlayerAtAsync(short x, short y) => At(await World.CreateSessionAsync(), x, y);

        private ClientSession At(ClientSession session, short x, short y)
        {
            session.Character.MapInstance = _map;
            session.Character.PositionX = x;
            session.Character.PositionY = y;
            World.SessionRegistry.UpdateCharacter(session.ConnectedChannel.Id, session.Character.CharacterId, _map.MapInstanceId);
            return session;
        }

        private async Task TheSignUpOpensAsync()
        {
            _armed = World.Clock.ArmedTimers;
            Assert.IsTrue(_service.TryStart(false));
            await UntilAsync(() => _players.All(p => p.LastPackets.OfType<BushiKingQuestionPacket>().Any()));
        }

        private Task Player_SignsUpAsync(int player) => _service.SignUpAsync(_players[player]);

        private async Task EveryPlayerSignsUpAsync()
        {
            foreach (var player in _players)
            {
                await _service.SignUpAsync(player);
            }
        }

        private Task Player_WithdrawsAsync(int player) => _service.CancelAsync(_players[player]);

        private async Task TheSignUpClosesAsync()
        {
            // The sign-up wait is armed after the question has gone out; a clock moved before that is missed.
            await World.Clock.WhenArmedAsync(_armed);
            World.Clock.AdvanceSeconds((int)BushiKing.SignUpTime.TotalSeconds + 1);
        }

        private async Task TheSignUpClosesOnARaidAsync()
        {
            await TheSignUpClosesAsync();
            await UntilAsync(() => _run is { IsUnderWay: true });
            _map.MapInstanceType = MapInstanceType.BushiKingDefenceInstance;
            // Queued behind the start, so the script's countdown has reached the host once this returns.
            await Run.RunHostAsync(() => Task.CompletedTask);
        }

        private async Task TheSignUpClosesOnNothingAsync()
        {
            await TheSignUpClosesAsync();
            await UntilAsync(() => _players[0].LastPackets.OfType<BSInfoPacket>().Any(p => p.Mode == BsInfoMode.Close));
        }

        private async Task TheRaidBeginsAsync()
        {
            await TheSignUpOpensAsync();
            await EveryPlayerSignsUpAsync();
            await TheSignUpClosesOnARaidAsync();
        }

        private void WhoeverIsNotMovedFirstFalls() =>
            _mapChange.Setup(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()))
                .Callback((ClientSession moved, Guid _, int? _, int? _) =>
                {
                    foreach (var other in _players.Where(player => player != moved))
                    {
                        other.Character.Update(static (ref HealthComponent health) =>
                        {
                            health.Hp = 0;
                            health.IsAlive = false;
                        });
                    }
                })
                .Returns(Task.CompletedTask);

        private void EveryPlayersWaitShouldHaveClosed() =>
            Assert.IsTrue(_players.All(player => player.LastPackets.OfType<BSInfoPacket>().Last().Mode == BsInfoMode.Close));

        private void OnlyOnePlayerShouldBeInTheRaid() =>
            Assert.IsTrue(_players.Single(player => player.Character.BushiKing != null).Character.IsAlive);

        private void Player_IsTransformed(int player) => Assert.IsTrue(_players[player].Character.Transform());

        private async Task TheWaitRunsDownTo_SecondsAsync(int left)
        {
            World.Clock.AdvanceSeconds((int)Wait.TotalSeconds - left);
            await Run.Host.TickAsync(Run);
        }

        private Task TheKingsAppearAsync() => TheWaitRunsDownTo_SecondsAsync(0);

        private void TheWaveRollIs_(int roll) => _waveRoll = roll;

        private async Task _SecondsPassAsync(int seconds)
        {
            _seen = Broadcast().Count();
            for (var i = 0; i < seconds; i++)
            {
                World.Clock.AdvanceSeconds(1);
                await Run.Host.TickAsync(Run);
            }
        }

        private async Task _SecondsPassAfterTheEndAsync(int seconds)
        {
            World.Clock.AdvanceSeconds(seconds);
            await Run.Host.HudTickAsync(Run);
        }

        private void _SecondsGoBy(int seconds) => World.Clock.AdvanceSeconds(seconds);

        private async Task ASoldierOfEachSideIsOnTheFieldAsync()
        {
            await TheRaidBeginsAsync();
            await TheKingsAppearAsync();
            await _SecondsPassAsync(1);
        }

        private void TheSoldierOfSide_StandsAt__(BushiKingSide side, int x, int y)
        {
            var soldier = Soldier(side);
            soldier.PositionX = (short)x;
            soldier.PositionY = (short)y;
        }

        private void TheKingOfSide_Has_Hp(BushiKingSide side, int hp)
        {
            var king = King(side);
            king.Hp = hp;
        }

        private void ARedPlayerStands_CellsFromTheBlueSoldier(int cells)
        {
            var soldier = Soldier(BushiKingSide.Blue);
            Red.Character.PositionX = (short)(soldier.PositionX - cells);
            Red.Character.PositionY = soldier.PositionY;
        }

        private void ARedPlayerStandsBesideTheRedSoldierAndTheBlueKing()
        {
            TheSoldierOfSide_StandsAt__(BushiKingSide.Red, 64, 36);
            Red.Character.PositionX = 64;
            Red.Character.PositionY = 37;
        }

        private void ARedPlayerStands_Along_AcrossFromTheBlueSoldier(int along, int across)
        {
            var soldier = Soldier(BushiKingSide.Blue);
            Red.Character.PositionX = (short)(soldier.PositionX - along);
            Red.Character.PositionY = (short)(soldier.PositionY - across);
        }

        private void TheBluePlayerStands_CellsFromTheRedSoldier(int cells)
        {
            var soldier = Soldier(BushiKingSide.Red);
            Blue.Character.PositionX = (short)(soldier.PositionX + cells);
            Blue.Character.PositionY = soldier.PositionY;
        }

        private void TheRedAndBluePlayersStand_CellsApart(int cells)
        {
            Red.Character.PositionX = 30;
            Red.Character.PositionY = 30;
            OtherRed.Character.PositionX = 30;
            OtherRed.Character.PositionY = 31;
            Blue.Character.PositionX = (short)(30 + cells);
            Blue.Character.PositionY = 30;
            Blue.Character.Hp = Blue.Character.MaxHp;
            OtherRed.Character.Hp = OtherRed.Character.MaxHp;
        }

        private void TheBluePlayerHas_Hp(int hp) => Blue.Character.Hp = hp;

        private void TheNextFallenSoldierLeavesADrop() => _dropRoll = 0;

        private void TheStrikeCooldownPasses() => World.Clock.AdvanceMilliseconds((long)BushiKing.StrikeCooldown.TotalMilliseconds);

        private Task TheRedPlayerStrikesTheBlueSoldierAsync() => StrikesAsync(Red, BushiKingSide.Blue);

        private Task TheBluePlayerStrikesTheRedSoldierAsync() => StrikesAsync(Blue, BushiKingSide.Red);

        // The button shutting is the last thing a strike that lands sends its striker before the soldier's fall.
        private async Task StrikesAsync(ClientSession striker, BushiKingSide side)
        {
            var shut = striker.LastPackets.OfType<ToriaClosePacket>().Count();
            await _service.StrikeAsync(striker, VisualType.Monster, Soldier(side).VisualId);
            await UntilAsync(() => striker.LastPackets.OfType<ToriaClosePacket>().Count() == shut + 1);
            await SettledAsync();
        }

        private async Task TheAttackButtonOpensAgainAsync()
        {
            TheStrikeCooldownPasses();
            await UntilAsync(() => Red.LastPackets.OfType<ToriaOpenPacket>().Any());
        }

        private async Task ARedAndABluePlayerHaveEachFelledASoldierAsync()
        {
            await ASoldierOfEachSideIsOnTheFieldAsync();
            ARedPlayerStands_CellsFromTheBlueSoldier(4);
            TheBluePlayerStands_CellsFromTheRedSoldier(4);
            await TheRedPlayerStrikesTheBlueSoldierAsync();
            await TheBluePlayerStrikesTheRedSoldierAsync();
            TheStrikeCooldownPasses();
            await TheRedPlayerStrikesTheBlueSoldierAsync();
            await TheBluePlayerStrikesTheRedSoldierAsync();
            // The next soldiers leave three seconds after the first.
            await _SecondsPassAsync(3);
        }

        private async Task TheRedPlayerTriesToStrikeTheBlueSoldierAsync()
        {
            await _service.StrikeAsync(Red, VisualType.Monster, Soldier(BushiKingSide.Blue).VisualId);
            await SettledAsync();
        }

        private async Task TheRedPlayerTriesToStrikeTheRedSoldierAndTheBlueKingAsync()
        {
            await _service.StrikeAsync(Red, VisualType.Monster, Soldier(BushiKingSide.Red).VisualId);
            await _service.StrikeAsync(Red, VisualType.Monster, King(BushiKingSide.Blue).VisualId);
            await SettledAsync();
        }

        private async Task TheRedPlayerPicksUp_Async(short item)
        {
            await _service.CollectAsync(Red, item);
            await SettledAsync();
        }

        private async Task TheRedPlayerUsesTheSkillOnTheBluePlayerAsync()
        {
            var swings = Broadcast().OfType<GuriPacket>().Count();
            await _service.UseSkillAsync(Red, VisualType.Player, Blue.Character.CharacterId);
            await UntilAsync(() => Broadcast().OfType<GuriPacket>().Count() == swings + 1);
        }

        private async Task TheRedPlayerTriesTheSkillOnTheBluePlayerAsync()
        {
            await _service.UseSkillAsync(Red, VisualType.Player, Blue.Character.CharacterId);
            await SettledAsync();
        }

        private async Task TheRedPlayerTriesTheSkillOnTheirTeamMateAsync()
        {
            await _service.UseSkillAsync(Red, VisualType.Player, OtherRed.Character.CharacterId);
            await SettledAsync();
        }

        private async Task TheScriptEndsTheRaidAsync()
        {
            Run.Succeed();
            await Run.TickAsync();
            await UntilAsync(() => Broadcast().OfType<MsgiPacket>().Any());
        }

        private Task Player_IsSentBackAsync(int player) => Run.Host.ReturnAsync(_players[player]);

        // Whatever was asked of the run has been carried out once work queued behind it has run.
        private async Task SettledAsync()
        {
            var settled = false;
            await Run.RunHostAsync(() =>
            {
                settled = true;
                return Task.CompletedTask;
            });
            if (Run.EndState == null)
            {
                await UntilAsync(() => settled);
            }
        }

        private void EveryPlayerShouldBeAskedToJoin()
        {
            foreach (var player in _players)
            {
                Assert.IsTrue(player.LastPackets.OfType<MsgiPacket>().Any(p => p is
                {
                    Type: MessageType.EventRegistration, Message: Game18NConstString.CannowRegisterForTheBushiKingDefenceRaid,
                }));
                var question = player.LastPackets.OfType<BushiKingQuestionPacket>().Single();
                Assert.IsTrue(question.IsValid);
                Assert.IsInstanceOfType<BushiKingJoinPacket>(question.YesPacket);
                Assert.AreEqual(Game18NConstString.WantToJoinTheBushiKingDefenceRaid, question.Question);
            }
        }

        private void Player_ShouldSeeTheWaitWindow_(int player, BsInfoMode mode)
        {
            var window = _players[player].LastPackets.OfType<BSInfoPacket>().Last();
            Assert.AreEqual(mode, window.Mode);
            Assert.AreEqual(BscPacketType.BushiKingDefence, window.Title);
            Assert.AreEqual(mode == BsInfoMode.Open ? (short)BushiKing.SignUpTime.TotalSeconds : (short)0, window.Time);
        }

        private void Player_ShouldBeToldTheEventIsOn(int player) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<EsfPacket>().Any(p => p.Event == EsfEventType.BushiKingDefence));

        private void Player_ReadsTheRefusalInRed(int player) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<SayiPacket>()
                .Any(p => p.Type == SayColorType.Red && p.Message == Game18NConstString.NotEnoughPlayersRegistered));

        private void Player_ShouldBeTold_(int player, Game18NConstString message) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<MsgiPacket>().Any(p => p.Type == MessageType.Default && p.Message == message));

        private void Player_ShouldBeInTheRaid(int player) => Assert.IsNotNull(_players[player].Character.BushiKing);

        private void Player_ShouldNotBeInTheRaid(int player) => Assert.IsNull(_players[player].Character.BushiKing);

        private void NobodyShouldHaveBeenMoved() =>
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()), Times.Never);

        private void TheSidesShouldHold_RedAnd_Blue(int red, int blue)
        {
            Assert.AreEqual(red, _players.Count(p => p.Character.BushiKing?.Side == BushiKingSide.Red));
            Assert.AreEqual(blue, _players.Count(p => p.Character.BushiKing?.Side == BushiKingSide.Blue));
        }

        private void TheRedPlayersShouldHaveBeenMovedTo__(int x, int y) => ShouldHaveBeenMoved(BushiKingSide.Red, x, y);

        private void TheBluePlayersShouldHaveBeenMovedTo__(int x, int y) => ShouldHaveBeenMoved(BushiKingSide.Blue, x, y);

        private void ShouldHaveBeenMoved(BushiKingSide side, int x, int y)
        {
            foreach (var player in _players.Where(p => p.Character.BushiKing?.Side == side))
            {
                _mapChange.Verify(m => m.ChangeMapInstanceAsync(player, _map.MapInstanceId, x, y), Times.Once);
            }
        }

        private void NoPlayerShouldCarryTheArrivalCard() =>
            _buffs.Verify(b => b.ApplyAsync(It.IsAny<IAliveEntity>(), It.Is<CardDto>(c => c.CardId == BushiKing.ArrivalCard),
                It.IsAny<IReadOnlyList<BCardDto>>(), It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.Never);

        private void ShouldCarry(ClientSession session, short cardId)
        {
            var id = session.Character.CharacterId;
            _buffs.Verify(b => b.ApplyAsync(It.Is<IAliveEntity>(e => e.VisualId == id),
                It.Is<CardDto>(c => c.CardId == cardId), It.IsAny<IReadOnlyList<BCardDto>>(),
                It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.AtLeastOnce);
        }

        private void EveryPlayerShouldWearOneOfTheRaidsLooks()
        {
            foreach (var session in _players)
            {
                _transformation.Verify(t => t.ChangeMonsterFormAsync(session,
                    It.Is<int>(look => BushiKing.PlayerLooks.Contains(look))), Times.Once);
            }
        }

        private void Player_ShouldHaveLeftTheSpecialistCard(int player) =>
            _transformation.Verify(t => t.RemoveSpAsync(_players[player]), Times.Once);

        private void TheFieldShouldBeWarnedOf_Seconds(int seconds)
        {
            var warning = Broadcast().OfType<SayiPacket>().Single();
            Assert.IsNull(warning.VisualId);
            Assert.AreEqual(SayColorType.Yellow, warning.Type);
            Assert.AreEqual(Game18NConstString.TheBushiKingDefenceRaidStartsSoon, warning.Message);
            Assert.AreEqual(10, warning.ArgumentType);
            Assert.AreEqual(((int)Game18NConstString.InSeconds).ToString(), warning.Game18NArguments[0]?.ToString());
            Assert.AreEqual(seconds.ToString(), warning.Game18NArguments[1]?.ToString());
        }

        private void TheButtonsShouldNotBeOpen()
        {
            Assert.IsFalse(Broadcast().OfType<ToriaOpenPacket>().Any());
            Assert.IsFalse(Broadcast().OfType<TorisOpenPacket>().Any());
            Assert.IsFalse(_map.EnumerateMonsters().Any());
        }

        private void TheButtonsShouldBeOpen()
        {
            Assert.AreEqual((short)1266, Broadcast().OfType<ToriaOpenPacket>().Single().Icon);
            Assert.AreEqual((short)1267, Broadcast().OfType<TorisOpenPacket>().Single().Icon);
        }

        private void TheFieldShouldSeeTheStartClock() =>
            PacketAssert.AreEqual(new EventPacket { Type = EventPacketType.TSTimer, Parameter = -48000, SecondParameter = -48000 },
                Broadcast().OfType<EventPacket>().Single());

        private void AKingOfSide_ShouldStandAt__Facing_(BushiKingSide side, int x, int y, int facing)
        {
            var king = King(side);
            Assert.AreEqual((x, y, KingHp, true), ((int)king.PositionX, (int)king.PositionY, king.Hp, king.IsAlive));
            PacketAssert.AreEqual(new SidedMonsterInPacket
            {
                VNum = BushiKing.King,
                VisualId = king.VisualId,
                PositionX = (short)x,
                PositionY = (short)y,
                Direction = (byte)facing,
                Side = (byte)side,
            }, Broadcast().OfType<SidedMonsterInPacket>().Single(p => p.VisualId == king.VisualId));
        }

        private void _SoldiersOfKind_AndSide_ShouldHaveLeft__(int count, short vNum, BushiKingSide side, int x, int y)
        {
            var arrivals = Broadcast().OfType<SidedMonsterInPacket>().Where(p => p.VNum != BushiKing.King && p.Side == (byte)side).ToList();
            Assert.AreEqual(count, arrivals.Count);
            foreach (var arrival in arrivals)
            {
                Assert.IsTrue(arrival.IsValid);
                Assert.AreEqual((vNum, x, y, 2), (arrival.VNum, (int)arrival.PositionX, (int)arrival.PositionY, (int)arrival.Direction));
                var soldier = _map.GetMonsterById((int)arrival.VisualId).NotNull();
                Assert.IsFalse(soldier.IsMoving);
                Assert.IsFalse(soldier.IsHostile);
            }
        }

        private void _SoldiersShouldBeOnTheField(int count) =>
            Assert.AreEqual(count, _map.EnumerateMonsters().Count(m => m.IsAlive && m.VNum != BushiKing.King));

        private void TheFieldShouldSeeBothKingsAtFullHp()
        {
            PacketAssert.AreEqual(new TrbossPacket { VisualId = King(BushiKingSide.Red).VisualId, Hp = KingHp, MaxHp = KingHp },
                Broadcast().OfType<TrbossPacket>().Last());
            PacketAssert.AreEqual(new TbbossPacket { VisualId = King(BushiKingSide.Blue).VisualId, Hp = KingHp, MaxHp = KingHp },
                Broadcast().OfType<TbbossPacket>().Last());
        }

        private void TheSoldierOfSide_ShouldHaveWalkedTo__AtSpeed_(BushiKingSide side, int x, int y, int speed)
        {
            var soldier = Soldier(side);
            Assert.AreEqual((x, y), ((int)soldier.PositionX, (int)soldier.PositionY));
            PacketAssert.AreEqual(new MovePacket
            {
                VisualType = VisualType.Monster,
                VisualEntityId = soldier.VisualId,
                MapX = (short)x,
                MapY = (short)y,
                Speed = (byte)speed,
            }, Seen().OfType<MovePacket>().Single(p => p.VisualEntityId == soldier.VisualId));
        }

        private void TheKingOfSide_ShouldHave_Hp(BushiKingSide side, int hp) => Assert.AreEqual(hp, King(side).Hp);

        private void TheSoldierOfSide_ShouldHave_Hp(BushiKingSide side, int hp) => Assert.AreEqual(hp, Soldier(side).Hp);

        private void TheBlueSoldierShouldHave_Hp(int hp) => TheSoldierOfSide_ShouldHave_Hp(BushiKingSide.Blue, hp);

        private void TheFieldShouldSeeTheBlueKingStruckFor_Leaving_(int damage, int left)
        {
            var soldier = Soldier(BushiKingSide.Red);
            var king = King(BushiKingSide.Blue);
            PacketAssert.AreEqual(new CtPacket
            {
                VisualType = VisualType.Monster,
                VisualId = soldier.VisualId,
                TargetVisualType = VisualType.Monster,
                TargetId = king.VisualId,
                CastAnimationId = -1,
                CastEffect = -1,
                SkillId = 0,
            }, Broadcast().OfType<CtPacket>().Single());
            PacketAssert.AreEqual(new SuPacket
            {
                VisualType = VisualType.Monster,
                VisualId = soldier.VisualId,
                TargetVisualType = VisualType.Monster,
                TargetId = king.VisualId,
                SkillVnum = 0,
                SkillCooldown = 10,
                AttackAnimation = 11,
                SkillEffect = 0,
                PositionX = 0,
                PositionY = 0,
                TargetIsAlive = left > 0,
                HpPercentage = (byte)((long)left * 100 / KingHp),
                Damage = (uint)damage,
                HitMode = SuPacketHitMode.SuccessAttack,
                SkillTypeMinusOne = 0,
                TargetCurrentHp = left,
                TargetMaxHp = KingHp,
            }, Broadcast().OfType<SuPacket>().Single());
        }

        private void TheSoldierOfSide_ShouldHaveFallen(BushiKingSide side)
        {
            var soldier = Soldier(side);
            Assert.IsFalse(soldier.IsAlive);
            PacketAssert.AreEqual(new DiePacket
            {
                VisualType = VisualType.Monster,
                VisualId = soldier.VisualId,
                TargetVisualType = VisualType.Monster,
                TargetId = soldier.VisualId,
            }, Broadcast().OfType<DiePacket>().Single());
        }

        private void TheBlueSoldierShouldHaveFallen() => TheSoldierOfSide_ShouldHaveFallen(BushiKingSide.Blue);

        private void TheFieldShouldSeeTheStrikeFor_Leaving_Percent(int damage, int percent) =>
            PacketAssert.AreEqual(new SuPacket
            {
                VisualType = VisualType.Player,
                VisualId = Red.Character.CharacterId,
                TargetVisualType = VisualType.Monster,
                TargetId = Soldier(BushiKingSide.Blue).VisualId,
                SkillVnum = null,
                SkillCooldown = 0,
                AttackAnimation = null,
                SkillEffect = 201,
                PositionX = -1,
                PositionY = -1,
                TargetIsAlive = true,
                HpPercentage = (byte)percent,
                Damage = (uint)damage,
                HitMode = SuPacketHitMode.SuccessAttack,
                SkillTypeMinusOne = 0,
            }, Broadcast().OfType<SuPacket>().Last());

        private void TheFieldShouldSeeTheRedPlayerSwing() =>
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.CharacterAnimation,
                Argument = (uint)VisualType.Player,
                EntityId = Red.Character.CharacterId,
                Value = 11,
                SecondValue = 0,
            }, Broadcast().OfType<GuriPacket>().Single());

        private void TheRedPlayerShouldHave_ActionPoints(int points) =>
            Assert.AreEqual(points, Red.Character.BushiKing.NotNull().ActionPoints);

        private void TheRedPlayerShouldHaveBeenShown_Points(int points)
        {
            var line = Red.LastPackets.OfType<SayiPacket>().Single(p => p.Message == Game18NConstString.ActionPoints);
            Assert.AreEqual((SayColorType.Yellow, (long?)Red.Character.CharacterId, (byte)4), (line.Type, line.VisualId, line.ArgumentType));
            Assert.AreEqual(points.ToString(), line.Game18NArguments[0]?.ToString());
        }

        private void TheRedPlayerShouldNotHaveBeenShownTheirPoints() =>
            Assert.IsFalse(Red.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.ActionPoints));

        private void TheRedPlayersAttackButtonShouldHaveShut_TimesAndOpened_(int shut, int opened)
        {
            Assert.AreEqual(shut, Red.LastPackets.OfType<ToriaClosePacket>().Count());
            Assert.AreEqual(opened, Red.LastPackets.OfType<ToriaOpenPacket>().Count());
        }

        private void TheRedPlayerShouldBeToldTheSoldierIsFurtherThan_(int cells)
        {
            var line = Red.LastPackets.OfType<MsgiPacket>().Single(p => p.Message == Game18NConstString.ToFarAway);
            Assert.AreEqual((MessageType.Center, (byte)4), (line.Type, line.ArgumentType));
            Assert.AreEqual(cells.ToString(), line.Game18NArguments[0]?.ToString());
        }

        private void TheRedPlayerShouldHaveReceived_Of_ToldBy_(int amount, short item, Game18NConstString line) =>
            ShouldHaveReceived(Red, amount, item, line);

        private void TheBluePlayerShouldHaveReceived_Of_ToldBy_(int amount, short item, Game18NConstString line) =>
            ShouldHaveReceived(Blue, amount, item, line);

        private void ShouldHaveReceived(ClientSession session, int amount, short item, Game18NConstString line)
        {
            var id = session.Character.CharacterId;
            _delivery.Verify(d => d.GiveAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == id),
                It.Is<IItemInstance>(i => i.ItemVNum == item && i.Amount == amount),
                It.Is<IPacket>(p => p is SayiPacket && ((SayiPacket)p).Message == line && ((SayiPacket)p).Type == SayColorType.Yellow
                    && ((SayiPacket)p).ArgumentType == 2 && ((SayiPacket)p).VisualId == id)), Times.Once);
        }

        private void TheBluePlayerShouldNotHaveReceivedItem_(short item)
        {
            var id = Blue.Character.CharacterId;
            _delivery.Verify(d => d.GiveAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == id),
                It.Is<IItemInstance>(i => i.ItemVNum == item), It.IsAny<IPacket>()), Times.Never);
        }

        private void TheOtherRedPlayerShouldHaveReceivedNothing()
        {
            var id = OtherRed.Character.CharacterId;
            _delivery.Verify(d => d.GiveAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == id),
                It.IsAny<IItemInstance>(), It.IsAny<IPacket>()), Times.Never);
        }

        private Task TheRedPlayerIsLeavingAsync() => Red.Departure.StartAsync(TimeSpan.FromSeconds(5));

        private void TheRedPlayerShouldHaveReceivedNothing()
        {
            var id = Red.Character.CharacterId;
            _delivery.Verify(d => d.GiveAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == id),
                It.IsAny<IItemInstance>(), It.IsAny<IPacket>()), Times.Never);
        }

        private void NobodyShouldHaveBeenPaid() =>
            _delivery.Verify(d => d.GiveAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<IItemInstance>(),
                It.IsAny<IPacket>()), Times.Never);

        private void Item_ShouldLieAt__(short item, int x, int y) =>
            _items.Verify(i => i.PlaceAsync(_map, new Spot((short)x, (short)y), item), Times.Once);

        private void NothingShouldLieOnTheField() =>
            _items.Verify(i => i.PlaceAsync(It.IsAny<MapInstance>(), It.IsAny<Spot>(), It.IsAny<short>()), Times.Never);

        private void TheBluePlayerShouldHaveTaken_HitsOfTheSkill(int hits)
        {
            var player = Blue.Character;
            Assert.IsTrue(player.MaxHp >= 100);
            Assert.AreEqual(player.MaxHp - hits * (player.MaxHp * BushiKing.SkillDamagePercent / 100), player.Hp);
        }

        private async Task TheBluePlayerIsBeatenAsync()
        {
            await TheRaidBeginsAsync();
            await TheKingsAppearAsync();
            TheRedAndBluePlayersStand_CellsApart(6);
            TheBluePlayerHas_Hp(5);
            _beaten = Blue;
            await TheRedPlayerUsesTheSkillOnTheBluePlayerAsync();
        }

        private Task _SecondsOfTheRaidPassAsync(int seconds)
        {
            World.Clock.AdvanceSeconds(seconds);
            return Run.Host.HudTickAsync(Run);
        }

        private void TheBluePlayerHas_ActionPoints(int points) =>
            Blue.Character.BushiKing = Blue.Character.BushiKing.NotNull() with { ActionPoints = points };

        private Task TheBluePlayerIsSentBackAsync() => Run.Host.ReturnAsync(_beaten);

        private void TheBluePlayerShouldBeHeldInPlace()
        {
            Assert.IsTrue(Blue.Character is { IsAlive: true, NoMove: true, NoAttack: true });
            Assert.AreEqual(Blue.Character.MaxHp, Blue.Character.Hp);
        }

        private void TheFieldShouldSeeTheBluePlayerHeld() =>
            Assert.IsTrue(Broadcast().OfType<EffectPacket>().Any(p => p.Id == 35 && p.VisualEntityId == Blue.Character.CharacterId));

        private void TheBluePlayerShouldBeDown()
        {
            Assert.IsFalse(Blue.Character.IsAlive);
            Assert.AreEqual(0, Blue.Character.Hp);
            Assert.IsTrue(Broadcast().OfType<DiePacket>().Any(p => p.VisualId == Blue.Character.CharacterId));
        }

        private void TheBluePlayerShouldBeToldTheyAreDefeated()
        {
            Assert.IsTrue(Blue.LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.ReviveInTenSeconds));
            Assert.IsTrue(Blue.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.YouHaveBeenDefeated));
        }

        private void TheBluePlayerShouldStandAtTheirEnd()
        {
            TheBluePlayerShouldBeFree();
            Assert.AreEqual(Blue.Character.MaxHp, Blue.Character.Hp);
            var spot = Blue.Character.BushiKing.NotNull().Side == BushiKingSide.Red ? BushiKing.RedArrival : BushiKing.BlueArrival;
            Assert.AreEqual((spot.X, spot.Y), (Blue.Character.PositionX, Blue.Character.PositionY));
        }

        private void TheBluePlayerShouldBeToldTheyHave_Points(int points) =>
            Assert.AreEqual(points, Blue.LastPackets.OfType<SayiPacket>().Last(p => p.Message == Game18NConstString.ActionPoints).Game18NArguments[0]);

        private void TheBluePlayerShouldBeFree() =>
            Assert.IsTrue(_beaten.Character is { IsAlive: true, NoMove: false, NoAttack: false });

        private void TheOtherRedPlayerShouldHaveAllTheirHp() => Assert.AreEqual(OtherRed.Character.MaxHp, OtherRed.Character.Hp);

        private void TheFieldShouldSeeTheSkillOnTheBluePlayer() =>
            PacketAssert.AreEqual(new SuPacket
            {
                VisualType = VisualType.Player,
                VisualId = Red.Character.CharacterId,
                TargetVisualType = VisualType.Player,
                TargetId = Blue.Character.CharacterId,
                SkillVnum = null,
                SkillCooldown = 0,
                AttackAnimation = null,
                SkillEffect = 595,
                PositionX = -1,
                PositionY = -1,
                TargetIsAlive = true,
                HpPercentage = BarPercentages.StruckHp(Blue.Character.Hp, Blue.Character.MaxHp, true),
                Damage = 0,
                HitMode = SuPacketHitMode.SuccessAttack,
                SkillTypeMinusOne = 0,
            }, Broadcast().OfType<SuPacket>().Single());

        private void TheBluePlayerShouldCarryTheSkillCard() => ShouldCarry(Blue, BushiKing.SkillCard);

        private void TheFieldShouldBeTold_(Game18NConstString message) =>
            Assert.AreEqual(message, Broadcast().OfType<MsgiPacket>().Single(p => p.Type == MessageType.Default).Message);

        private void EveryMonsterShouldBeGone()
        {
            // The soldier whose blow ended the raid falls instead of vanishing.
            var fallen = Broadcast().OfType<DiePacket>().Select(p => p.VisualId).ToHashSet();
            var gone = Broadcast().OfType<OutPacket>().Select(p => p.VisualId).ToHashSet();
            foreach (var monster in _map.EnumerateMonsters())
            {
                Assert.IsFalse(monster.IsAlive);
                Assert.IsTrue(gone.Contains(monster.VisualId) || fallen.Contains(monster.VisualId));
            }

            Assert.IsTrue(gone.Contains(King(BushiKingSide.Red).VisualId) && gone.Contains(King(BushiKingSide.Blue).VisualId));
        }

        private void TheFieldShouldSeeTheBlueKingAtZero() =>
            PacketAssert.AreEqual(new TbbossPacket { VisualId = King(BushiKingSide.Blue).VisualId, Hp = 0, MaxHp = KingHp },
                Broadcast().OfType<TbbossPacket>().Last());

        private void EveryPlayerShouldBeToldTheyDidTooLittle()
        {
            foreach (var player in _players)
            {
                var line = player.LastPackets.OfType<SayiPacket>().Single(p => p.Message == Game18NConstString.NotEnoughActionPoints);
                Assert.AreEqual((SayColorType.Yellow, (long?)player.Character.CharacterId), (line.Type, line.VisualId));
            }
        }

        private void TheRedPlayerShouldNotBeToldTheyDidTooLittle()
        {
            Assert.IsFalse(Red.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.NotEnoughActionPoints));
            Assert.IsTrue(OtherRed.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.NotEnoughActionPoints));
        }

        private void TheRaidShouldBeOver() => Assert.AreEqual(EndStateType.Success, Run.EndState);

        private void TheFieldShouldHaveBeenToldTheTimeIsUp_Times(int times)
        {
            var lines = Broadcast().OfType<SayiPacket>().Where(p => p.Message == Game18NConstString.Timesup).ToList();
            Assert.AreEqual(times, lines.Count);
            Assert.IsTrue(lines.All(line => line is { VisualId: null, Type: SayColorType.Yellow }));
        }

        private void Player_ShouldSeeTheRaidWindowsClear(int player) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<EventPacket>().Any(p => p.Type == EventPacketType.ClearTimeSpaceUI));

        private void Player_ShouldSeeBothButtonsShut(int player)
        {
            Assert.IsTrue(_players[player].LastPackets.OfType<ToriaClosePacket>().Any());
            Assert.IsTrue(_players[player].LastPackets.OfType<TorisClosePacket>().Any());
        }

        private void Player_ShouldHaveBeenSentHome(int player)
        {
            var session = _players[player];
            var (map, x, y) = (session.Character.MapId, session.Character.MapX, session.Character.MapY);
            _mapChange.Verify(m => m.ChangeMapAsync(session, map, x, y), Times.Once);
        }

        private IEnumerable<IPacket> Broadcast() =>
            _room.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        // What the field was sent since the last seconds began to pass.
        private IEnumerable<IPacket> Seen() => Broadcast().Skip(_seen);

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
