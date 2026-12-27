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
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.DodgeMeteorService;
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
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using DodgeMeteor = NosCore.GameObject.Services.DodgeMeteorService.DodgeMeteorService;

namespace NosCore.GameObject.Tests.Services.DodgeMeteorService
{
    [TestClass]
    public class DodgeMeteorRunTests
    {
        private const int MeteorHp = 1800024;
        private const int Far = 50;
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(35);

        private TestWorld World;
        private DodgeMeteor _service;
        private Mock<IMapChangeService> _mapChange;
        private Mock<ITransformationService> _transformation;
        private Mock<IBuffService> _buffs;
        private Mock<IItemThrowService> _items;
        private Mock<IItemDeliveryService> _delivery;
        private readonly Mock<ISessionGroup> _room = new();
        private MapInstance _map;
        private ClientSession[] _players;
        private ScriptedInstanceRun? _run;
        private int _fallsAt = 5;
        private int _draws;
        private int _castsAfter = 700;
        private (int First, int Count)? _only;
        private int _armed;
        private int _seen;

        private sealed class OneRoom : InstanceScript
        {
            private readonly int _room;

            public OneRoom()
            {
                Definition = InstanceDefinitionBuilder.Named(0, DodgeMeteor.Script, DodgeMeteor.Script)
                    .WithRoom(TestWorld.TestMapId, out _room)
                    .Build();
            }

            public override void OnFirstEnter(IInstanceRun run) => run.ShowCountdown(_room, Wait);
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
            cards.Setup(c => c.GetCard(DodgeMeteor.ArrivalCard)).Returns(new CardDto { CardId = DodgeMeteor.ArrivalCard });
            cards.Setup(c => c.GetCardBCards(DodgeMeteor.ArrivalCard)).Returns([]);
            var monsters = World.Freeze<Mock<INpcMonsterCatalog>>();
            monsters.Setup(m => m.GetNpcMonster(It.IsAny<int>())).Returns((int vNum) => new NpcMonsterDto
            {
                NpcMonsterVNum = (short)vNum,
                MaxHp = MeteorHp,
                CanWalk = true,
                IsHostile = true,
            });
            // Every meteor and every coin lands on the same cell of the test map, which the test picks.
            World.Random.Setup(r => r.Next(0, It.IsAny<int>())).Returns(() =>
            {
                // A cell is two draws; outside the meteors the test singled out, everything lands in the far corner.
                var meteor = _draws++ / 2;
                return _only is var (first, count) && (meteor < first || meteor >= first + count) ? 0 : _fallsAt;
            });
            World.Random.Setup(r => r.Next(DodgeMeteor.CastAfterAtLeast, DodgeMeteor.CastAfterAtMost + 1)).Returns(() => _castsAfter);
            _transformation.Setup(t => t.ChangeMonsterFormAsync(It.IsAny<ClientSession>(), It.IsAny<int>()))
                .Callback((ClientSession session, int look) => session.Character.TakeMonsterForm(look))
                .Returns(Task.CompletedTask);
            _transformation.Setup(t => t.RemoveMonsterFormAsync(It.IsAny<ClientSession>()))
                .Callback((ClientSession session) => session.Character.LeaveMonsterForm())
                .Returns(Task.CompletedTask);
            var scripts = World.Freeze<Mock<IScriptedInstanceService>>();
            var script = new OneRoom();
            scripts.Setup(s => s.LoadScriptAsync(DodgeMeteor.Script)).ReturnsAsync(script);
            scripts.Setup(s => s.InstantiateAsync(script, MapInstanceType.DodgeMeteorInstance, It.IsAny<IInstanceRunHost>()))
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
            _service = World.Create<DodgeMeteor>();

