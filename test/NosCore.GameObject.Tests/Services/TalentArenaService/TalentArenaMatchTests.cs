//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Core;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Event;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using TalentArena = NosCore.GameObject.Services.TalentArenaService.TalentArenaService;

namespace NosCore.GameObject.Tests.Services.TalentArenaService
{
    [TestClass]
    public class TalentArenaMatchTests
    {
        private static readonly CardDto WeakTeam = new() { CardId = 490, Duration = 3000 };
        private static readonly CardDto StrongTeam = new() { CardId = 491, Duration = 3000 };
        private const short GiftVNum = 1012;
        private const short ConsolationVNum = 1013;

        private TestWorld World;
        private Mock<ISaveService> _save;
        private TalentArena _service;
        private Mock<IMapChangeService> _mapChange;
        private readonly Mock<ISessionGroup> _ring = new();
        private readonly TalentArenaMatchCatalog _catalog = new();
        private MapInstance _arena;
        private readonly List<ClientSession> _players = [];
        private ScriptedInstanceRun? _run;
        private BuffService _buffs;
        private static readonly CardDto Fortune = new() { CardId = 151, BuffType = BuffType.Good, Duration = 3000 };
        private static readonly CardDto Shield = new() { CardId = 154, BuffType = BuffType.Good, Duration = 6001 };

        private sealed class OneRingArena : InstanceScript
        {
            public OneRingArena()
            {
                var built = InstanceDefinitionBuilder.Named(0, TalentArena.Script, TalentArena.Script)
                    .WithRoom(TestWorld.TestMapId, out _)
                    .WithSide(new Spot(2, 2), new Spot(2, 6), new Spot(5, 5), new Spot(3, 1), new Spot(3, 3), new Spot(3, 5))
                    .WithSide(new Spot(9, 2), new Spot(9, 6), new Spot(6, 5), new Spot(8, 5), new Spot(8, 3), new Spot(8, 1))
                    .Build();
                Definition = built with
                {
                    GiftItems = [new InstanceGift(GiftVNum, 2)],
                    ConsolationItems = [new InstanceGift(ConsolationVNum, 1)],
                    Reputation = 200,
                    ConsolationReputation = 20,
                };
            }
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _save = World.Freeze<Mock<ISaveService>>();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            _arena = World.GetBaseMap(TestWorld.TestMapId);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            var scripts = World.Freeze<Mock<IScriptedInstanceService>>();
            var script = new OneRingArena();
            scripts.Setup(s => s.LoadScriptAsync(TalentArena.Script)).ReturnsAsync(script);
            scripts.Setup(s => s.InstantiateAsync(script, MapInstanceType.TalentArenaMapInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) =>
                {
                    _run = new ScriptedInstanceRun(
                        host, logic, new Dictionary<int, MapInstance> { [logic.Definition.Rooms[0].Key] = _arena },
                        new GameObject.Services.BattleService.NpcMonsterCatalog([]), new GameObject.Services.BattleService.RandomProvider(), World.Clock, World.Clock,
                        World.SessionRegistry, World.Create<GameObject.Services.BattleService.AggroService>(),
                        World.Create<GameObject.Services.MapItemGenerationService.ItemThrowService>(), NullLogger.Instance,
                        World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30), World.ScriptVerbs);
                    return _run;
                });
            scripts.Setup(s => s.GetRun(It.IsAny<Guid>())).Returns(() => _run);
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            World.Inject<ITalentArenaMatchCatalog>(_catalog);
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetTriggeredCard(CardTrigger.ArenaTeamOfThreeClasses)).Returns(StrongTeam);
            cards.Setup(c => c.GetTriggeredCard(CardTrigger.ArenaTeamOfOneClass)).Returns(WeakTeam);
            cards.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns([]);
            World.UseReal<ITalentArenaMatchProvider, TalentArenaMatchProvider>();
            _service = World.Create<TalentArena>();

            for (var i = 0; i < 6; i++)
            {
                var session = await World.CreateSessionAsync(disconnectHandlers:
                    [World.Create<TalentArenaDisconnectHandler>(), World.Create<SaveDisconnectHandler>()]);
                session.Character.MapInstance = _arena;
                session.Character.MapInstanceId = _arena.MapInstanceId;
                session.Character.Level = 50;
                World.SessionRegistry.UpdateCharacter(session.ConnectedChannel.Id, session.Character.CharacterId, _arena.MapInstanceId);
                _players.Add(session);
            }

