//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ChannelService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.Core;
using NosCore.Data.Enumerations;
using NosCore.Instances.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using Act4Ship = NosCore.GameObject.Services.Act4ShipService.Act4ShipService;

namespace NosCore.GameObject.Tests.Services.Act4ShipService
{
    [TestClass]
    public class Act4ShipServiceTests
    {
        private TestWorld World;
        private Act4Ship _service;
        private const long Fare = 50000;

        private ClientSession _session;
        private Mock<IScriptedInstanceService> _scriptedInstances;
        private Mock<IMapChangeService> _mapChange;
        private Mock<IChannelService> _channels;
        private MapInstance _deck;
        private ScriptedInstanceRun? _run;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _scriptedInstances = World.Freeze<Mock<IScriptedInstanceService>>();
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _channels = World.Freeze<Mock<IChannelService>>();
            _service = World.Create<Act4Ship>();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(0);
            _session.Character.Faction = FactionType.Angel;
            _session.Character.Gold = Fare;
            _mapChange.Setup(s => s.TryChangeMapAsync(_session, It.IsAny<short>(), It.IsAny<short>(), It.IsAny<short>()))
                .ReturnsAsync(true);
        }

        [TestMethod]
        public async Task OnlyPlayersWithAPowerOfProtectionMayBoard()
        {
            await new Spec("A neutral player is told only those with a Power of Protection can go")
                .Given(BoardingIsOpen)
                .And(ThePlayerIsNeutral)
                .WhenAsync(Boarding)
                .Then(TheyShouldBeTurnedAwayWith_, Game18NConstString.FactionRequired)
                .And(NoShipShouldBeLaunched)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyBoardsBeforeTheShipIsBack()
        {
            await new Spec("Outside the boarding window the ship has not returned yet")
                .WhenAsync(Boarding)
                .Then(TheyShouldBeTurnedAwayWith_, Game18NConstString.ShipHasNotReturnedYet)
                .And(NoShipShouldBeLaunched)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoCannotPayTheFareStaysAshore()
        {
            await new Spec("A player short of the fare is told so and stays ashore")
                .Given(BoardingIsOpen)
                .And(ThePlayerIsShortOfTheFare)
                .WhenAsync(Boarding)
                .Then(TheyShouldBeToldTheyLackGold)
                .And(NoShipShouldBeLaunched)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoCanPayIsTakenToTheShip()
        {
            await new Spec("A player with a Power of Protection and the fare is taken to the ship")
                .Given(BoardingIsOpen)
                .WhenAsync(Boarding)
                .Then(AShipShouldBeLaunched)
                .ExecuteAsync();
        }

        [TestMethod]
        public void BoardingCannotOpenTwiceAtOnce()
        {
            Assert.IsTrue(_service.TryStart());
            Assert.IsFalse(_service.TryStart());
        }

        [TestMethod]
        public async Task BoardingClosesTwentyMinutesAfterItOpens()
        {
            await new Spec("The ship takes passengers for twenty minutes and then no more")
                .Given(BoardingIsOpen)
                .And(_MinutesPass, 19)
                .Then(BoardingShouldBe_, true)
                .When(_MinutesPass, 1)
                .Then(BoardingShouldBe_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BoardingOpensAgainOnceTheShipHasLeft()
        {
            await new Spec("Once boarding has closed the next sailing can open it again")
                .Given(BoardingIsOpen)
                .And(_MinutesPass, 20)
                .Then(BoardingCanOpenAgain)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadPlayerCannotBoard()
        {
            await new Spec("A player lying dead is not taken aboard")
                .Given(BoardingIsOpen)
                .And(ThePlayerIsDead)
                .WhenAsync(Boarding)
                .Then(NoShipShouldBeLaunched)
                .And(NobodyShouldBeMoved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoCanPayIsPutOnTheDeck()
        {
            await new Spec("A paying passenger is taken to their side's deck")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .WhenAsync(Boarding)
                .Then(ThePlayerShouldBeTakenToTheDeck)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PassengersOfOneSideShareADeck()
        {
            await new Spec("A second passenger of the same side boards the deck already sailing")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .AndAsync(Boarding)
                .WhenAsync(AnotherAngelBoards)
                .Then(OneDeckShouldHaveBeenLaunched)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APassengerCanLeaveTheShipBeforeItSails()
        {
            await new Spec("A passenger who leaves the deck goes back where they boarded")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .AndAsync(Boarding)
                .And(ThePlayerStandsOnTheDeck)
                .WhenAsync(Disembarking)
                .Then(ThePlayerShouldBeSentBackAshore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingFromAnotherMapDoesNothing()
        {
            await new Spec("Asking to leave the ship from anywhere but a deck does nothing")
                .WhenAsync(Disembarking)
                .Then(NobodyShouldBeMoved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFareIsTakenWhenTheShipArrives()
        {
            await new Spec("When the crossing succeeds the fare is taken and the passenger lands in their citadel")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .AndAsync(Boarding)
                .WhenAsync(TheCrossingEnds_, EndStateType.Success)
                .Then(TheGoldShouldBe_, 0L)
                .And(ThePlayerShouldLandOnMap_, (short)130)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADemonLandsInTheDemonCitadel()
        {
            await new Spec("A demon passenger lands in the demons' citadel")
                .Given(ThePlayerIsADemon)
                .And(BoardingIsOpen)
                .And(TheShipCanSail)
                .AndAsync(Boarding)
                .WhenAsync(TheCrossingEnds_, EndStateType.Success)
                .Then(ThePlayerShouldLandOnMap_, (short)131)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APassengerWhoSpentTheFareAboardIsPutAshore()
        {
            await new Spec("A passenger who no longer has the fare when the ship sails is told so and put ashore")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .AndAsync(Boarding)
                .And(ThePlayerIsShortOfTheFare)
                .WhenAsync(TheCrossingEnds_, EndStateType.Success)
                .Then(TheyShouldBeToldTheyLackGold)
                .And(TheGoldShouldBe_, Fare - 1)
                .And(ThePlayerShouldBeSentBackAshore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedCrossingKeepsTheFare()
        {
            await new Spec("A crossing that does not succeed puts the passenger ashore without charging them")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .AndAsync(Boarding)
                .WhenAsync(TheCrossingEnds_, EndStateType.Timeout)
                .Then(TheGoldShouldBe_, Fare)
                .And(ThePlayerShouldBeSentBackAshore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheShipLandsOnTheActFourChannelWhenThereIsOne()
        {
            await new Spec("A passenger is moved to the Act 4 channel when one hosts the citadel")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .And(AnActFourChannelIsUp)
                .AndAsync(Boarding)
                .WhenAsync(TheCrossingEnds_, EndStateType.Success)
                .Then(ThePlayerShouldBeMovedToTheActFourChannel)
                .And(ThePlayerShouldNotLandOnMap_, (short)130)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APassengerWhoDisconnectsDuringALocalLandingKeepsTheFare()
        {
            BoardingIsOpen();
            TheShipCanSail();
            await Boarding();
            _mapChange.Setup(s => s.TryChangeMapAsync(_session, 130, It.IsAny<short>(), It.IsAny<short>()))
                .Callback(() => _session.Life.TryFire(SessionTrigger.Close)).ReturnsAsync(false);

            await TheCrossingEnds_(EndStateType.Success);

            Assert.IsTrue(_session.IsClosing);
            TheGoldShouldBe_(Fare);
        }

        [TestMethod]
        public async Task APassengerKeepsTheFareWhenTheMasterDoesNotAnswer()
        {
            await new Spec("A passenger is put ashore with their gold when the master server does not answer as the ship sails")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .And(TheMasterDoesNotAnswer)
                .AndAsync(Boarding)
                .WhenAsync(TheCrossingEnds_, EndStateType.Success)
                .Then(TheGoldShouldBe_, Fare)
                .And(ThePlayerShouldBeToldAshoreThatTheShipCannotSail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APassengerKeepsTheFareWhenTheActFourChannelCannotTakeThem()
        {
            await new Spec("A passenger is put ashore with their gold when the move to the Act 4 channel fails")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .And(TheActFourChannelIsFull)
                .AndAsync(Boarding)
                .WhenAsync(TheCrossingEnds_, EndStateType.Success)
                .Then(TheGoldShouldBe_, Fare)
                .And(ThePlayerShouldNotLandOnMap_, (short)130)
                .And(ThePlayerShouldBeToldAshoreThatTheShipCannotSail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APassengerWhoLeavesAsTheShipSailsKeepsTheFare()
        {
            await new Spec("A passenger already disconnecting as the ship sails is neither charged nor moved")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .And(AnActFourChannelIsUp)
                .AndAsync(Boarding)
                .WhenAsync(TheCrossingEndsWhileThePlayerDisconnects)
                .Then(TheGoldShouldBe_, Fare)
                .And(ThePlayerShouldNotBeMovedToTheActFourChannel)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APassengerWhoLeftTheDeckAsTheShipSailsKeepsTheFare()
        {
            await new Spec("A passenger who is on another map by the time the ship sails is neither charged nor moved")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .AndAsync(Boarding)
                .And(ThePlayerIsRegisteredOnTheDeck)
                .WhenAsync(TheCrossingEndsWhileThePlayerGoesAshore)
                .Then(TheGoldShouldBe_, Fare)
                .And(ThePlayerShouldNotLandOnMap_, (short)130)
                .ExecuteAsync();
        }

        private void ThePlayerIsRegisteredOnTheDeck() => _session.Character.MapInstanceId = _deck.MapInstanceId;

        private Task TheCrossingEndsWhileThePlayerGoesAshore() =>
            TheCrossingEndsWhile(() => _session.Character.MapInstanceId = World.GetBaseMap(0).MapInstanceId);

        [TestMethod]
        public async Task APlayerWhoStartsATradeWhileTheDeckIsPreparedStaysAshore()
        {
            await new Spec("A player who starts a trade while the ship's deck is prepared is not taken aboard")
                .Given(BoardingIsOpen)
                .And(TheShipCanSail)
                .AndAsync(ATradeStartsWhileTheDeckIsPrepared)
                .WhenAsync(Boarding)
                .Then(NobodyShouldBeMoved)
                .ExecuteAsync();
        }

        private async Task ATradeStartsWhileTheDeckIsPrepared()
        {
            var friend = await World.CreateSessionAsync();
            _scriptedInstances.Setup(s => s.GetRun(It.IsAny<Guid>())).Returns((Guid _) =>
            {
                PlayerOccupation.TryStartTrade(_session.Character, friend.Character);
                return _run;
            });
        }

        private Task TheCrossingEndsWhileThePlayerDisconnects() =>
            TheCrossingEndsWhile(() => _session.Life.TryFire(SessionTrigger.Close));

        private async Task TheCrossingEndsWhile(Action happens)
        {
            Task crossing;
            using (await _session.PacketLock.AcquireAsync())
            {
                using (ExecutionContext.SuppressFlow())
                {
                    crossing = Task.Run(() => TheCrossingEnds_(EndStateType.Success));
                }

                await Task.WhenAny(crossing, Task.Delay(200));
                happens();
            }

            await crossing.WaitAsync(TimeSpan.FromSeconds(10));
        }

        private void ThePlayerIsDead() => _session.Character.IsAlive = false;

        private void ThePlayerIsADemon() => _session.Character.Faction = FactionType.Demon;

        private void TheShipCanSail()
        {
            _deck = World.GetBaseMap(TestWorld.ShopMapId);
            var script = Mock.Of<IInstanceScript>(s => s.Definition == new ScriptedInstanceDefinition { Deck = new DeckArea(0, 0, 1, 1) });
            _scriptedInstances.Setup(s => s.LoadScriptAsync(Act4Ship.Script)).ReturnsAsync(script);
            _scriptedInstances.Setup(s => s.InstantiateAsync(script, MapInstanceType.NormalInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) =>
                {
                    _run = World.CreateInstanceRun(host, logic, new Dictionary<int, MapInstance> { [0] = _deck });
                    return _run;
                });
            _scriptedInstances.Setup(s => s.GetRun(It.IsAny<Guid>()))
                .Returns((Guid room) => _run != null && room == _deck.MapInstanceId ? _run : null);
        }

        private void AnActFourChannelIsUp()
        {
            _channels.Setup(s => s.GetAct4ChannelAsync()).ReturnsAsync(new ChannelInfo { Host = "act4" });
            _channels.Setup(s => s.MoveToMapAsync(_session, It.IsAny<ChannelInfo>(), It.IsAny<ItModeType>(),
                It.IsAny<short>(), It.IsAny<short>(), It.IsAny<short>())).ReturnsAsync(true);
        }

        private void TheActFourChannelIsFull() =>
            _channels.Setup(s => s.GetAct4ChannelAsync()).ReturnsAsync(new ChannelInfo { Host = "act4" });

        private void TheMasterDoesNotAnswer() =>
            _channels.Setup(s => s.GetAct4ChannelAsync()).ThrowsAsync(new MasterUnavailableException("GetCommunicationChannels"));

        private void ThePlayerShouldBeToldAshoreThatTheShipCannotSail()
        {
            var (mapId, x, y) = (_session.Character.MapId, _session.Character.MapX, _session.Character.MapY);
            _mapChange.Verify(s => s.ChangeMapAsync(_session, mapId, x, y,
                It.Is<MsgiPacket>(p => p.Message == Game18NConstString.SorryThisIsCurrentlyUnavailable)), Times.Once);
        }

        private void ThePlayerStandsOnTheDeck() => _session.Character.MapInstance = _deck;

        private Task Disembarking() => _service.DisembarkAsync(_session);

        private async Task TheCrossingEnds_(EndStateType end)
        {
            var host = _run.NotNull().Host;
            await host.EndedAsync(_run.NotNull(), end);
            await host.ReturnAsync(_session);
        }

        private void ThePlayerShouldBeTakenToTheDeck() =>
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(_session, _deck.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);

        private ClientSession _otherAngel;

        private async Task AnotherAngelBoards()
        {
            _otherAngel = await World.CreateSessionAsync();
            _otherAngel.Character.MapInstance = World.GetBaseMap(0);
            _otherAngel.Character.Faction = FactionType.Angel;
            _otherAngel.Character.Gold = Fare;
            await _service.BoardAsync(_otherAngel);
        }

        private void OneDeckShouldHaveBeenLaunched()
        {
            _scriptedInstances.Verify(s => s.InstantiateAsync(It.IsAny<IInstanceScript>(), It.IsAny<MapInstanceType>(),
                It.IsAny<IInstanceRunHost>()), Times.Once);
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(_session, _deck.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);
            _mapChange.Verify(s => s.ChangeMapInstanceAsync(_otherAngel, _deck.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);
        }

        private void ThePlayerShouldBeSentBackAshore()
        {
            var (mapId, x, y) = (_session.Character.MapId, _session.Character.MapX, _session.Character.MapY);
            _mapChange.Verify(s => s.ChangeMapAsync(_session, mapId, x, y), Times.Once);
        }

        private void NobodyShouldBeMoved()
        {
            _mapChange.VerifyNoOtherCalls();
        }

        private void TheGoldShouldBe_(long gold) => Assert.AreEqual(gold, _session.Character.Gold);

        private void ThePlayerShouldLandOnMap_(short mapId) =>
            _mapChange.Verify(s => s.TryChangeMapAsync(_session, mapId, It.IsAny<short>(), It.IsAny<short>()), Times.Once);

        private void ThePlayerShouldNotLandOnMap_(short mapId) =>
            _mapChange.Verify(s => s.TryChangeMapAsync(_session, mapId, It.IsAny<short>(), It.IsAny<short>()), Times.Never);

        private void ThePlayerShouldBeMovedToTheActFourChannel() =>
            _channels.Verify(s => s.MoveToMapAsync(_session, It.IsAny<ChannelInfo>(), ItModeType.ShipToAct4, 130,
                It.IsAny<short>(), It.IsAny<short>()), Times.Once);

        private void ThePlayerShouldNotBeMovedToTheActFourChannel() =>
            _channels.Verify(s => s.MoveToMapAsync(It.IsAny<ClientSession>(), It.IsAny<ChannelInfo>(), It.IsAny<ItModeType>(),
                It.IsAny<short>(), It.IsAny<short>(), It.IsAny<short>()), Times.Never);

        private void BoardingIsOpen() => Assert.IsTrue(_service.TryStart());

        private void _MinutesPass(int minutes) => World.Clock.AdvanceMinutes(minutes);

        private void BoardingShouldBe_(bool open) => Assert.AreEqual(open, _service.IsBoarding);

        private void BoardingCanOpenAgain() => Assert.IsTrue(_service.TryStart());

        private void ThePlayerIsNeutral() => _session.Character.Faction = FactionType.Neutral;

        private void ThePlayerIsShortOfTheFare() => _session.Character.Gold = Fare - 1;

        private Task Boarding() => _service.BoardAsync(_session);

        private void TheyShouldBeTurnedAwayWith_(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheyShouldBeToldTheyLackGold() =>
            Assert.IsTrue(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.NotEnoughGold));

        private void NoShipShouldBeLaunched() =>
            _scriptedInstances.Verify(s => s.LoadScriptAsync(It.IsAny<string>()), Times.Never);

        private void AShipShouldBeLaunched() =>
            _scriptedInstances.Verify(s => s.LoadScriptAsync(Act4Ship.Script), Times.Once);
    }
}