            _players = [await PlayerAtAsync(Far, Far), await PlayerAtAsync(Far, Far), await PlayerAtAsync(Far, Far)];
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
        public async Task TheRaidStartsForTheOthersWhenOneCannotBeTakenIn()
        {
            await new Spec("When one player cannot be taken in, the raid still starts for the others")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(EveryPlayerSignsUpAsync)
                .And(Player_CannotBeTakenIn, 0)
                .WhenAsync(TheSignUpClosesOnARaidAsync)
                .Then(TheRaidShouldHaveStarted)
                .And(Player_ShouldSeeTheWaitWindow_, 1, BsInfoMode.Close)
                .And(Player_ShouldBeInTheRaid, 1)
                .And(Player_ShouldBeInTheRaid, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoFallsBeforeTheirTurnStaysOutAndStopsWaiting()
        {
            await new Spec("A player who falls after the sign-up closed but before their turn to be moved stays out, and their wait closes")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(EveryPlayerSignsUpAsync)
                .And(Player_FallsAsAnotherIsTakenIn, 2)
                .WhenAsync(TheSignUpClosesOnARaidAsync)
                .Then(Player_ShouldNotBeInTheRaid, 2)
                .And(Player_ShouldSeeTheWaitWindow_, 2, BsInfoMode.Close)
                .And(Player_ShouldBeToldInYellow_, 2, Game18NConstString.CannotEnterNow)
                .And(Player_ShouldBeInTheRaid, 1)
                .ExecuteAsync();
        }

        private void Player_FallsAsAnotherIsTakenIn(int player) =>
            _mapChange.Setup(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()))
                .Callback(() => _players[player].Character.IsAlive = false)
                .Returns(Task.CompletedTask);

        private void Player_CannotBeTakenIn(int player) =>
            _transformation.Setup(t => t.ChangeMonsterFormAsync(_players[player], It.IsAny<int>())).ThrowsAsync(new TimeoutException());

        private void TheRaidShouldHaveStarted() => Assert.IsTrue(Run.IsUnderWay);

        [TestMethod]
        public async Task WithdrawingKeepsThePlayerOut()
        {
            await new Spec("A player who withdraws sees the wait window close, is told so and is not taken to the room")
                .GivenAsync(TheSignUpOpensAsync)
                .AndAsync(EveryPlayerSignsUpAsync)
                .WhenAsync(Player_WithdrawsAsync, 0)
                .AndAsync(TheSignUpClosesOnARaidAsync)
                .Then(Player_ShouldSeeTheWaitWindow_, 0, BsInfoMode.Close)
                .And(Player_ShouldBeTold_, 0, Game18NConstString.RegistrationForTheDodgeMeteorWasWithdrawn)
                .And(Player_ShouldNotBeInTheRaid, 0)
                .And(Player_ShouldBeInTheRaid, 1)
                .And(Player_ShouldBeInTheRaid, 2)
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
                .And(Player_ShouldBeToldTheEventIsOn, 0)
                .And(Player_ShouldSeeTheWaitWindow_, 0, BsInfoMode.Close)
                .And(Player_ShouldNotBeInTheRaid, 0)
                .And(NobodyShouldHaveBeenMoved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePlayersAreGivenTheRaidsLookAndMovedIntoTheRoom()
        {
            await new Spec("The players who signed up are all given the raid's look, moved into the room and given the arrival card")
                .WhenAsync(TheRaidBeginsAsync)
                .Then(EveryPlayerShouldWearTheRaidsLook)
                .And(EveryPlayerShouldHaveBeenMovedIntoTheRoom)
                .And(NoPlayerShouldCarryTheArrivalCard)
                .And(Player_ShouldSeeTheWaitWindow_, 0, BsInfoMode.Close)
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
            await new Spec("Thirty seconds before the first meteors the room is told so, and nothing falls yet")
                .GivenAsync(TheRaidBeginsAsync)
                .WhenAsync(TheWaitRunsDownTo_SecondsAsync, 30)
                .Then(TheRoomShouldBeWarnedOf_Seconds, 30)
                .And(_MeteorsShouldHaveAppeared, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryPlayersLookIsShownAgainWhenTheWaitIsOver()
        {
            await new Spec("Once the wait is over the room is sent every player's look again, and nothing falls for another second")
                .GivenAsync(TheRaidBeginsAsync)
                .WhenAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 1)
                .Then(TheRoomShouldHaveSeenEveryPlayersLook)
                .And(_MeteorsShouldHaveAppeared, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFirstWaveFallsTwoSecondsIn()
        {
            await new Spec("Two seconds into the round twelve meteors and four heavy ones appear, neither hostile nor moving")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .WhenAsync(_SecondsPassAsync, 2)
                .Then(_MeteorsOfKind_ShouldHaveAppearedAt__, 12, (short)2116, 5, 5)
                .And(_MeteorsOfKind_ShouldHaveAppearedAt__, 4, (short)2117, 5, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWaveFallsEveryTwoSeconds()
        {
            await new Spec("Nothing more appears a second after a wave, and the next wave appears a second after that")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 3)
                .Then(_MeteorsShouldHaveAppeared, 16)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(_MeteorsShouldHaveAppeared, 32)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMeteorCastsAtAPlayerSoonAfterItAppears()
        {
            await new Spec("Within a second and a half of a wave each of its meteors casts its skill at one of the players, the players in turn")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 2)
                .Then(_CastsShouldHaveBeenSeen, 0)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(_CastsOfSkill_WithEffect_ShouldHaveBeenSeen, 12, (short)1264, (short)4430)
                .And(_CastsOfSkill_WithEffect_ShouldHaveBeenSeen, 4, (short)1265, (short)4286)
                .And(TheCastsShouldHaveGoneToThePlayersInTurn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHeavyMeteorBurstsShortlyAfterItsCast()
        {
            await new Spec("1.3 seconds after its cast a heavy meteor bursts on itself and is gone, while the others still wait")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 3)
                .Then(_MeteorsShouldHaveBurst, 0)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(_MeteorsOfKind_ShouldHaveBurstWithSkill_Effect_Wait_, 4, (short)2117, (short)1265, (short)4287, (short)15)
                .And(_MeteorsShouldHaveBurst, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMeteorBurstsLongerAfterItsCast()
        {
            await new Spec("2.85 seconds after its cast a meteor bursts on itself and is gone")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 5)
                .Then(_MeteorsShouldHaveBurst, 4)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(_MeteorsOfKind_ShouldHaveBurstWithSkill_Effect_Wait_, 12, (short)2116, (short)1264, (short)4021, (short)20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidClosedWithItsPlayersOutStopsWatchingItsMeteors()
        {
            await new Spec("A raid closed because its last player has gone home no longer looks at its meteors ten times a second")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 2)
                .WhenAsync(TheRaidIsClosedAsync)
                .ThenAsync(TheMeteorsShouldNoLongerBeWatchedAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(300, 1600)]
        [DataRow(1600, 2900)]
        public async Task TheCastAndTheBurstDoNotWaitForTheRunsTick(int casts, int bursts)
        {
            await new Spec("A meteor casts at the moment drawn for it and a heavy one bursts 1.3 seconds later, between two ticks of the run")
                .Given(EveryMeteorCasts_MillisecondsAfterItAppears, casts)
                .AndAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 2)
                .WhenAsync(_MillisecondsPassWithoutATickAsync, casts - 100)
                .Then(_CastsShouldHaveBeenSeen, 0)
                .WhenAsync(_MillisecondsPassWithoutATickAsync, 100)
                .Then(_CastsShouldHaveBeenSeen, 16)
                .WhenAsync(_MillisecondsPassWithoutATickAsync, bursts - casts - 100)
                .Then(_MeteorsShouldHaveBurst, 0)
                .WhenAsync(_MillisecondsPassWithoutATickAsync, 100)
                .Then(_MeteorsShouldHaveBurst, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(9, 6, 1264, 9050)]
        [DataRow(9, 6, 1265, 14480)]
        public async Task APlayerNearABurstLosesPartOfTheirFullHp(int x, int y, int skill, int damage)
        {
            await new Spec("A player four cells along and one across from a burst loses 50 HP for each full hundred of their HP to a meteor and 80 to a heavy one")
                .GivenAsync(AWaveHasAppearedWithOneMeteorOfSkill_At_Async, (short)skill, 5)
                .And(Player_Has_OfTheirHpAndStandsAt__, 0, 18180, x, y)
                .WhenAsync(TheMeteorsOfSkill_BurstAsync, (short)skill)
                .Then(Player_ShouldHave_Hp, 0, 18180 - damage)
                .And(TheRoomShouldSeeTheFirstBurstOfSkill_Take_FromPlayer_Leaving_, (short)skill, damage, 0, 18180 - damage)
                .And(Player_ShouldBeInTheRaid, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerFurtherThanFourCellsFromABurstIsSpared()
        {
            await new Spec("A player four cells along and three across from a burst, five cells off, loses nothing")
                .GivenAsync(AWaveHasAppearedAt_Async, 5)
                .And(Player_Has_OfTheirHpAndStandsAt__, 0, 18180, 9, 8)
                .WhenAsync(_SecondsPassAsync, 4)
                .Then(Player_ShouldHave_Hp, 0, 18180)
                .And(NoPlayerShouldHaveBeenStruck)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWithNoHpLeftIsOut()
        {
            await new Spec("The burst that takes a player's last HP shows them down, and they lie there in their own look")
                .GivenAsync(AWaveHasAppearedAt_Async, 5)
                .And(Player_Has_OfTheirHpAndStandsAt__, 0, 9000, 5, 6)
                .WhenAsync(TheMeteorsOfSkill_BurstAsync, (short)1265)
                .Then(Player_ShouldBeDown, 0)
                .And(TheRoomShouldSeeTheFirstBurstOfSkill_Take_FromPlayer_Leaving_, (short)1265, 14480, 0, 0)
                .And(TheRoomShouldSeePlayer_InTheirOwnLook, 0)
                .And(Player_ShouldHaveBeenStruck_Times, 0, 1)
                .And(Player_ShouldNotHaveBeenSentHome, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMeteorsStillFallingAreForgottenOnceTheRoomIsClosed()
        {
            await new Spec("Meteors still on their way down when the last player has left never burst")
                .GivenAsync(AWaveHasAppearedAt_Async, 5)
                .And(Player_Has_OfTheirHpAndStandsAt__, 0, 9000, 5, 6)
                .AndAsync(TheRoomIsClosedAsync)
                .WhenAsync(TheMeteorsOfSkill_BurstAsync, (short)1265)
                .Then(Player_ShouldHaveBeenStruck_Times, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoIsOutIsMovedBackThreeSecondsLater()
        {
            await new Spec("Three seconds after their last HP a player is told the raid was not completed, receives ten of item 5947 and is back on their map")
                .GivenAsync(AWaveHasAppearedAt_Async, 5)
                .And(Player_Has_OfTheirHpAndStandsAt__, 0, 9000, 5, 6)
                .AndAsync(TheMeteorsOfSkill_BurstAsync, (short)1265)
                .And(TheNextMeteorsFallAt_, 0)
                .AndAsync(_SecondsPassAsync, 2)
                .Then(Player_ShouldNotHaveBeenSentHome, 0)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(Player_ShouldBeToldInYellow_, 0, Game18NConstString.TheDodgeMeteorRaidNotComplete)
                .And(Player_ShouldHaveReceivedTheReward_Times, 0, 1)
                .And(Player_ShouldBeStandingWithAllTheirHp, 0)
                .And(Player_ShouldSeeTheRaidWindowsClear, 0)
                .And(Player_ShouldHaveBeenSentHome, 0)
                .And(Player_ShouldNotBeInTheRaid, 0)
                .And(Player_ShouldBeInTheRaid, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallToAnythingElsePutsThePlayerOutToo()
        {
            await new Spec("A player whose last HP goes to something other than a meteor is out the same way")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .WhenAsync(Player_FallsAsync, 1)
                .Then(Player_ShouldBeDown, 1)
                .And(TheRoomShouldSeePlayer_InTheirOwnLook, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRoundIsCalledOverAfterAMinute()
        {
            await new Spec("A minute into the round, after twenty-nine waves, the room is told the meteors come again ten seconds later and none falls meanwhile")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 59)
                .Then(TheRoomShouldHaveBeenToldTheMeteorsComeAgain_Times, 0)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheRoomShouldHaveBeenToldTheMeteorsComeAgain_Times, 1)
                .And(_MeteorsShouldHaveAppeared, 29 * 16)
                .WhenAsync(_SecondsPassAsync, 11)
                .Then(_MeteorsShouldHaveAppeared, 29 * 16)
                .And(TheRoomShouldHaveBeenToldTheMeteorsComeAgain_Times, 1)
                .And(NoCoinShouldHaveBeenThrown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSecondRoundsWavesAreBigger()
        {
            await new Spec("Two seconds into the second round sixteen meteors and six heavy ones appear")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 71)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(_MeteorsOfKind_ShouldHaveAppearedAt__, 16, (short)2116, 5, 5)
                .And(_MeteorsOfKind_ShouldHaveAppearedAt__, 6, (short)2117, 5, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CoinsAreThrownASecondAfterTheSecondRound()
        {
            await new Spec("A second after the second round is called over fifteen of item 5947 are thrown on the floor, once")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 130)
                .Then(NoCoinShouldHaveBeenThrown)
                .WhenAsync(_SecondsPassAsync, 1)
                .AndAsync(_SecondsPassAsync, 5)
                .Then(_CoinsShouldHaveBeenThrownAt__, 15, 5, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, 12, 4, 0)]
        [DataRow(1, 16, 6, 15)]
        [DataRow(2, 20, 8, 20)]
        [DataRow(3, 24, 10, 25)]
        public void EachRoundHasTheWavesAndTheCoinsOfThePacketTrace(int round, int meteors, int heavy, int coins)
        {
            Assert.AreEqual(meteors, DodgeMeteor.MeteorsInAWave(round));
            Assert.AreEqual(heavy, DodgeMeteor.HeavyMeteorsInAWave(round));
            Assert.AreEqual(coins, DodgeMeteor.CoinsAfterRound(round));
        }

        [TestMethod]
        public async Task ThoseStillStandingAfterTheLastRoundHaveCompletedTheRaid()
        {
            await new Spec("Once the last meteor of the fourth round has burst the raid is over: those standing are told they completed it and receive ten of item 5947")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 3 * 70 + 61)
                .Then(TheRaidShouldStillBeOn)
                .WhenAsync(_SecondsPassAsync, 1)
                .AndAsync(TheEndReachesThePlayersAsync)
                .Then(TheRaidShouldBeOver)
                .And(Player_ShouldBeToldInYellow_, 0, Game18NConstString.TheDodgeMeteorRaidSuccessfullyCompleted)
                .And(Player_ShouldHaveReceivedTheReward_Times, 0, 1)
                .And(TheRoomShouldHaveBeenToldTheMeteorsComeAgain_Times, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoCompletedTheRaidGoesHomeWithoutBeingPaidTwice()
        {
            await new Spec("A player who completed the raid is sent back to their map in their own look, paid once and not told it failed")
                .GivenAsync(TheRaidBeginsAsync)
                .AndAsync(TheFirstRoundBeginsAsync)
                .AndAsync(_SecondsPassAsync, 3 * 70 + 62)
                .AndAsync(TheEndReachesThePlayersAsync)
                .WhenAsync(Player_IsSentBackAsync, 0)
                .Then(Player_ShouldHaveReceivedTheReward_Times, 0, 1)
                .And(Player_ShouldNotBeToldInYellow_, 0, Game18NConstString.TheDodgeMeteorRaidNotComplete)
                .And(Player_ShouldHaveLeftTheRaidsLook, 0)
                .And(Player_ShouldHaveBeenSentHome, 0)
                .And(Player_ShouldNotBeInTheRaid, 0)
                .ExecuteAsync();
        }

        private ScriptedInstanceRun Run => _run.NotNull();

        private async Task Player_LogsBackInAsync(int player) =>
            _players[player] = At(await World.LogBackInAsync(_players[player]), Far, Far);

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
            await UntilAsync(() => _players.All(p => p.LastPackets.OfType<DodgeMeteorQuestionPacket>().Any()));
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
            World.Clock.AdvanceSeconds((int)DodgeMeteor.SignUpTime.TotalSeconds + 1);
        }

        private async Task TheSignUpClosesOnARaidAsync()
        {
            await TheSignUpClosesAsync();
            await UntilAsync(() => _run is { IsUnderWay: true });
            _map.MapInstanceType = MapInstanceType.DodgeMeteorInstance;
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

        private void Player_IsTransformed(int player) => _players[player].Character.Transform();

        private async Task TheWaitRunsDownTo_SecondsAsync(int left)
        {
            World.Clock.AdvanceSeconds((int)Wait.TotalSeconds - left);
            await RunTicksAsync();
        }

        // Through the run's queue, as the world does it: the meteors are looked at there between the ticks.
        private Task RunTicksAsync() => Run.RunHostAsync(() => Run.Host.TickAsync(Run));

        private void EveryMeteorCasts_MillisecondsAfterItAppears(int milliseconds) => _castsAfter = milliseconds;

        // Nothing here ticks the run: only the raid's own look at its meteors runs.
        private async Task _MillisecondsPassWithoutATickAsync(int milliseconds)
        {
            _seen = Broadcast().Count();
            for (var passed = 0; passed < milliseconds; passed += 100)
            {
                var armed = World.Clock.ArmedTimers;
                World.Clock.AdvanceMilliseconds(100);
                await World.Clock.WhenArmedAsync(armed - 1);
                await Run.RunHostAsync(() => Task.CompletedTask);
            }
        }

        private Task TheRaidIsClosedAsync() => Run.Host.ClosedAsync(Run);

        private async Task TheMeteorsShouldNoLongerBeWatchedAsync()
        {
            var watching = World.Clock.ArmedTimers;
            World.Clock.AdvanceMilliseconds(100);
            var watchedAgain = World.Clock.WhenArmedAsync(watching - 1);
            Assert.AreNotSame(watchedAgain, await Task.WhenAny(watchedAgain, Task.Delay(TimeSpan.FromMilliseconds(500))));
        }

        private Task TheFirstRoundBeginsAsync() => TheWaitRunsDownTo_SecondsAsync(0);

        // Each second the run looks at the raid, then at who is due to leave.
        private async Task _SecondsPassAsync(int seconds)
        {
            _seen = Broadcast().Count();
            for (var i = 0; i < seconds; i++)
            {
                World.Clock.AdvanceSeconds(1);
                await RunTicksAsync();
                await Run.Host.HudTickAsync(Run);
            }
        }

        private void TheNextMeteorsFallAt_(int cell) => _fallsAt = cell;

        // The first wave lands on one cell; the waves after it land out of everyone's way.
        private async Task AWaveHasAppearedAt_Async(int cell)
        {
            await TheRaidBeginsAsync();
            await TheFirstRoundBeginsAsync();
            _fallsAt = cell;
            await _SecondsPassAsync(2);
            _fallsAt = 0;
        }

        // The wave of twelve meteors and four heavy ones is drawn in that order; one of them lands on the cell.
        private async Task AWaveHasAppearedWithOneMeteorOfSkill_At_Async(short skill, int cell)
        {
            await TheRaidBeginsAsync();
            await TheFirstRoundBeginsAsync();
            _draws = 0;
            _only = (skill == DodgeMeteor.Meteor.Skill ? 0 : DodgeMeteor.MeteorsInAWave(0), 1);
            _fallsAt = cell;
            await _SecondsPassAsync(2);
            _only = (0, 0);
        }

        private void Player_Has_OfTheirHpAndStandsAt__(int player, int hp, int x, int y)
        {
            var character = _players[player].Character;
            character.Update((ref HealthComponent health) =>
            {
                health.MaxHp = 18180;
                health.Hp = hp;
            });
            character.PositionX = (short)x;
            character.PositionY = (short)y;
        }

        // Cast 0.7 s after the wave, the heavy meteors have burst two seconds after it, the others four.
        private Task TheMeteorsOfSkill_BurstAsync(short skill) => _SecondsPassAsync(skill == DodgeMeteor.HeavyMeteor.Skill ? 2 : 4);

        private async Task Player_FallsAsync(int player)
        {
            await _service.PlayerDownAsync(_players[player].Character);
            await UntilAsync(() => _players[player].Character.DodgeMeteor is { LeavesAt: not null });
        }

        private async Task TheEndReachesThePlayersAsync()
        {
            await Run.TickAsync();
            await UntilAsync(() => _players.All(p => p.Character.DodgeMeteor is { Rewarded: true }));
        }

        private Task TheRoomIsClosedAsync() => Run.Host.ClosedAsync(Run);

        private Task Player_IsSentBackAsync(int player) => Run.Host.ReturnAsync(_players[player]);

        private void EveryPlayerShouldBeAskedToJoin()
        {
            foreach (var player in _players)
            {
                Assert.IsTrue(player.LastPackets.OfType<MsgiPacket>().Any(p => p is
                {
                    Type: MessageType.EventRegistration, Message: Game18NConstString.CanNowRegisterForTheDodgeMeteorRaid,
                }));
                var question = player.LastPackets.OfType<DodgeMeteorQuestionPacket>().Single();
                Assert.IsTrue(question.IsValid);
                Assert.IsInstanceOfType<DodgeMeteorJoinPacket>(question.YesPacket);
                Assert.AreEqual(Game18NConstString.WantToJoinTheDodgeMeteorRaid, question.Question);
            }
        }

        private void Player_ShouldSeeTheWaitWindow_(int player, BsInfoMode mode)
        {
            var window = _players[player].LastPackets.OfType<BSInfoPacket>().Last();
            Assert.AreEqual(mode, window.Mode);
            Assert.AreEqual(BscPacketType.DodgeMeteor, window.Title);
            Assert.AreEqual(mode == BsInfoMode.Open ? (short)DodgeMeteor.SignUpTime.TotalSeconds : (short)0, window.Time);
        }

        private void Player_ShouldBeToldTheEventIsOn(int player) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<EsfPacket>().Any(p => p.Event == EsfEventType.DodgeMeteor));

        private void Player_ReadsTheRefusalInRed(int player) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<SayiPacket>()
                .Any(p => p.Type == SayColorType.Red && p.Message == Game18NConstString.NotEnoughPlayersRegistered));

        private void Player_ShouldBeTold_(int player, Game18NConstString message) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<MsgiPacket>().Any(p => p.Type == MessageType.Default && p.Message == message));

        private void Player_ShouldBeToldInYellow_(int player, Game18NConstString message)
        {
            var session = _players[player];
            var line = session.LastPackets.OfType<SayiPacket>().Single(p => p.Message == message);
            Assert.AreEqual((SayColorType.Yellow, (long?)session.Character.CharacterId), (line.Type, line.VisualId));
        }

        private void Player_ShouldNotBeToldInYellow_(int player, Game18NConstString message) =>
            Assert.IsFalse(_players[player].LastPackets.OfType<SayiPacket>().Any(p => p.Message == message));

        private void Player_ShouldBeInTheRaid(int player) => Assert.IsNotNull(_players[player].Character.DodgeMeteor);

        private void Player_ShouldNotBeInTheRaid(int player) => Assert.IsNull(_players[player].Character.DodgeMeteor);

        private void NobodyShouldHaveBeenMoved() =>
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()), Times.Never);

        private void EveryPlayerShouldWearTheRaidsLook()
        {
            foreach (var session in _players)
            {
                _transformation.Verify(t => t.ChangeMonsterFormAsync(session, 1000206), Times.Once);
            }
        }

        private void EveryPlayerShouldHaveBeenMovedIntoTheRoom()
        {
            foreach (var session in _players)
            {
                _mapChange.Verify(m => m.ChangeMapInstanceAsync(session, _map.MapInstanceId, 5, 5), Times.Once);
            }
        }

        private void NoPlayerShouldCarryTheArrivalCard() =>
            _buffs.Verify(b => b.ApplyAsync(It.IsAny<IAliveEntity>(), It.Is<CardDto>(c => c.CardId == DodgeMeteor.ArrivalCard),
                It.IsAny<IReadOnlyList<BCardDto>>(), It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.Never);

        private void Player_ShouldHaveLeftTheSpecialistCard(int player) =>
            _transformation.Verify(t => t.RemoveSpAsync(_players[player]), Times.Once);

        private void Player_ShouldHaveLeftTheRaidsLook(int player) =>
            _transformation.Verify(t => t.RemoveMonsterFormAsync(_players[player]), Times.Once);

        private void TheRoomShouldBeWarnedOf_Seconds(int seconds)
        {
            var warning = Broadcast().OfType<SayiPacket>().Single();
            Assert.IsNull(warning.VisualId);
            Assert.AreEqual(SayColorType.Yellow, warning.Type);
            Assert.AreEqual(Game18NConstString.TheDodgeMeteorRaidStartsSoon, warning.Message);
            Assert.AreEqual(10, warning.ArgumentType);
            Assert.AreEqual(((int)Game18NConstString.InSeconds).ToString(), warning.Game18NArguments[0]?.ToString());
            Assert.AreEqual(seconds.ToString(), warning.Game18NArguments[1]?.ToString());
        }

        private void TheRoomShouldHaveSeenEveryPlayersLook()
        {
            foreach (var session in _players)
            {
                var id = session.Character.CharacterId;
                Assert.AreEqual(1000206, Broadcast().OfType<CModePacket>().Single(p => p.VisualId == id).Morph);
            }
        }

        private void _MeteorsShouldHaveAppeared(int count) => Assert.AreEqual(count, Broadcast().OfType<InPacket>().Count());

        private void _MeteorsOfKind_ShouldHaveAppearedAt__(int count, short vNum, int x, int y)
        {
            var arrivals = Seen().OfType<InPacket>().Where(p => p.VNum == vNum.ToString()).ToList();
            Assert.AreEqual(count, arrivals.Count);
            foreach (var arrival in arrivals)
            {
                Assert.AreEqual((VisualType.Monster, x, y, 2), (arrival.VisualType, (int)arrival.PositionX, (int)arrival.PositionY, Convert.ToInt32(arrival.Direction)));
                var shown = arrival.InNonPlayerSubPacket.NotNull();
                Assert.AreEqual((SpawnEffectType.Summon, 100, 100), (shown.SpawnEffect, shown.InAliveSubPacket.NotNull().Hp, shown.InAliveSubPacket.NotNull().Mp));
                var meteor = _map.GetMonsterById((int)arrival.VisualId).NotNull();
                Assert.IsTrue(meteor.IsAlive);
                Assert.IsFalse(meteor.IsMoving);
                Assert.IsFalse(meteor.IsHostile);
            }
        }

        private void _CastsShouldHaveBeenSeen(int count) => Assert.AreEqual(count, Broadcast().OfType<CtPacket>().Count());

        private void _CastsOfSkill_WithEffect_ShouldHaveBeenSeen(int count, short skill, short effect)
        {
            var casts = Broadcast().OfType<CtPacket>().Where(p => p.SkillId == skill).ToList();
            Assert.AreEqual(count, casts.Count);
            foreach (var cast in casts)
            {
                Assert.AreEqual((VisualType.Monster, VisualType.Player, 0, (int)effect),
                    (cast.VisualType, cast.TargetVisualType, (int)cast.CastAnimationId, (int)cast.CastEffect));
                Assert.IsNotNull(_map.GetMonsterById((int)cast.VisualId));
            }
        }

        private void TheCastsShouldHaveGoneToThePlayersInTurn()
        {
            var ids = _players.Select(p => p.Character.CharacterId).ToHashSet();
            var targets = Broadcast().OfType<CtPacket>().Select(p => p.TargetId).ToList();
            Assert.IsTrue(targets.All(ids.Contains));
            // Sixteen casts among three players: five each and one more for the first.
            CollectionAssert.AreEquivalent(new[] { 5, 5, 6 }, targets.GroupBy(t => t).Select(g => g.Count()).ToArray());
            CollectionAssert.AreEqual(targets.Take(3).ToList(), targets.Skip(3).Take(3).ToList());
        }

        private void _MeteorsShouldHaveBurst(int count)
        {
            Assert.AreEqual(count, Broadcast().OfType<DiePacket>().Count());
            Assert.AreEqual(count, _map.EnumerateMonsters().Count(m => !m.IsAlive));
        }

        private void _MeteorsOfKind_ShouldHaveBurstWithSkill_Effect_Wait_(int count, short vNum, short skill, short effect, short wait)
        {
            var bursts = Seen().OfType<SuPacket>()
                .Where(p => p.TargetVisualType == VisualType.Monster && _map.GetMonsterById((int)p.VisualId)?.VNum == vNum).ToList();
            Assert.AreEqual(count, bursts.Count);
            foreach (var burst in bursts)
            {
                var meteor = _map.GetMonsterById((int)burst.VisualId).NotNull();
                Assert.AreEqual(vNum, meteor.VNum);
                Assert.IsFalse(meteor.IsAlive);
                PacketAssert.AreEqual(new SuPacket
                {
                    VisualType = VisualType.Monster,
                    VisualId = meteor.VisualId,
                    TargetVisualType = VisualType.Monster,
                    TargetId = meteor.VisualId,
                    SkillVnum = skill,
                    SkillCooldown = wait,
                    AttackAnimation = 0,
                    SkillEffect = effect,
                    PositionX = 0,
                    PositionY = 0,
                    TargetIsAlive = true,
                    HpPercentage = 100,
                    Damage = 0,
                    HitMode = SuPacketHitMode.NoDamageFail,
                    SkillTypeMinusOne = 0,
                    TargetCurrentHp = MeteorHp,
                    TargetMaxHp = MeteorHp,
                }, burst);
                PacketAssert.AreEqual(new DiePacket
                {
                    VisualType = VisualType.Monster,
                    VisualId = meteor.VisualId,
                    TargetVisualType = VisualType.Monster,
                    TargetId = meteor.VisualId,
                }, Seen().OfType<DiePacket>().Single(p => p.VisualId == meteor.VisualId));
            }
        }

        private void Player_ShouldHave_Hp(int player, int hp)
        {
            Assert.AreEqual(hp, _players[player].Character.Hp);
            Assert.IsTrue(_players[player].Character.IsAlive);
        }

        // Every meteor of a kind fell on the same cell, so each of them struck the player; the first is looked at.
        private void TheRoomShouldSeeTheFirstBurstOfSkill_Take_FromPlayer_Leaving_(short skill, int damage, int player, int left)
        {
            var kind = skill == DodgeMeteor.Meteor.Skill ? DodgeMeteor.Meteor : DodgeMeteor.HeavyMeteor;
            var id = _players[player].Character.CharacterId;
            var burst = Broadcast().OfType<SuPacket>().First(p => p.TargetVisualType == VisualType.Player && p.SkillVnum == skill);
            PacketAssert.AreEqual(new SuPacket
            {
                VisualType = VisualType.Monster,
                VisualId = burst.VisualId,
                TargetVisualType = VisualType.Player,
                TargetId = id,
                SkillVnum = skill,
                SkillCooldown = kind.Cooldown,
                AttackAnimation = 0,
                SkillEffect = kind.BurstEffect,
                PositionX = 0,
                PositionY = 0,
                TargetIsAlive = left > 0,
                HpPercentage = (byte)((long)left * 100 / 18180),
                Damage = (uint)damage,
                HitMode = SuPacketHitMode.AttackedInAoe,
                SkillTypeMinusOne = 0,
                TargetCurrentHp = left,
                TargetMaxHp = 18180,
            }, burst);
        }

        private void NoPlayerShouldHaveBeenStruck() =>
            Assert.IsFalse(Broadcast().OfType<SuPacket>().Any(p => p.TargetVisualType == VisualType.Player));

        private void Player_ShouldHaveBeenStruck_Times(int player, int times)
        {
            var id = _players[player].Character.CharacterId;
            Assert.AreEqual(times, Broadcast().OfType<SuPacket>().Count(p => p.TargetVisualType == VisualType.Player && p.TargetId == id));
        }

        private void Player_ShouldBeDown(int player)
        {
            var character = _players[player].Character;
            Assert.AreEqual((0, false), (character.Hp, character.IsAlive));
            Assert.IsNotNull(character.DodgeMeteor.NotNull().LeavesAt);
            Assert.AreEqual(0, _players[player].LastPackets.OfType<StatPacket>().Last().Hp);
        }

        private void TheRoomShouldSeePlayer_InTheirOwnLook(int player)
        {
            var id = _players[player].Character.CharacterId;
            Assert.AreEqual(0, Broadcast().OfType<CModePacket>().Last(p => p.VisualId == id).Morph);
            Assert.IsFalse(_players[player].Character.InMonsterForm);
        }

        private void Player_ShouldBeStandingWithAllTheirHp(int player)
        {
            var character = _players[player].Character;
            Assert.AreEqual((character.MaxHp, true), (character.Hp, character.IsAlive));
        }

        private void Player_ShouldHaveReceivedTheReward_Times(int player, int times)
        {
            var id = _players[player].Character.CharacterId;
            _delivery.Verify(d => d.GiveAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == id),
                It.Is<IItemInstance>(i => i.ItemVNum == 5947 && i.Amount == 10)), Times.Exactly(times));
        }

        private void Player_ShouldSeeTheRaidWindowsClear(int player) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<EventPacket>().Any(p => p.Type == EventPacketType.ClearTimeSpaceUI));

        private void Player_ShouldHaveBeenSentHome(int player)
        {
            var session = _players[player];
            var (map, x, y) = (session.Character.MapId, session.Character.MapX, session.Character.MapY);
            _mapChange.Verify(m => m.ChangeMapAsync(session, map, x, y), Times.Once);
        }

        private void Player_ShouldNotHaveBeenSentHome(int player) =>
            _mapChange.Verify(m => m.ChangeMapAsync(_players[player], It.IsAny<short>(), It.IsAny<short>(), It.IsAny<short>()), Times.Never);

        private void TheRoomShouldHaveBeenToldTheMeteorsComeAgain_Times(int times)
        {
            var said = Broadcast().OfType<SayiPacket>().Where(p => p.Message == Game18NConstString.TheMeteorComesAgainTenSecondsLater).ToList();
            Assert.AreEqual(times, said.Count);
            Assert.IsTrue(said.All(line => line is { VisualId: null, Type: SayColorType.Yellow }));
            Assert.AreEqual(times, Broadcast().OfType<MsgiPacket>().Count(p => p is
            {
                Type: MessageType.Default, Message: Game18NConstString.TheMeteorComesAgainTenSecondsLater,
            }));
        }

        private void NoCoinShouldHaveBeenThrown() =>
            _items.Verify(i => i.ThrowAsync(It.IsAny<MapInstance>(), It.IsAny<Spot>(), It.IsAny<int>(), It.IsAny<IEnumerable<ItemPile>>()), Times.Never);

        private void _CoinsShouldHaveBeenThrownAt__(int count, int x, int y) =>
            _items.Verify(i => i.ThrowAsync(_map, new Spot((short)x, (short)y), 0,
                It.Is<IEnumerable<ItemPile>>(piles => piles.SequenceEqual(new[] { new ItemPile(5947, 1, 1) }))), Times.Exactly(count));

        private void TheRaidShouldStillBeOn() => Assert.IsNull(Run.EndState);

        private void TheRaidShouldBeOver() => Assert.AreEqual(EndStateType.Success, Run.EndState);

        private IEnumerable<IPacket> Broadcast() =>
            _room.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        // What the room was sent since the last seconds began to pass.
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