            _arena.MapInstanceType = MapInstanceType.ArenaInstance;
            _arena.Sessions = _ring.Object;
        }

        [TestMethod]
        public async Task SixRegistrantsAreSplitIntoTwoTeamsOfThree()
        {
            await new Spec("Six players of the same level who register are put in two teams of three and taken into the ring")
                .WhenAsync(TheMatchIsMadeAsync)
                .Then(_PlayersShouldFightFor_, 3, ArenaTeamType.Zenas)
                .And(_PlayersShouldFightFor_, 3, ArenaTeamType.Erenia)
                .And(EveryoneShouldHaveBeenTakenIntoTheRing)
                .And(EveryoneShouldBeToldTheirSide)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARingClosedBeforeItsEndIsNoLongerListed()
        {
            await new Spec("A ring whose rooms were torn down before the match ended no longer shows among the running matches")
                .GivenAsync(TheMatchIsMadeAsync)
                .WhenAsync(TheRingIsClosedAsync)
                .Then(NoMatchShouldBeRunning)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FightersEnterWithoutTheirMates()
        {
            await new Spec("A fighter's pets and partners go home before the fighter is taken into the ring")
                .Given(TheFirstPlayerHasAPetAndAPartnerInTheTeam)
                .WhenAsync(TheMatchIsMadeAsync)
                .Then(NoMateOfTheFirstPlayerShouldBeInTheTeam)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CallingFightersBringsTheFirstOfEachSide()
        {
            await new Spec("A bout brings the first fighter of each side into the ring, and only they can call in help")
                .GivenAsync(TheMatchIsMadeAsync)
                .WhenAsync(TheFightersAreCalledAsync)
                .Then(TheFirstOfEachSideShouldBeAbleToCall)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKnockOutIsAnnouncedAndTheLoserBenched()
        {
            await new Spec("Knocking out the opposing fighter is announced and the loser goes back to the bench, revived")
                .GivenAsync(TheMatchIsMadeAsync)
                .AndAsync(TheFightersAreCalledAsync)
                .WhenAsync(TheFirstOf_IsKnockedOutAsync, ArenaTeamType.Zenas)
                .Then(TheRingShouldHearAKnockOut)
                .And(TheFirstOf_ShouldBeUpAgain, ArenaTeamType.Zenas)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSideThatKnocksEveryoneOutWins()
        {
            await new Spec("A side that knocks out all three opponents wins, gets the gift and the win on its record")
                .GivenAsync(TheMatchIsMadeAsync)
                .AndAsync(EveryZenasFighterIsKnockedOutAsync)
                .WhenAsync(TheMatchEndsAsync)
                .Then(_ShouldSeeTheResult_, ArenaTeamType.Erenia, ArenaResultType.EreniaWon)
                .And(_ShouldHaveWon_Lost_, ArenaTeamType.Erenia, 1, 0)
                .And(_ShouldHaveWon_Lost_, ArenaTeamType.Zenas, 0, 1)
                .And(_ShouldHold_Of_, ArenaTeamType.Erenia, (short)2, GiftVNum)
                .And(_ShouldHold_Of_, ArenaTeamType.Zenas, (short)1, ConsolationVNum)
                .And(_ShouldHaveEarned_Reputation, ArenaTeamType.Erenia, 200L)
                .And(_ShouldHaveEarned_Reputation, ArenaTeamType.Zenas, 20L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMatchWithFightersLeftOnBothSidesIsADraw()
        {
            await new Spec("A match that ends with fighters left on both sides is a draw and changes no record")
                .GivenAsync(TheMatchIsMadeAsync)
                .WhenAsync(TheMatchEndsAsync)
                .Then(_ShouldSeeTheResult_, ArenaTeamType.Zenas, ArenaResultType.Draw)
                .And(_ShouldHaveWon_Lost_, ArenaTeamType.Zenas, 0, 0)
                .And(_ShouldHaveWon_Lost_, ArenaTeamType.Erenia, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFighterWhoLeavesSurrenders()
        {
            await new Spec("A fighter who leaves the ring during the match counts a surrender and leaves their team")
                .GivenAsync(TheMatchIsMadeAsync)
                .AndAsync(TheFirstOf_LeavesAsync, ArenaTeamType.Zenas)
                .WhenAsync(TheMatchEndsAsync)
                .Then(TheFirstOf_ShouldHaveSurrendered, ArenaTeamType.Zenas)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public async Task APeriodicSaveWaitsForTheFightersMove(bool accepted, bool closing)
        {
            await TheBoutIsOpenAsync();
            var fighter = FirstOf(ArenaTeamType.Zenas);
            var (reserving, reserved) = HoldReservationFor(fighter);
            var saves = new List<int>();
            _save.Setup(s => s.SaveAsync(fighter)).Callback(() => saves.Add(fighter.Character.TalentSurrender)).ReturnsAsync(true);
            _save.Setup(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>())).Callback(() => saves.Add(fighter.Character.TalentSurrender + 1)).ReturnsAsync(true);
            var channels = World.Create<GameObject.Services.ChannelService.ChannelService>();

            var moving = _arena.Executor.RunAsync(() => channels.MoveToMapAsync(fighter,
                new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 }, ItModeType.ShipToAct4, 1, 2, 2));
            await reserving.WaitAsync(TimeSpan.FromSeconds(5));
            var periodic = _save.Object.SaveIfLiveAsync(fighter);
            var waiting = !periodic.IsCompleted;
            var shown = fighter.Character.GenerateReqInfo().TalentSurrender;
            if (closing)
            {
                fighter.Life.TryFire(SessionTrigger.Close);
            }

            reserved.SetResult(accepted ? 2 : null);

            Assert.AreEqual(accepted, await moving.WaitAsync(TimeSpan.FromSeconds(5)));
            await periodic.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.IsTrue(waiting);
            CollectionAssert.AreEqual(new[] { accepted ? 1 : 0 }, saves);
            Assert.AreEqual(0, shown);
        }

        [TestMethod]
        public async Task AChannelMoveCanBeTriedAgainOnceTheFightersParcelIsStored()
        {
            await TheBoutIsOpenAsync();
            var fighter = FirstOf(ArenaTeamType.Zenas);
            var (reserving, reserved) = HoldReservationFor(fighter);
            var channels = World.Create<GameObject.Services.ChannelService.ChannelService>();
            var reward = World.GenerateItemProvider().Create(GiftVNum, 1);
            var delivery = World.Create<IItemDeliveryService>();
            var posting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var saves = new List<int>();
            _save.Setup(s => s.SaveAsync(fighter, It.IsAny<Func<Task<bool>>>())).Returns(async (ClientSession _, Func<Task<bool>> store) =>
            {
                posting.SetResult();
                await release.Task;
                saves.Add(fighter.Character.TalentSurrender);
                return await store();
            });
            _save.Setup(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>()))
                .Callback((ClientSession _, CharacterDto row) => saves.Add(row.TalentSurrender + 1)).ReturnsAsync(true);

            Task<bool> MoveAsync() => channels.MoveToMapAsync(fighter,
                new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 }, ItModeType.ShipToAct4, 1, 2, 2);
            var moving = MoveAsync();
            await reserving.WaitAsync(TimeSpan.FromSeconds(5));
            var mailing = _arena.Executor.RunHandlerAsync(() => delivery.GiveAsync(fighter.Character, reward));
            try
            {
                await posting.Task.WaitAsync(TimeSpan.FromSeconds(5));
                reserved.SetResult(2);
                Assert.IsFalse(await moving.WaitAsync(TimeSpan.FromSeconds(5)));
                Assert.IsFalse(fighter.Departure.HasStarted);
                Assert.IsNull(fighter.Character.HeadedTo);
            }
            finally
            {
                reserved.TrySetResult(null);
                release.SetResult();
                await Task.WhenAll(moving, mailing).WaitAsync(TimeSpan.FromSeconds(5));
            }

            Assert.IsTrue(await MoveAsync().WaitAsync(TimeSpan.FromSeconds(5)));
            CollectionAssert.AreEqual(new[] { 0, 1 }, saves);
            Assert.AreEqual(fighter.Character.CharacterId, (await World.MailDao.LoadAllAsync()).Single().ReceiverId);
        }

        [TestMethod]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(true, true)]
        public async Task ADisconnectDuringTheMoveSurrendersBeforeTheMatchEnds(bool saving, bool saved)
        {
            await TheBoutIsOpenAsync();
            var fighter = FirstOf(ArenaTeamType.Zenas);
            var (reserving, reserved) = HoldReservationFor(fighter);
            var channels = World.Create<GameObject.Services.ChannelService.ChannelService>();
            var saves = new List<int>();
            _save.Setup(s => s.SaveAsync(fighter)).Callback(() => saves.Add(fighter.Character.TalentSurrender)).ReturnsAsync(true);
            var writing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var outcome = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _save.Setup(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>()))
                .Returns((ClientSession _, CharacterDto row) =>
                {
                    saves.Add(row.TalentSurrender + 1);
                    writing.SetResult();
                    return outcome.Task;
                });
            var moving = channels.MoveToMapAsync(fighter,
                new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 }, ItModeType.ShipToAct4, 1, 2, 2);
            await reserving.WaitAsync(TimeSpan.FromSeconds(5));

            if (saving)
            {
                reserved.SetResult(2);
                await writing.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }

            var closing = fighter.OnDisconnectedAsync();
            try
            {
                using var deadline = new CancellationTokenSource(SessionPacketLock.DisconnectTimeout + TimeSpan.FromSeconds(5));
                while (fighter.Character.TalentArenaTeam != null && !deadline.IsCancellationRequested)
                {
                    await Task.Delay(10);
                }

                Assert.IsTrue(fighter.Character.IsDisconnecting);
                Assert.IsNull(fighter.Character.TalentArenaTeam);
                _run.NotNull().Fail();
            }
            finally
            {
                reserved.TrySetResult(null);
                outcome.SetResult(saved);
                await Task.WhenAll(moving, closing).WaitAsync(TimeSpan.FromSeconds(5));
            }

            CollectionAssert.AreEqual(saving && !saved ? new[] { 1, 1 } : new[] { 1 }, saves);
        }

        [TestMethod]
        public async Task AReservationThatExpiresWhileWaitingForTheArenaCostsNoSurrender()
        {
            await TheBoutIsOpenAsync();
            var fighter = FirstOf(ArenaTeamType.Zenas);
            var (reserving, reserved) = HoldReservationFor(fighter);
            var channels = World.Create<GameObject.Services.ChannelService.ChannelService>();
            _save.Setup(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>())).ReturnsAsync(true);
            _save.Setup(s => s.SaveAsync(fighter)).ReturnsAsync(true);

            var moving = channels.MoveToMapAsync(fighter,
                new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 }, ItModeType.ShipToAct4, 1, 2, 2);
            await reserving.WaitAsync(TimeSpan.FromSeconds(5));
            await _arena.Executor.RunAsync(() =>
            {
                reserved.SetResult(2);
                World.Clock.AdvanceSeconds(16);
                return Task.CompletedTask;
            });

            Assert.IsFalse(await moving.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.IsFalse(fighter.IsClosing);
            Assert.IsNull(fighter.Character.HeadedTo);
            Assert.AreEqual(0, fighter.Character.TalentSurrender);
            _save.Verify(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>()), Times.Never);
            _save.Verify(s => s.SaveAsync(fighter), Times.Never);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ADefeatOrAnEndWhileReservingTheChannelCostsNoSurrender(bool matchEnds)
        {
            await TheBoutIsOpenAsync();
            var fighter = FirstOf(ArenaTeamType.Zenas);
            var (reserving, reserved) = HoldReservationFor(fighter);
            var channels = World.Create<GameObject.Services.ChannelService.ChannelService>();
            _save.Setup(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>())).ReturnsAsync(true);
            _save.Setup(s => s.SaveAsync(fighter)).ReturnsAsync(true);

            var moving = channels.MoveToMapAsync(fighter,
                new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 }, ItModeType.ShipToAct4, 1, 2, 2);
            await reserving.WaitAsync(TimeSpan.FromSeconds(5));
            if (matchEnds)
            {
                _run.NotNull().Fail();
            }
            else
            {
                await _arena.Executor.RunAsync(() => TheFirstOf_IsKnockedOutAsync(ArenaTeamType.Zenas));
            }

            reserved.SetResult(2);

            Assert.IsTrue(await moving.WaitAsync(TimeSpan.FromSeconds(5)));
            _save.Verify(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>()), Times.Never);
            _save.Verify(s => s.SaveAsync(fighter), Times.Once);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AQueuedFallEliminatesTheFighterButOnlyEndsAHelpersCall(bool helper)
        {
            await TheBoutIsOpenAsync();
            var run = _run.NotNull();
            var fighter = FirstOf(ArenaTeamType.Zenas);
            if (helper)
            {
                var called = Bench(ArenaTeamType.Zenas)[0];
                await _service.CallAsync(fighter, 0);
                World.Clock.AdvanceSeconds(4);
                await Host.TickAsync(run);
                fighter = called;
            }

            var (reserving, reserved) = HoldReservationFor(fighter);
            var channels = World.Create<GameObject.Services.ChannelService.ChannelService>();
            _save.Setup(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>())).ReturnsAsync(true);
            _save.Setup(s => s.SaveAsync(fighter)).ReturnsAsync(true);
            var moving = channels.MoveToMapAsync(fighter,
                new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 }, ItModeType.ShipToAct4, 1, 2, 2);
            await reserving.WaitAsync(TimeSpan.FromSeconds(5));

            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var held = run.RunHostAsync(() => release.Task);
            try
            {
                await _arena.Executor.RunAsync(() =>
                {
                    fighter.Character.Hp = 0;
                    fighter.Character.IsAlive = false;
                    return run.PlayerDownAsync(fighter.Character);
                });
                reserved.SetResult(2);
                Assert.IsTrue(await moving.WaitAsync(TimeSpan.FromSeconds(5)));
                _save.Verify(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>()), helper ? Times.Once() : Times.Never());
            }
            finally
            {
                release.SetResult();
                await held.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ASecondMoveFromTheMapCannotUndoTheFirstFightersSurrender(bool samePacket)
        {
            await TheBoutIsOpenAsync();
            var fighter = FirstOf(ArenaTeamType.Zenas);
            var (reserving, reserved) = HoldReservationFor(fighter);
            var channels = World.Create<GameObject.Services.ChannelService.ChannelService>();
            _save.Setup(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>())).ReturnsAsync(true);
            Task<bool> MoveAsync() => channels.MoveToMapAsync(fighter,
                new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 }, ItModeType.ShipToAct4, 1, 2, 2);

            using var packets = samePacket ? await fighter.PacketLock.AcquireAsync() : default;
            var first = MoveAsync();
            await reserving.WaitAsync(TimeSpan.FromSeconds(5));
            var other = await _arena.Executor.RunAsync(MoveAsync).WaitAsync(TimeSpan.FromSeconds(5));
            var leaving = fighter.Departure.HasStarted;
            reserved.SetResult(2);

            Assert.IsFalse(other);
            Assert.IsTrue(await first.WaitAsync(TimeSpan.FromSeconds(5)));
            _save.Verify(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>()), Times.Once);
            Assert.IsTrue(leaving);
        }

        private (Task Asked, TaskCompletionSource<long?> Reply) HoldReservationFor(ClientSession fighter)
        {
            World.Inject(new Channel { ClientName = "world", Host = "127.0.0.1", Port = 1337 });
            var reserving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var reserved = new TaskCompletionSource<long?>(TaskCreationOptions.RunContinuationsAsynchronously);
            World.Freeze<Mock<IAuthHub>>().Setup(h => h.ReserveChannelChangeAsync(fighter.Account.Name, It.IsAny<List<long>>(),
                fighter.SessionId, It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>()))
                .Callback(() => reserving.TrySetResult()).Returns(reserved.Task);
            return (reserving.Task, reserved);
        }

        [TestMethod]
        public async Task AFighterWhoseChannelChangeFallsThroughKeepsFighting()
        {
            await TheMatchIsMadeAsync();
            await TheFightersAreCalledAsync();
            var fighter = await ChangingChannelAsync();

            Host.OpenBout(_run.NotNull(), _arena);
            fighter.Departure.Stay();

            Assert.AreEqual(ArenaTeamType.Zenas, fighter.Character.TalentArenaTeam);
            Assert.IsTrue(fighter.Character.InTalentArenaRing);
            Assert.AreEqual(0, fighter.Character.TalentSurrender);
        }

        [TestMethod]
        public async Task AFailedChannelChangeAfterTheMatchEndsCostsNoSurrender()
        {
            await TheBoutIsOpenAsync();
            var fighter = await ChangingChannelAsync();

            _run.NotNull().Fail();
            await Host.ReturnAsync(fighter);
            fighter.Departure.Stay();

            Assert.IsNull(fighter.Character.TalentArenaTeam);
            Assert.IsFalse(fighter.Character.InTalentArenaRing);
            Assert.AreEqual(0, fighter.Character.TalentSurrender);
        }

        [TestMethod]
        [DataRow(false, true)]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(true, true)]
        public async Task ADisconnectDuringAChannelChangeCountsOnlyAStandingFighter(bool saved, bool falls)
        {
            await TheBoutIsOpenAsync();
            var fighter = FirstOf(ArenaTeamType.Zenas);
            World.Inject(new Channel { ClientName = "world", Host = "127.0.0.1", Port = 1337 });
            World.Freeze<Mock<IAuthHub>>().Setup(h => h.ReserveChannelChangeAsync(fighter.Account.Name, It.IsAny<List<long>>(),
                fighter.SessionId, It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<Guid>())).ReturnsAsync(2);
            var attempts = new List<int>();
            var saving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var finish = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            async Task<bool> RecordSaveAsync(int extra)
            {
                attempts.Add(fighter.Character.TalentSurrender + extra);
                if (attempts.Count > 1)
                {
                    return true;
                }

                if (falls)
                {
                    await TheFirstOf_IsKnockedOutAsync(ArenaTeamType.Zenas);
                }

                saving.SetResult();
                return await finish.Task;
            }

            _save.Setup(s => s.SaveWithSurrenderAsync(fighter, It.IsAny<CharacterDto>())).Returns(() => RecordSaveAsync(1));
            _save.Setup(s => s.SaveAsync(fighter)).Returns(() => RecordSaveAsync(0));

            // The disconnect must wait for the fate of the move before counting a surrender.
            var channels = World.Create<GameObject.Services.ChannelService.ChannelService>();
            var moving = _arena.Executor.RunAsync(() => channels.MoveToMapAsync(fighter,
                new ChannelInfo { Id = 2, Host = "127.0.0.1", Port = 1338 }, ItModeType.ShipToAct4, 1, 2, 2));
            await saving.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var closing = fighter.OnDisconnectedAsync();
            Assert.IsFalse(closing.IsCompleted);
            finish.SetResult(saved);
            await Task.WhenAll(moving, closing).WaitAsync(TimeSpan.FromSeconds(5));

            CollectionAssert.AreEqual(saved ? new[] { 1 } : new[] { 1, falls ? 0 : 1 }, attempts);
        }

        [TestMethod]
        public async Task AFighterWhoDisconnectsHasSurrenderedBeforeBeingSaved()
        {
            await new Spec("A fighter who disconnects during the match has the surrender counted by the time they are saved")
                .GivenAsync(TheMatchIsMadeAsync)
                .WhenAsync(TheFirstOf_DisconnectsAsync, ArenaTeamType.Zenas)
                .Then(TheFirstOf_ShouldHaveSurrendered, ArenaTeamType.Zenas)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFighterWhoLeftKeepsTheTeamOfTheirNextMatch()
        {
            await new Spec("The end of a match a fighter left leaves them in the match they have joined since")
                .GivenAsync(TheMatchIsMadeAsync)
                .AndAsync(TheFirstOf_LeavesAsync, ArenaTeamType.Zenas)
                .And(TheLeaverIsFightingAnotherMatch)
                .WhenAsync(TheMatchEndsAsync)
                .Then(TheLeaverShouldStillBeFighting)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFighterGoesBackToWhereTheyRegistered()
        {
            await new Spec("After the match a fighter goes back to the arena spot they registered from")
                .GivenAsync(TheMatchIsMadeAsync)
                .WhenAsync(TheFirstOf_IsSentBackAsync, ArenaTeamType.Zenas)
                .Then(TheFirstOf_ShouldBeBackInTheArena, ArenaTeamType.Zenas)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFighterInTheRingCallsTheNextTeammate()
        {
            await TheBoutIsOpenAsync();
            var caller = FirstOf(ArenaTeamType.Zenas);
            var called = Bench(ArenaTeamType.Zenas)[0];

            await _service.CallAsync(caller, 0);

            Assert.IsTrue(Broadcast().OfType<EffectPacket>().Any(e => e.Id == 4432 && e.VisualEntityId == caller.Character.CharacterId));
            var told = called.LastPackets.OfType<MsgiPacket>().Last();
            Assert.AreEqual(Game18NConstString.CalledByAnotherParticipant, told.Message);
            Assert.AreEqual(3, Convert.ToInt32(told.Game18NArguments[0]));
        }

        [TestMethod]
        public async Task AFighterOnTheBenchCannotCall()
        {
            await TheBoutIsOpenAsync();
            var bench = Bench(ArenaTeamType.Zenas);

            await _service.CallAsync(bench[0], 0);

            Assert.IsFalse(Broadcast().OfType<EffectPacket>().Any(e => e.Id == 4432));
            Assert.IsFalse(bench[1].LastPackets.OfType<MsgiPacket>().Any(m => m.Message == Game18NConstString.CalledByAnotherParticipant));
        }

        [TestMethod]
        public async Task ACalledTeammateJoinsTheRingOnceTheDelayIsOver()
        {
            await TheBoutIsOpenAsync();
            var called = Bench(ArenaTeamType.Zenas)[0];
            await _service.CallAsync(FirstOf(ArenaTeamType.Zenas), 0);

            World.Clock.AdvanceSeconds(1);
            await Host.TickAsync(_run.NotNull());
            Assert.IsFalse(called.Character.InTalentArenaRing);

            World.Clock.AdvanceSeconds(3);
            await Host.TickAsync(_run.NotNull());

            Assert.IsTrue(called.Character.InTalentArenaRing);
            var arrival = Broadcast().OfType<TaTPacket>().Single();
            Assert.AreEqual(called.Character.CharacterId, arrival.CharacterId);
            Assert.AreEqual(30, arrival.Seconds);
            Assert.AreEqual(TaStType.Nothing, called.LastPackets.OfType<TaStPacket>().Last().Type);
        }

        [TestMethod]
        public async Task ACallEndsAfterThirtySecondsAndSendsTheTeammateBackToTheBench()
        {
            await TheBoutIsOpenAsync();
            var called = Bench(ArenaTeamType.Zenas)[0];
            await _service.CallAsync(FirstOf(ArenaTeamType.Zenas), 0);
            World.Clock.AdvanceSeconds(4);
            await Host.TickAsync(_run.NotNull());

            World.Clock.AdvanceSeconds(30);
            await Host.TickAsync(_run.NotNull());

            Assert.IsFalse(called.Character.InTalentArenaRing);
            Assert.AreEqual(TaStType.Watch, called.LastPackets.OfType<TaStPacket>().Last().Type);
        }

        [TestMethod]
        public async Task ACalledTeammateWhoFallsOnlyEndsTheCall()
        {
            await TheBoutIsOpenAsync();
            var called = Bench(ArenaTeamType.Zenas)[0];
            await _service.CallAsync(FirstOf(ArenaTeamType.Zenas), 0);
            World.Clock.AdvanceSeconds(4);
            await Host.TickAsync(_run.NotNull());

            called.Character.Hp = 0;
            called.Character.IsAlive = false;
            await Host.PlayerDownAsync(_run.NotNull(), called.Character);

            Assert.IsFalse(called.Character.InTalentArenaRing);
            Assert.IsFalse(Broadcast().OfType<Msgi2Packet>().Any(p => p.Message == Game18NConstString.PlayerHasDefeteadPlayerX));
        }

        [TestMethod]
        public async Task AFallenFighterIsShownStandingUpOnceTheirFallIsOver()
        {
            await TheBoutIsOpenAsync();
            var fallen = FirstOf(ArenaTeamType.Zenas);

            await TheFirstOf_IsKnockedOutAsync(ArenaTeamType.Zenas);
            World.Clock.AdvanceSeconds(1);
            await Host.TickAsync(_run.NotNull());
            Assert.AreEqual(0, TimesShownStandingUp(fallen));

            World.Clock.AdvanceSeconds(1);
            await Host.TickAsync(_run.NotNull());
            await Host.TickAsync(_run.NotNull());
            Assert.AreEqual(1, TimesShownStandingUp(fallen));
        }

        [TestMethod]
        public async Task AFighterTakenHomeDuringTheirFallIsShownStandingUpThere()
        {
            await TheBoutIsOpenAsync();
            var fallen = FirstOf(ArenaTeamType.Zenas);
            await TheFirstOf_IsKnockedOutAsync(ArenaTeamType.Zenas);

            await Host.ReturnAsync(fallen);

            Assert.AreEqual(1, fallen.LastPackets.OfType<RevivePacket>().Count(p => p.VisualId == fallen.Character.CharacterId));
        }

        private int TimesShownStandingUp(ClientSession fighter) =>
            Broadcast().OfType<RevivePacket>().Count(p => p.VisualId == fighter.Character.CharacterId);

        [TestMethod]
        public async Task AHelperWhoseTurnComesCannotBeHitBeforeTheNextBoutOpens()
        {
            await TheBoutIsOpenAsync();
            var caller = FirstOf(ArenaTeamType.Zenas);
            var called = Bench(ArenaTeamType.Zenas)[0];
            await _service.CallAsync(caller, 0);
            World.Clock.AdvanceSeconds(4);
            await Host.TickAsync(_run.NotNull());
            await Host.PlayerDownAsync(_run.NotNull(), caller.Character);

            Host.CallFighters(_run.NotNull(), _arena);

            Assert.IsFalse(called.Character.InTalentArenaRing);
        }

        [TestMethod]
        public async Task ASpectatorIsTakenToTheStandsAndShownTheFighters()
        {
            await TheMatchIsMadeAsync();
            await TheFightersAreCalledAsync();
            var spectator = await ASpectatorInTheArenaAsync();

            await _service.WatchAsync(spectator, (string?)null);
            await FlushAsync();

            _mapChange.Verify(m => m.ChangeMapInstanceAsync(spectator, _arena.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);
            var shown = spectator.LastPackets.OfType<TaFcPacket>().ToList();
            Assert.AreEqual(FirstOf(ArenaTeamType.Zenas).Character.CharacterId,
                shown.Single(p => p.Side == ArenaSideType.Own).CharacterId);
            Assert.AreEqual(FirstOf(ArenaTeamType.Erenia).Character.CharacterId,
                shown.Single(p => p.Side == ArenaSideType.Opponent).CharacterId);
        }

        [TestMethod]
        public async Task ASpectatorSeesTheOrderTilesTheFightersSee()
        {
            await TheMatchIsMadeAsync();
            var spectator = await ASpectatorInTheArenaAsync();

            await _service.WatchAsync(spectator, (string?)null);

            var tiles = TilesShownTo(Side(ArenaTeamType.Zenas)[0]);
            Assert.AreEqual(6, tiles.Count);
            CollectionAssert.AreEqual(tiles, TilesShownTo(spectator));
        }

        private static List<(ushort, ushort, ushort)> TilesShownTo(ClientSession session) =>
            session.LastPackets.OfType<GroundEffectPacket>().Select(p => (p.Effect, p.MapX, p.MapY)).ToList();

        [TestMethod]
        public async Task WatchingAFighterNotInAnyMatchIsRefused()
        {
            await TheMatchIsMadeAsync();
            var spectator = await ASpectatorInTheArenaAsync();

            await _service.WatchAsync(spectator, "nobody");

            Assert.AreEqual(Game18NConstString.OpponentNotInBattle, spectator.LastPackets.OfType<MsgiPacket>().Last().Message);
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(spectator, It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()), Times.Never);
        }

        [TestMethod]
        public async Task WatchingAFighterByNameFindsTheirMatch()
        {
            await TheMatchIsMadeAsync();
            var spectator = await ASpectatorInTheArenaAsync();

            await _service.WatchAsync(spectator, FirstOf(ArenaTeamType.Erenia).Character.Name);
            await FlushAsync();

            _mapChange.Verify(m => m.ChangeMapInstanceAsync(spectator, _arena.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);
        }

        [TestMethod]
        public async Task WatchingWithNoMatchRunningIsRefused()
        {
            var spectator = await ASpectatorInTheArenaAsync();

            await _service.WatchAsync(spectator, (string?)null);

            Assert.AreEqual(Game18NConstString.NoBattleCurrently, spectator.LastPackets.OfType<MsgiPacket>().Last().Message);
        }

        [TestMethod]
        public async Task AMastersMatchSpendsOneTicketPerFighter()
        {
            await TheMastersMatchIsMadeAsync();

            Assert.IsTrue(_players.All(p => p.Character.MasterTicket == 1));
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), _arena.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()),
                Times.Exactly(6));
        }

        [TestMethod]
        public async Task ATalentsMatchSpendsNoTicket()
        {
            foreach (var session in _players)
            {
                session.Character.MasterTicket = 2;
            }

            await TheMatchIsMadeAsync();

            Assert.IsTrue(_players.All(p => p.Character.MasterTicket == 2));
        }

        [TestMethod]
        public async Task WatchingAnArenaFindsOnlyItsOwnMatches()
        {
            await TheMastersMatchIsMadeAsync();
            var spectator = await ASpectatorInTheArenaAsync();

            await _service.WatchAsync(spectator, ArenaKind.Talents);

            Assert.AreEqual(Game18NConstString.NoBattleCurrently, spectator.LastPackets.OfType<MsgiPacket>().Last().Message);

            await _service.WatchAsync(spectator, ArenaKind.Masters);
            await FlushAsync();

            _mapChange.Verify(m => m.ChangeMapInstanceAsync(spectator, _arena.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()), Times.Once);
        }

        [TestMethod]
        public async Task SomeoneOutsideTheArenaCannotWatch()
        {
            await TheMatchIsMadeAsync();
            var spectator = await ASpectatorInTheArenaAsync();
            _arena.MapInstanceType = MapInstanceType.BaseMapInstance;

            await _service.WatchAsync(spectator, (string?)null);

            Assert.IsFalse(spectator.LastPackets.OfType<MsgiPacket>().Any());
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(spectator, It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()), Times.Never);
        }

        [TestMethod]
        public async Task ARegisteredPlayerCannotWatch()
        {
            Assert.IsTrue(_service.TryStart());
            await _service.RegisterAsync(_players[0], null);

            await _service.WatchAsync(_players[0], (string?)null);

            Assert.AreEqual(Game18NConstString.CanNotWatchWhileRegistered, _players[0].LastPackets.OfType<MsgiPacket>().Last().Message);
        }

        [TestMethod]
        public async Task ABoutThatRunsOutOfTimeBenchesBothFightersWithoutAWin()
        {
            await TheBoutIsOpenAsync();
            var zenas = FirstOf(ArenaTeamType.Zenas);
            var erenia = FirstOf(ArenaTeamType.Erenia);

            Host.EndBout(_run.NotNull(), _arena);
            await FlushAsync();
            await TheMatchEndsAsync();

            Assert.IsFalse(zenas.Character.InTalentArenaRing);
            Assert.IsFalse(erenia.Character.InTalentArenaRing);
            var result = zenas.LastPackets.OfType<TaFPacket>().Single();
            Assert.AreEqual(0, result.Won, "a bout nobody lost gives nobody the win");
            Assert.AreEqual(0, result.OpponentWon);
            Assert.AreEqual(2, result.LivesLeft);
            Assert.AreEqual(2, result.OpponentLivesLeft);
            Assert.IsFalse(Broadcast().OfType<Msgi2Packet>().Any(p => p.Message == Game18NConstString.PlayerHasDefeteadPlayerX));
        }

        [TestMethod]
        public async Task TheResultShowsTheCallsEachSideHasLeft()
        {
            await TheBoutIsOpenAsync();
            var zenas = FirstOf(ArenaTeamType.Zenas);
            await _service.CallAsync(zenas, 0);

            Host.EndBout(_run.NotNull(), _arena);
            await FlushAsync();
            await TheMatchEndsAsync();

            var result = zenas.LastPackets.OfType<TaFPacket>().Single();
            Assert.AreEqual(TalentArenaRules.CallsPerTeam - 1, result.CallsLeft);
            Assert.AreEqual(TalentArenaRules.CallsPerTeam, result.OpponentCallsLeft);
        }

        [TestMethod]
        public async Task ASpectatorArrivingDuringABoutIsShownTheTimeLeft()
        {
            await TheBoutIsOpenAsync();
            await Host.CountdownAsync(_run.NotNull(), _arena, TimeSpan.FromSeconds(60));
            var spectator = await ASpectatorInTheArenaAsync();

            await _service.WatchAsync(spectator, (string?)null);
            await FlushAsync();

            Assert.AreEqual(60, spectator.LastPackets.OfType<TaMPacket>().Single(p => p.Type == TaWindowMode.Clock).TimeRemaining);
        }

        [TestMethod]
        public async Task ASpectatorIsToldWhenAFighterIsBenched()
        {
            await TheBoutIsOpenAsync();
            var spectator = await ASpectatorInTheArenaAsync();
            await _service.WatchAsync(spectator, (string?)null);
            await FlushAsync();
            World.SessionRegistry.UpdateCharacter(spectator.ConnectedChannel.Id, spectator.Character.CharacterId, _arena.MapInstanceId);
            var loser = FirstOf(ArenaTeamType.Zenas);

            await TheFirstOf_IsKnockedOutAsync(ArenaTeamType.Zenas);

            Assert.AreEqual(loser.Character.CharacterId, spectator.LastPackets.OfType<TawDPacket>().Single().CharacterId);
            Assert.IsFalse(loser.LastPackets.OfType<TawDPacket>().Any(), "only spectators are sent the spectator list");
        }

        [TestMethod]
        public async Task ASpectatorLeavingGoesBackToTheirSpotInTheStands()
        {
            await TheBoutIsOpenAsync();
            var spectator = await ASpectatorInTheArenaAsync();
            spectator.Character.PositionX = 17;
            spectator.Character.PositionY = 23;
            await _service.WatchAsync(spectator, (string?)null);
            await FlushAsync();

            await Host.ReturnAsync(spectator);

            Assert.IsTrue(spectator.LastPackets.OfType<TawSvPacket>().Last().IsHidden);
            Assert.IsTrue(spectator.LastPackets.OfType<TeamArenaClosePacket>().Any());
            Assert.AreEqual(TaWindowMode.Close, spectator.LastPackets.OfType<TaMPacket>().Last().Type);
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(spectator, _arena.MapInstanceId, 17, 23), Times.Once);
        }

        [TestMethod]
        public async Task AFighterSentBackWhileDownIsRevived()
        {
            await TheBoutIsOpenAsync();
            var fighter = FirstOf(ArenaTeamType.Zenas);
            fighter.Character.Hp = 0;
            fighter.Character.IsAlive = false;

            await Host.ReturnAsync(fighter);

            Assert.IsTrue(fighter.Character.IsAlive);
            Assert.AreEqual(fighter.Character.MaxHp, fighter.Character.Hp);
            Assert.IsNull(fighter.Character.TalentArenaTeam);
        }

        [TestMethod]
        public async Task AFighterDownWhenTheMatchStartsEntersOnTheirFeet()
        {
            var fallen = _players[0].Character;
            fallen.Hp = 0;
            fallen.IsAlive = false;

            await TheMatchIsMadeAsync();

            Assert.IsTrue(fallen.IsAlive);
            Assert.AreEqual(fallen.MaxHp, fallen.Hp);
        }

        [TestMethod]
        public async Task FightersEnterTheRingWithoutTheBuffsTheyHadBefore()
        {
            foreach (var session in _players)
            {
                await _buffs.ApplyAsync(session.Character, Fortune, new List<BCardDto>(), null);
            }

            await TheMatchIsMadeAsync();

            Assert.IsTrue(_players.All(p => !_buffs.HasBuff(p.Character, Fortune.CardId)));
        }

        [TestMethod]
        public async Task AFighterSentBackLeavesTheirArenaBuffsBehindButKeepsItemBlessings()
        {
            await TheBoutIsOpenAsync();
            var fighter = FirstOf(ArenaTeamType.Zenas);
            await _buffs.ApplyAsync(fighter.Character, Fortune, new List<BCardDto>(), null);
            await _buffs.ApplyStaticAsync(fighter.Character, Shield, new List<BCardDto>(), Duration.FromHours(1));

            await Host.ReturnAsync(fighter);

            Assert.IsFalse(_buffs.HasBuff(fighter.Character, Fortune.CardId));
            Assert.IsTrue(_buffs.HasBuff(fighter.Character, Shield.CardId));
        }

        [TestMethod]
        public async Task ASpectatorLeavingKeepsTheirBuffs()
        {
            await TheBoutIsOpenAsync();
            var spectator = await ASpectatorInTheArenaAsync();
            await _service.WatchAsync(spectator, (string?)null);
            await FlushAsync();
            await _buffs.ApplyAsync(spectator.Character, Fortune, new List<BCardDto>(), null);

            await Host.ReturnAsync(spectator);

            Assert.IsTrue(_buffs.HasBuff(spectator.Character, Fortune.CardId));
        }

        [TestMethod]
        public async Task SomeoneOutsideTheMatchIsSentBackToTheirOwnMap()
        {
            await TheMatchIsMadeAsync();
            var stranger = await ASpectatorInTheArenaAsync();
            stranger.Character.EnteredFrom = new HomeCell(1, 30, 40);

            await Host.ReturnAsync(stranger);

            _mapChange.Verify(m => m.ChangeMapAsync(stranger, (short?)1, (short?)30, (short?)40), Times.Once);
            Assert.IsFalse(stranger.LastPackets.OfType<TeamArenaClosePacket>().Any());
        }

        [TestMethod]
        public async Task AFighterOnTheFirstTileFightsFirst()
        {
            await TheMatchIsMadeAsync();
            var chooser = Side(ArenaTeamType.Zenas)[2];
            var opponent = Side(ArenaTeamType.Erenia)[0];
            await Host.CountdownAsync(_run.NotNull(), _arena, TimeSpan.FromMinutes(1));
            (chooser.Character.PositionX, chooser.Character.PositionY) = (3, 1);

            await Host.TickAsync(_run.NotNull());

            Assert.IsTrue(chooser.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.ChoseSequenceOfPartecipantsOrItWillBeRandom));
            Assert.AreEqual(chooser.Character.CharacterId, chooser.LastPackets.OfType<TaPPacket>().Last().Fighters.NotNull()[0]?.CharacterId);
            Assert.IsTrue(opponent.LastPackets.OfType<TaPPacket>().Last().Fighters.NotNull().All(f => f?.CharacterId == null),
                "the other team saw the choice");

            await TheFightersAreCalledAsync();

            Assert.AreSame(chooser, FirstOf(ArenaTeamType.Zenas));
            Assert.AreEqual(TaStType.Call, chooser.LastPackets.OfType<TaStPacket>().Last().Type);
        }

        [TestMethod]
        public async Task ATeamOfThreeClassesIsStrongAndATeamOfOneClassIsWeak()
        {
            foreach (var session in _players)
            {
                session.Character.Class = CharacterClassType.Archer;
            }

            _players[1].Character.Class = CharacterClassType.Swordsman;
            _players[2].Character.Class = CharacterClassType.Mage;

            await TheMatchIsMadeAsync();

            Assert.IsTrue(_players.Take(3).All(p => _buffs.HasBuff(p.Character, StrongTeam.CardId)));
            Assert.IsTrue(_players.Skip(3).All(p => _buffs.HasBuff(p.Character, WeakTeam.CardId)));

            await _buffs.RemoveAsync(_players[0].Character, StrongTeam.CardId);
            await Host.TickAsync(_run.NotNull());

            Assert.IsTrue(_buffs.HasBuff(_players[0].Character, StrongTeam.CardId));
        }

        [TestMethod]
        public async Task EnteringTakesOneOfTheEntriesOfTheDay()
        {
            await TheMatchIsMadeAsync();

            Assert.IsTrue(_players.All(p => p.Character.TalentEntriesLeft == TalentArenaEntries.PerDay - 1));
        }

        [TestMethod]
        public async Task TeammatesAreToldWhoLeftTheMatch()
        {
            await TheMatchIsMadeAsync();
            var leaver = Side(ArenaTeamType.Zenas)[0];
            var teammate = Side(ArenaTeamType.Zenas)[1];
            var opponent = Side(ArenaTeamType.Erenia)[0];
            leaver.Character.MapInstanceId = Guid.NewGuid();

            await Host.TickAsync(_run.NotNull());

            Assert.AreEqual(1, teammate.LastPackets.OfType<Msgi2Packet>().Count(p => p.Message == Game18NConstString.LeftArenaTeam));
            Assert.IsFalse(opponent.LastPackets.OfType<Msgi2Packet>().Any(p => p.Message == Game18NConstString.LeftArenaTeam));
        }

        [TestMethod]
        public async Task TeammatesAreToldWhenAFallenFighterLeavesTheMatch()
        {
            await TheMatchIsMadeAsync();
            await TheFightersAreCalledAsync();
            var fallen = FirstOf(ArenaTeamType.Zenas);
            var teammate = Side(ArenaTeamType.Zenas).First(p => p != fallen);
            await TheFirstOf_IsKnockedOutAsync(ArenaTeamType.Zenas);
            fallen.Character.MapInstanceId = Guid.NewGuid();

            await Host.TickAsync(_run.NotNull());
            await Host.TickAsync(_run.NotNull());

            var told = teammate.LastPackets.OfType<Msgi2Packet>().Where(p => p.Message == Game18NConstString.LeftArenaTeam).ToList();
            Assert.AreEqual(1, told.Count);
            Assert.AreEqual(0, fallen.Character.TalentSurrender);
        }

        [TestMethod]
        public async Task AFighterWhoCouldNotGetInKeepsTheirEntry()
        {
            var shutOut = _players[0];
            _mapChange.Setup(m => m.ChangeMapInstanceAsync(shutOut, It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()))
                .Returns(() =>
                {
                    shutOut.Character.MapInstanceId = Guid.NewGuid();
                    return Task.CompletedTask;
                });

            Assert.IsTrue(_service.TryStart());
            foreach (var session in _players)
            {
                await _service.RegisterAsync(session, null);
            }

            for (var i = 0; i < 300 && _run == null; i++)
            {
                World.Clock.AdvanceSeconds(1);
                await Task.Delay(10);
            }

            await UntilAsync(() => _players.Skip(1).All(p => p.LastPackets.OfType<SayiPacket>()
                .Any(s => s.Message is Game18NConstString.Zenas or Game18NConstString.Erenia)));

            Assert.AreEqual(TalentArenaEntries.PerDay, shutOut.Character.TalentEntriesLeft);
            Assert.IsFalse(_buffs.HasBuff(shutOut.Character, WeakTeam.CardId));
            Assert.IsTrue(_players.Skip(1).All(p => p.Character.TalentEntriesLeft == TalentArenaEntries.PerDay - 1));
        }

        [TestMethod]
        public async Task ASpectatorSeesHowTheMatchEnded()
        {
            await TheBoutIsOpenAsync();
            var spectator = await ASpectatorInTheArenaAsync();
            await _service.WatchAsync(spectator, (string?)null);
            await FlushAsync();

            await Host.EndedAsync(_run.NotNull(), EndStateType.Success);

            Assert.AreEqual(ArenaTeamType.Zenas, spectator.LastPackets.OfType<TaFPacket>().Single().TeamType);
        }

        private async Task TheBoutIsOpenAsync()
        {
            await TheMatchIsMadeAsync();
            await TheFightersAreCalledAsync();
            Host.OpenBout(_run.NotNull(), _arena);
        }

        private List<ClientSession> Bench(ArenaTeamType team) =>
            Side(team).OrderBy(Place).Skip(1).ToList();

        private async Task<ClientSession> ASpectatorInTheArenaAsync()
        {
            _arena.MapInstanceType = MapInstanceType.BaseMapInstance;
            var session = await World.CreateSessionAsync();
            _arena.MapInstanceType = MapInstanceType.ArenaInstance;
            session.Character.MapInstance = _arena;
            session.Character.MapInstanceId = _arena.MapInstanceId;
            return session;
        }

        private void TheFirstPlayerHasAPetAndAPartnerInTheTeam()
        {
            var owner = _players[0].Character;
            foreach (var mate in new[] { TestMates.Pet(owner.CharacterId), TestMates.Partner(owner.CharacterId) })
            {
                owner.Mates[mate.MateTransportId] = mate;
            }
        }

        private void NoMateOfTheFirstPlayerShouldBeInTheTeam() =>
            Assert.IsTrue(_players[0].Character.Mates.Values.All(m => !m.IsTeamMember));

        private async Task TheMatchIsMadeAsync()
        {
            Assert.IsTrue(_service.TryStart());
            foreach (var session in _players)
            {
                await _service.RegisterAsync(session, null);
            }

            for (var i = 0; i < 300 && _run == null; i++)
            {
                World.Clock.AdvanceSeconds(1);
                await Task.Delay(10);
            }

            await UntilAsync(() => _players.All(p => p.LastPackets.OfType<SayiPacket>()
                .Any(s => s.Message is Game18NConstString.Zenas or Game18NConstString.Erenia)));
        }

        private async Task TheMastersMatchIsMadeAsync()
        {
            Assert.IsTrue(_service.TryStartMasters());
            foreach (var party in new[] { _players.Take(3), _players.Skip(3) })
            {
                var group = new Group(GroupType.Group, World.SessionGroupFactory);
                foreach (var member in party)
                {
                    member.Character.MasterArenaResetAt = World.Clock.GetCurrentInstant();
                    member.Character.MasterTicket = 2;
                    member.Character.JoinGroup(group);
                }
            }

            await _service.RegisterMastersAsync(_players[0]);
            await _service.RegisterMastersAsync(_players[3]);

            for (var i = 0; i < 300 && _run == null; i++)
            {
                World.Clock.AdvanceSeconds(1);
                await Task.Delay(10);
            }

            await UntilAsync(() => _players.All(p => p.LastPackets.OfType<SayiPacket>()
                .Any(s => s.Message is Game18NConstString.Zenas or Game18NConstString.Erenia)));
        }

        private IInstanceRunHost Host => _run.NotNull().Host;

        private List<ClientSession> Side(ArenaTeamType team) =>
            _players.Where(p => p.Character.TalentArenaTeam == team).ToList();

        // Nobody has a place before the first bout.
        private static byte Place(ClientSession fighter) => fighter.LastPackets.OfType<TaPnPacket>().LastOrDefault()?.Position ?? 0;

        private ClientSession FirstOf(ArenaTeamType team) =>
            Side(team).OrderBy(Place).First();

        private async Task TheFightersAreCalledAsync()
        {
            Assert.IsTrue(Host.CallFighters(_run.NotNull(), _arena));
            await FlushAsync();
        }

        private async Task FlushAsync()
        {
            await _run.NotNull().RunHostAsync(() => Task.CompletedTask);
            await Task.Delay(50);
        }

        private async Task TheFirstOf_IsKnockedOutAsync(ArenaTeamType team)
        {
            var fighter = FirstOf(team).Character;
            fighter.Hp = 0;
            fighter.IsAlive = false;
            await Host.PlayerDownAsync(_run.NotNull(), fighter);
        }

        private async Task EveryZenasFighterIsKnockedOutAsync()
        {
            for (var bout = 0; bout < 3; bout++)
            {
                Assert.IsTrue(Host.CallFighters(_run.NotNull(), _arena));
                await FlushAsync();
                var fighter = Side(ArenaTeamType.Zenas).OrderBy(Place).ElementAt(bout);
                fighter.Character.Hp = 0;
                fighter.Character.IsAlive = false;
                await Host.PlayerDownAsync(_run.NotNull(), fighter.Character);
            }
        }

        private Task TheMatchEndsAsync() => Host.EndedAsync(_run.NotNull(), EndStateType.Success);

        private Task TheFirstOf_LeavesAsync(ArenaTeamType team)
        {
            var leaver = FirstOf(team);
            _leaver = leaver;
            World.SessionRegistry.UpdateCharacter(leaver.ConnectedChannel.Id, leaver.Character.CharacterId, Guid.NewGuid());
            leaver.Character.MapInstanceId = Guid.NewGuid();
            return Host.TickAsync(_run.NotNull());
        }

        private ClientSession? _leaver;

        private async Task<ClientSession> ChangingChannelAsync()
        {
            var fighter = FirstOf(ArenaTeamType.Zenas);
            await fighter.Departure.StartAsync(SessionPacketLock.DisconnectTimeout);
            await World.Create<TalentArenaDisconnectHandler>().HandleDisconnectAsync(fighter);
            Assert.AreEqual(0, fighter.Character.TalentSurrender);
            return fighter;
        }

        private Task TheFirstOf_DisconnectsAsync(ArenaTeamType team)
        {
            _leaver = FirstOf(team);
            _leaver.Life.TryFire(SessionTrigger.Close);
            return World.Create<TalentArenaDisconnectHandler>().HandleDisconnectAsync(_leaver);
        }

        private void TheLeaverIsFightingAnotherMatch()
        {
            var leaver = _leaver.NotNull().Character;
            leaver.TalentArenaTeam = ArenaTeamType.Erenia;
            leaver.InTalentArenaRing = true;
        }

        private void TheLeaverShouldStillBeFighting()
        {
            var leaver = _leaver.NotNull().Character;
            Assert.AreEqual(ArenaTeamType.Erenia, leaver.TalentArenaTeam);
            Assert.IsTrue(leaver.InTalentArenaRing);
            Assert.AreEqual(1, leaver.TalentSurrender);
        }

        private Task TheFirstOf_IsSentBackAsync(ArenaTeamType team)
        {
            _leaver = FirstOf(team);
            return Host.ReturnAsync(_leaver);
        }

        private void _PlayersShouldFightFor_(int count, ArenaTeamType team) => Assert.AreEqual(count, Side(team).Count);

        private Task TheRingIsClosedAsync() => _run.NotNull().Host.ClosedAsync(_run.NotNull());

        private void NoMatchShouldBeRunning() => Assert.AreEqual(0, _catalog.Running(null).Count);

        private void EveryoneShouldHaveBeenTakenIntoTheRing() =>
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), _arena.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()),
                Times.Exactly(6));

        private void EveryoneShouldBeToldTheirSide()
        {
            foreach (var player in _players)
            {
                var told = player.LastPackets.OfType<SayiPacket>().Last(s => s.Message is Game18NConstString.Zenas or Game18NConstString.Erenia);
                Assert.AreEqual(player.Character.TalentArenaTeam == ArenaTeamType.Zenas ? Game18NConstString.Zenas : Game18NConstString.Erenia,
                    told.Message);
            }
        }

        private void TheFirstOfEachSideShouldBeAbleToCall()
        {
            foreach (var team in new[] { ArenaTeamType.Zenas, ArenaTeamType.Erenia })
            {
                foreach (var player in Side(team))
                {
                    var expected = player == FirstOf(team) ? TaStType.Call : TaStType.Watch;
                    Assert.AreEqual(expected, player.LastPackets.OfType<TaStPacket>().Last().Type);
                }
            }
        }

        private IEnumerable<IPacket> Broadcast() =>
            _ring.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        private void TheRingShouldHearAKnockOut() =>
            Assert.IsTrue(Broadcast().OfType<Msgi2Packet>().Any(p => p.Message == Game18NConstString.PlayerHasDefeteadPlayerX));

        private void TheFirstOf_ShouldBeUpAgain(ArenaTeamType team)
        {
            var fighter = FirstOf(team).Character;
            Assert.IsTrue(fighter.IsAlive);
            Assert.AreEqual(fighter.MaxHp, fighter.Hp);
            Assert.IsFalse(fighter.InTalentArenaRing);
        }

        private void _ShouldSeeTheResult_(ArenaTeamType team, ArenaResultType result)
        {
            foreach (var player in Side(team))
            {
                Assert.AreEqual(result, player.LastPackets.OfType<TaFPacket>().Single().Result);
            }
        }

        private void _ShouldHaveWon_Lost_(ArenaTeamType team, int won, int lost)
        {
            foreach (var player in Side(team))
            {
                Assert.AreEqual(won, player.Character.TalentWin);
                Assert.AreEqual(lost, player.Character.TalentLose);
            }
        }

        private void _ShouldHold_Of_(ArenaTeamType team, short amount, short vNum)
        {
            foreach (var player in Side(team))
            {
                Assert.AreEqual(amount, (short)player.Character.Inventory.Values
                    .Where(i => i.ItemInstance.ItemVNum == vNum).Sum(i => i.ItemInstance.Amount));
            }
        }

        private void _ShouldHaveEarned_Reputation(ArenaTeamType team, long amount)
        {
            foreach (var player in Side(team))
            {
                Assert.AreEqual(amount, player.Character.Reputation);
            }
        }

        private void TheFirstOf_ShouldHaveSurrendered(ArenaTeamType team)
        {
            var leaver = _leaver.NotNull().Character;
            Assert.AreEqual(1, leaver.TalentSurrender);
            Assert.IsNull(leaver.TalentArenaTeam);
        }

        private void TheFirstOf_ShouldBeBackInTheArena(ArenaTeamType team)
        {
            var session = _leaver.NotNull();
            Assert.IsNull(session.Character.TalentArenaTeam);
            Assert.IsTrue(session.LastPackets.OfType<TeamArenaClosePacket>().Any());
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(session, _arena.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()),
                Times.Exactly(2));
        }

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
