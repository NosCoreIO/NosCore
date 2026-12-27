//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Data.Enumerations.Battle;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.RainbowBattle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.RainbowBattle;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using Wolverine;
using NosCore.GameObject.Services.RainbowBattleService;
using GuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;
using RainbowBattle = NosCore.GameObject.Services.RainbowBattleService.RainbowBattleService;

namespace NosCore.GameObject.Tests.Services.RainbowBattleService
{
    [TestClass]
    public class RainbowBattleRunTests
    {
        private const short GiftVNum = 1012;
        private const short ConsolationVNum = 1013;

        private TestWorld World;
        private RainbowBattle _service;
        private RainbowBattleFieldService _field;
        private Mock<IMapChangeService> _mapChange;
        private Mock<IMessageBus> _bus;
        private readonly Mock<ISessionGroup> _room = new();
        private MapInstance _map;
        private ClientSession _red;
        private ClientSession _blue;
        private ClientSession _blueMate;
        private ScriptedInstanceRun? _run;
        private NpcComponentBundle _crystal;
        private bool _takenOver;

        private sealed class OneRoomBattle : InstanceScript
        {
            public OneRoomBattle()
            {
                var built = InstanceDefinitionBuilder.Named(0, RainbowBattle.Script, RainbowBattle.Script)
                    .WithRoom(TestWorld.TestMapId, out _)
                    .Build();
                Definition = built with
                {
                    LevelMinimum = 1,
                    TeamSizeMinimum = 2,
                    TeamSizeMaximum = 30,
                    GiftItems = [new InstanceGift(GiftVNum, 3)],
                    ConsolationItems = [new InstanceGift(ConsolationVNum, 1)],
                    Reputation = 1000,
                    ConsolationReputation = 500,
                };
            }
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            _map = World.GetBaseMap(TestWorld.TestMapId);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _bus = World.Freeze<Mock<IMessageBus>>();
            var scripts = World.Freeze<Mock<IScriptedInstanceService>>();
            var script = new OneRoomBattle();
            scripts.Setup(s => s.LoadScriptAsync(RainbowBattle.Script)).ReturnsAsync(script);
            scripts.Setup(s => s.InstantiateAsync(script, MapInstanceType.RainbowBattleInstance, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) =>
                {
                    _run = World.CreateInstanceRun(
                        host,
                        logic,
                        new Dictionary<int, MapInstance> { [logic.Definition.Rooms[0].Key] = _map });
                    return _run;
                });
            scripts.Setup(s => s.GetRun(It.IsAny<Guid>())).Returns(() => _run);
            World.UseReal<IRainbowBattleRunHostProvider, RainbowBattleRunHostProvider>();
            World.UseReal<IRainbowBattleFieldService, RainbowBattleFieldService>();
            _service = World.Create<RainbowBattle>();
            _field = World.Create<RainbowBattleFieldService>();

            _red = await PlayerOfLevelAsync(60);
            _blue = await PlayerOfLevelAsync(50);
            _blueMate = await PlayerOfLevelAsync(40);
            _map.Sessions = _room.Object;
            _crystal = _map.PlaceNpc(new NpcMonsterDto { NpcMonsterVNum = 922, Role = MonsterRole.LargeRainbowCrystal, MaxHp = 10 }, 1, 1);
        }

        [TestMethod]
        public async Task TheStrongestGoesRedAndTheOthersBlue()
        {
            await new Spec("The battle deals the strongest player to red and the next two to blue, and tells each their team")
                .WhenAsync(TheBattleStartsAsync)
                .Then(_Should_BeOnTheTeam_, _red, RainbowBattleTeamType.Red)
                .And(_Should_BeOnTheTeam_, _blue, RainbowBattleTeamType.Blue)
                .And(_Should_BeOnTheTeam_, _blueMate, RainbowBattleTeamType.Blue)
                .And(_ShouldBeTold_, _red, Game18NConstString.InRedTeam)
                .And(_ShouldBeTold_, _blue, Game18NConstString.InBlueTeam)
                .And(EveryoneShouldHaveBeenTakenIntoTheBattle)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerLeavingWhileTheOthersAreTakenInDoesNotStopTheBattle()
        {
            await new Spec("A player who leaves while the others are taken in does not stop the battle for them")
                .Given(_LeavesAs_IsTakenIn, _blue, _red)
                .WhenAsync(TheBattleStartsAsync)
                .Then(_ShouldBeTold_, _red, Game18NConstString.InRedTeam)
                .And(_ShouldBeTold_, _blueMate, Game18NConstString.InBlueTeam)
                .ExecuteAsync();
        }

        private void _LeavesAs_IsTakenIn(ClientSession leaver, ClientSession taken) => _mapChange
            .Setup(s => s.ChangeMapInstanceAsync(taken, _map.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()))
            .Callback(leaver.ClearPlayerEntity)
            .Returns(Task.CompletedTask);

        [TestMethod]
        public async Task APlayerWhoFallsWhileTheOthersAreTakenInStaysOut()
        {
            await new Spec("A player who falls before their turn to be taken in is on no team, and their teammates do not see them listed")
                .Given(_FallsAs_IsTakenIn, _blue, _red)
                .WhenAsync(TheBattleStartsAsync)
                .Then(_ShouldHaveNoTeam, _blue)
                .And(_ShouldSeeOnlyThemselvesListed, _blueMate)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoCannotBeMovedIsOnNoTeam()
        {
            await new Spec("A player whose move to the battle does not happen is on no team, and their teammates do not see them listed")
                .Given(_StandsOnAMapTheyCannotLeave, _blue)
                .WhenAsync(TheBattleStartsAsync)
                .Then(_ShouldHaveNoTeam, _blue)
                .And(_ShouldSeeOnlyThemselvesListed, _blueMate)
                .ExecuteAsync();
        }

        private void _StandsOnAMapTheyCannotLeave(ClientSession session) =>
            session.Character.MapInstance = World.GetBaseMap(TestWorld.ShopMapId);

        private void _FallsAs_IsTakenIn(ClientSession fallen, ClientSession taken) => _mapChange
            .Setup(s => s.ChangeMapInstanceAsync(taken, _map.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()))
            .Callback(() => fallen.Character.IsAlive = false)
            .Returns(Task.CompletedTask);

        private void _ShouldSeeOnlyThemselvesListed(ClientSession session) =>
            CollectionAssert.AreEqual(new[] { session.Character.CharacterId },
                session.LastPackets.OfType<FbtMembersPacket>().Last().CharacterIds.ToArray());

        [TestMethod]
        public async Task TheResultIsRecordedWhenAPrizeCannotBeGiven()
        {
            await new Spec("A battle whose prizes cannot be given still counts for the players' families")
                .Given(PrizesCannotBeGiven)
                .AndAsync(TheBattleStartsAsync)
                .WhenAsync(TheBattleEndsWithAFailureAsync)
                .Then(TheEndShouldBePublished)
                .ExecuteAsync();
        }

        private void PrizesCannotBeGiven()
        {
            World.Freeze<Mock<IItemDeliveryService>>()
                .Setup(d => d.GiveAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<IItemInstance>()))
                .ThrowsAsync(new TimeoutException());
            World.UseReal<IRainbowBattleRunHostProvider, RainbowBattleRunHostProvider>();
            _service = World.Create<RainbowBattle>();
        }

        private Task TheBattleEndsWithAFailureAsync() =>
            Assert.ThrowsExactlyAsync<AggregateException>(() => TheBattleEnds_Async(EndStateType.Success));

        [TestMethod]
        public async Task CapturingACrystalTellsTheEnemyAndCountsIt()
        {
            await new Spec("A crystal held long enough goes to the team, the enemy is told, and the scores show it")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(TheCrystalIsPlacedAsync)
                .WhenAsync(_CapturesTheCrystalAsync, _red)
                .ThenAsync(_ShouldEventuallyBeTold_, _blue, Game18NConstString.EnemyHasCapturedTheFlagX)
                .And(_ShouldSeeTheTeamHold_LargeCrystals, _red, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RetakingACrystalSaysItWasTakenFromTheEnemy()
        {
            await new Spec("Taking back a crystal the other team held tells them it was captured from them")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(TheCrystalIsPlacedAsync)
                .AndAsync(_CapturesTheCrystalAsync, _red)
                .AndAsync(_ShouldEventuallyBeTold_, _blue, Game18NConstString.EnemyHasCapturedTheFlagX)
                .WhenAsync(_CapturesTheCrystalAsync, _blue)
                .ThenAsync(_ShouldEventuallyBeTold_, _red, Game18NConstString.FlagCapturedByEnemies)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACaptureCutShortCountsForNothing()
        {
            await new Spec("A capture finished before its bar is full does not take the crystal")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(TheCrystalIsPlacedAsync)
                .WhenAsync(_CapturesTheCrystalTooSoonAsync, _red)
                .ThenAsync(_ShouldNotBeTold_, _blue, Game18NConstString.EnemyHasCapturedTheFlagX)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HeldCrystalsScoreEveryInterval()
        {
            await new Spec("Each scoring interval a team earns the points of the crystals it holds")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(TheCrystalIsPlacedAsync)
                .AndAsync(_CapturesTheCrystalAsync, _red)
                .AndAsync(_ShouldEventuallyBeTold_, _blue, Game18NConstString.EnemyHasCapturedTheFlagX)
                .WhenAsync(AScoringIntervalPassesAsync)
                .Then(TheRoomShouldBeTold_With_, Game18NConstString.RedEarnedPoints, RainbowBattleRules.PointsOf(RainbowCrystalSize.Large))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWinnersGetTheGiftAndTheLosersTheConsolation()
        {
            await new Spec("At the end the team with more points wins the gift, the other gets the consolation, and the result is published")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(TheCrystalIsPlacedAsync)
                .AndAsync(_CapturesTheCrystalAsync, _red)
                .AndAsync(_ShouldEventuallyBeTold_, _blue, Game18NConstString.EnemyHasCapturedTheFlagX)
                .AndAsync(AScoringIntervalPassesAsync)
                .WhenAsync(TheBattleEnds_Async, EndStateType.Success)
                .Then(TheRoomShouldBeTold_, Game18NConstString.RedTeamWon)
                .And(_ShouldBeTold_, _red, Game18NConstString.WonRainbowBattle)
                .And(_ShouldBeTold_, _blue, Game18NConstString.LostRainbowBattle)
                .And(_ShouldHold_Of_, _red, (short)3, GiftVNum)
                .And(_ShouldHold_Of_, _blue, (short)1, ConsolationVNum)
                .And(_ShouldHaveEarned_Reputation, _red, 1000L)
                .And(_ShouldHaveEarned_Reputation, _blue, 500L)
                .And(TheEndShouldBePublished)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBlueTeamWinsWithMorePoints()
        {
            await new Spec("When the blue team scored more, the room is told blue won and only its players get the gift")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(TheCrystalIsPlacedAsync)
                .AndAsync(_CapturesTheCrystalAsync, _blue)
                .AndAsync(_ShouldEventuallyBeTold_, _red, Game18NConstString.EnemyHasCapturedTheFlagX)
                .AndAsync(AScoringIntervalPassesAsync)
                .WhenAsync(TheBattleEnds_Async, EndStateType.Success)
                .Then(TheRoomShouldBeTold_, Game18NConstString.BlueTeamWon)
                .And(_ShouldHold_Of_, _blueMate, (short)3, GiftVNum)
                .And(_ShouldHold_Of_, _red, (short)1, ConsolationVNum)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AScorelessBattleIsADraw()
        {
            await new Spec("A battle where nobody scored is a draw, nobody is told they won or lost")
                .GivenAsync(TheBattleStartsAsync)
                .WhenAsync(TheBattleEnds_Async, EndStateType.Success)
                .Then(TheRoomShouldBeTold_, Game18NConstString.Draw)
                .And(_ShouldNotHaveBeenTold_, _red, Game18NConstString.WonRainbowBattle)
                .And(_ShouldNotHaveBeenTold_, _blue, Game18NConstString.LostRainbowBattle)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnfinishedBattleRewardsNobody()
        {
            await new Spec("A battle that does not finish only hides the clock")
                .GivenAsync(TheBattleStartsAsync)
                .WhenAsync(TheBattleEnds_Async, EndStateType.Timeout)
                .Then(TheRoomShouldNotBeTold_, Game18NConstString.Draw)
                .And(_ShouldHold_Of_, _red, (short)0, ConsolationVNum)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenPlayerIsFrozenAndTheKillCounted()
        {
            await new Spec("A player who falls is frozen with full HP and the enemy who felled them scores a kill")
                .GivenAsync(TheBattleStartsAsync)
                .WhenAsync(_Fells_Async, _red, _blue)
                .ThenAsync(_ShouldEventuallyBeFrozen, _blue)
                .AndAsync(_ShouldEventuallyBeTold_, _blue, Game18NConstString.IceEffect)
                .And(_ShouldHave_Kills, _red, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFrozenPlayerStandsUpOnceTheirFallIsOver()
        {
            await new Spec("The room sees a frozen player stand up once, after the fall has played")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(_Fells_Async, _red, _blue)
                .AndAsync(_ShouldEventuallyBeFrozen, _blue)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheRoomShouldSee_StandUp_Times, _blue, 0)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheRoomShouldSee_StandUp_Times, _blue, 1)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(TheRoomShouldSee_StandUp_Times, _blue, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerSentHomeDuringTheirFallStandsUpThere()
        {
            await new Spec("A player whose battle ends while they fall stands up once back home")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(_Fells_Async, _red, _blue)
                .AndAsync(_ShouldEventuallyBeFrozen, _blue)
                .AndAsync(TheRunNotices_LeavingDuringTheMapChange, _blue)
                .WhenAsync(_GoesHomeAsync, _blue)
                .Then(_ShouldSeeThemselvesStandUp, _blue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerFreedDuringTheirFallStillStandsUp()
        {
            await new Spec("A player freed before their fall was over is still shown standing up")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(_Fells_Async, _red, _blue)
                .AndAsync(_ShouldEventuallyBeFrozen, _blue)
                .AndAsync(_IsFreedBy_Async, _blue, _blueMate)
                .WhenAsync(_SecondsPassAsync, 2)
                .Then(TheRoomShouldSee_StandUp_Times, _blue, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeammateFreesAFrozenPlayer()
        {
            await new Spec("A teammate who finishes the rescue bar frees a frozen player")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(_Fells_Async, _red, _blue)
                .AndAsync(_ShouldEventuallyBeFrozen, _blue)
                .WhenAsync(_Rescues_Async, _blueMate, _blue)
                .ThenAsync(_ShouldEventuallyBeFree, _blue)
                .And(TheRoomShouldBeTold2_, Game18NConstString.PlayerFreedPlayerXFromTheIce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEnemyCannotFreeAFrozenPlayer()
        {
            await new Spec("A player of the other team cannot start freeing a frozen player")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(_Fells_Async, _red, _blue)
                .AndAsync(_ShouldEventuallyBeFrozen, _blue)
                .WhenAsync(_StartsRescuing_Async, _red, _blue)
                .Then(_ShouldHaveNoBarRunning, _red)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAttackOnAnEnemyStaysAnAttack()
        {
            await new Spec("Hitting an enemy who stands is a fight, not a capture or a rescue")
                .GivenAsync(TheBattleStartsAsync)
                .WhenAsync(_Hits_Async, _red, _blue)
                .Then(TheAttackShouldBeFought)
                .And(_ShouldHaveNoBarRunning, _red)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFrozenPlayerThawsOnTheirOwn()
        {
            await new Spec("A frozen player nobody frees thaws once the freeze runs out")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(_Fells_Async, _red, _blue)
                .AndAsync(_ShouldEventuallyBeFrozen, _blue)
                .WhenAsync(TheFreezeRunsOutAsync)
                .ThenAsync(_ShouldEventuallyBeFree, _blue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GoingBackLeavesTheTeam()
        {
            await new Spec("A player sent back leaves their team and the battle window closes")
                .GivenAsync(TheBattleStartsAsync)
                .WhenAsync(_IsSentBackAsync, _red)
                .Then(_ShouldHaveNoTeam, _red)
                .And(_ShouldSeeTheBattleWindowClose, _red)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePlayerWhoLeftIsNoLongerCountedInTheTeam()
        {
            await new Spec("Once a player has left, the scores their team still sees count one player fewer")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(_IsSentBackAsync, _blueMate)
                .WhenAsync(AScoringIntervalPassesAsync)
                .Then(_ShouldSeeATeamOf_, _blue, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePlayerWhoLeavesGoesOffTheirTeamsList()
        {
            await new Spec("As soon as a player leaves the battle, their team's window no longer lists them")
                .GivenAsync(TheBattleStartsAsync)
                .WhenAsync(_LeavesTheBattleAsync, _blueMate)
                .Then(_ShouldListOnly_, _blue, _blue)
                .And(_ShouldSeeATeamOf_, _blue, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFrozenPlayerTakenElsewhereIsFreeAndOffTheTeam()
        {
            await new Spec("A frozen player taken out of the battle some other way can move again and has no team")
                .GivenAsync(TheBattleStartsAsync)
                .AndAsync(_Fells_Async, _red, _blue)
                .AndAsync(_ShouldEventuallyBeFrozen, _blue)
                .WhenAsync(_LeavesTheBattleAsync, _blue)
                .ThenAsync(_ShouldEventuallyBeFree, _blue)
                .And(_ShouldHaveNoTeam, _blue)
                .And(_ShouldSeeTheBattleWindowClose, _blue)
                .ExecuteAsync();
        }

        private Task _LeavesTheBattleAsync(ClientSession session) =>
            _run.NotNull().Host.PlayerLeftAsync(_run.NotNull(), session.Character.CharacterId);

        private void _ShouldListOnly_(ClientSession session, ClientSession member)
        {
            CollectionAssert.AreEqual(new[] { member.Character.CharacterId },
                session.LastPackets.OfType<FblstPacket>().Last().Members.NotNull().Select(m => m.NotNull().CharacterId).ToArray());
            CollectionAssert.AreEqual(new[] { member.Character.CharacterId },
                session.LastPackets.OfType<FbtMembersPacket>().Last().CharacterIds.NotNull().Select(id => (long)id).ToArray());
        }

        private async Task<ClientSession> PlayerOfLevelAsync(byte level)
        {
            var session = await World.CreateSessionAsync();
            session.Character.MapInstance = _map;
            session.Character.Level = level;
            World.SessionRegistry.UpdateCharacter(session.ConnectedChannel.Id, session.Character.CharacterId, _map.MapInstanceId);
            return session;
        }

        private async Task TheBattleStartsAsync()
        {
            var armed = World.Clock.ArmedTimers;
            Assert.IsTrue(_service.TryStart(false));
            await Eventually.TrueAsync(() => _red.LastPackets.OfType<QnamliPacket>().Any());
            foreach (var session in new[] { _red, _blue, _blueMate })
            {
                await _service.RegisterAsync(session);
            }

            // The sign-up wait is armed after the question has gone out; a clock moved before that is missed.
            await World.Clock.WhenArmedAsync(armed);
            World.Clock.AdvanceSeconds((int)RainbowBattle.SignUpTime.TotalSeconds + 1);
            await Eventually.TrueAsync(() => _blueMate.LastPackets.OfType<FbtWindowPacket>().Any(p => p.IsInBattle));
            _map.MapInstanceType = MapInstanceType.RainbowBattleInstance;
        }

        private Task TheCrystalIsPlacedAsync() => _run.NotNull().Host.NpcPlacedAsync(_run.NotNull(), _map, _crystal);

        private async Task _CapturesTheCrystalAsync(ClientSession player)
        {
            await _field.TakeOverAttackAsync(player.Character, _crystal);
            World.Clock.AdvanceSeconds((int)RainbowBattleRules.CaptureTime.TotalSeconds);
            await _field.CompleteCaptureAsync(player.Character, (int)_crystal.VisualId);
        }

        private async Task _CapturesTheCrystalTooSoonAsync(ClientSession player)
        {
            await _field.TakeOverAttackAsync(player.Character, _crystal);
            World.Clock.AdvanceSeconds(1);
            await _field.CompleteCaptureAsync(player.Character, (int)_crystal.VisualId);
            await Task.Delay(100);
        }

        private async Task AScoringIntervalPassesAsync()
        {
            var run = _run.NotNull();
            await run.Host.TickAsync(run);
            World.Clock.AdvanceSeconds((int)RainbowBattleRules.ScoringInterval.TotalSeconds);
            await run.Host.TickAsync(run);
        }

        private Task TheBattleEnds_Async(EndStateType state) => _run.NotNull().Host.EndedAsync(_run.NotNull(), state);

        private Task _Fells_Async(ClientSession killer, ClientSession victim)
        {
            victim.Character.Hp = 0;
            victim.Character.IsAlive = false;
            return _field.PlayerDownAsync(victim.Character, killer.Character);
        }

        private async Task _Rescues_Async(ClientSession rescuer, ClientSession frozen)
        {
            await _field.TakeOverAttackAsync(rescuer.Character, frozen.Character);
            World.Clock.AdvanceSeconds((int)RainbowBattleRules.RescueTime.TotalSeconds);
            var followUp = rescuer.LastPackets.OfType<DelayPacket>().Last().Packet.NotNull();
            var line = new Serializer([typeof(GuriPacket)]).Serialize(followUp);
            var answer = (GuriPacket)new Deserializer([typeof(GuriPacket)]).Deserialize(line);
            await World.Create<RainbowBattleGuriHandler>().Handle(new GuriPacketReceivedEvent(rescuer, answer));
        }

        private Task _StartsRescuing_Async(ClientSession rescuer, ClientSession frozen) =>
            _field.TakeOverAttackAsync(rescuer.Character, frozen.Character);

        private async Task _Hits_Async(ClientSession attacker, ClientSession target) =>
            _takenOver = await _field.TakeOverAttackAsync(attacker.Character, target.Character);

        private void TheAttackShouldBeFought() => Assert.IsFalse(_takenOver);

        private Task TheFreezeRunsOutAsync()
        {
            World.Clock.AdvanceSeconds((int)RainbowBattleRules.FrozenTime.TotalSeconds);
            return _run.NotNull().Host.TickAsync(_run.NotNull());
        }

        private Task _IsSentBackAsync(ClientSession session) => _run.NotNull().Host.ReturnAsync(session);

        private void _Should_BeOnTheTeam_(ClientSession session, RainbowBattleTeamType team) =>
            Assert.AreEqual(team, session.Character.RainbowBattleTeam);

        private void _ShouldBeTold_(ClientSession session, Game18NConstString message) =>
            Assert.IsTrue(session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void _ShouldNotHaveBeenTold_(ClientSession session, Game18NConstString message) =>
            Assert.IsFalse(session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private async Task _ShouldNotBeTold_(ClientSession session, Game18NConstString message)
        {
            await Task.Delay(100);
            _ShouldNotHaveBeenTold_(session, message);
        }

        private Task _ShouldEventuallyBeTold_(ClientSession session, Game18NConstString message) =>
            Eventually.TrueAsync(() => session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void _ShouldSeeTheTeamHold_LargeCrystals(ClientSession session, int count) =>
            Assert.AreEqual(count, session.LastPackets.OfType<FbsPacket>().Last().BigFlags);

        private void _ShouldSeeATeamOf_(ClientSession session, int count) =>
            Assert.AreEqual(count, session.LastPackets.OfType<FbsPacket>().Last().TeamCount);

        private void EveryoneShouldHaveBeenTakenIntoTheBattle() =>
            _mapChange.Verify(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), _map.MapInstanceId, It.IsAny<int?>(), It.IsAny<int?>()),
                Times.Exactly(3));

        private void TheRoomShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(Broadcast().OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheRoomShouldNotBeTold_(Game18NConstString message) =>
            Assert.IsFalse(Broadcast().OfType<MsgiPacket>().Any(p => p.Message == message));

        private void TheRoomShouldBeTold2_(Game18NConstString message) =>
            Assert.IsTrue(Broadcast().OfType<Msgi2Packet>().Any(p => p.Message == message));

        private void TheRoomShouldSee_StandUp_Times(ClientSession player, int times) =>
            Assert.AreEqual(times, Broadcast().OfType<RevivePacket>().Count(p => p.VisualId == player.Character.CharacterId));

        private Task _GoesHomeAsync(ClientSession session) => _run.NotNull().Host.ReturnAsync(session);

        private Task TheRunNotices_LeavingDuringTheMapChange(ClientSession session)
        {
            _mapChange.Setup(m => m.ChangeMapAsync(session, It.IsAny<short?>(), It.IsAny<short?>(), It.IsAny<short?>()))
                .Returns(() => _run.NotNull().Host.PlayerLeftAsync(_run.NotNull(), session.Character.CharacterId));
            return Task.CompletedTask;
        }

        private Task _IsFreedBy_Async(ClientSession frozen, ClientSession rescuer) =>
            ((RainbowBattleRunHost)_run.NotNull().Host).RescueAsync(_run.NotNull(), rescuer.Character, frozen.Character);

        private void _ShouldSeeThemselvesStandUp(ClientSession session) =>
            Assert.AreEqual(1, session.LastPackets.OfType<RevivePacket>().Count(p => p.VisualId == session.Character.CharacterId));

        private async Task _SecondsPassAsync(int seconds)
        {
            World.Clock.AdvanceSeconds(seconds);
            await _run.NotNull().Host.TickAsync(_run.NotNull());
        }

        private void TheRoomShouldBeTold_With_(Game18NConstString message, int amount)
        {
            var told = Broadcast().OfType<MsgiPacket>().Single(p => p.Message == message);
            Assert.AreEqual(amount.ToString(), told.Game18NArguments[0]?.ToString());
        }

        private IEnumerable<IPacket> Broadcast() =>
            _room.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        private void _ShouldHold_Of_(ClientSession session, short amount, short vNum) =>
            Assert.AreEqual(amount, (short)session.Character.Inventory.Values
                .Where(i => i.ItemInstance.ItemVNum == vNum).Sum(i => i.ItemInstance.Amount));

        private void _ShouldHaveEarned_Reputation(ClientSession session, long amount) =>
            Assert.AreEqual(amount, session.Character.Reputation);

        private void TheEndShouldBePublished() =>
            _bus.Verify(b => b.PublishAsync(It.IsAny<RainbowBattleEndedEvent>(), It.IsAny<DeliveryOptions?>()), Times.Once);

        private Task _ShouldEventuallyBeFrozen(ClientSession session) => Eventually.TrueAsync(() =>
            session.Character.RainbowBattleThawsAt != null && session.Character.NoMove && session.Character.IsAlive
            && session.Character.Hp == session.Character.MaxHp);

        private Task _ShouldEventuallyBeFree(ClientSession session) => Eventually.TrueAsync(() =>
            session.Character.RainbowBattleThawsAt == null && !session.Character.NoMove && !session.Character.NoAttack);

        private void _ShouldHave_Kills(ClientSession session, int kills) => Assert.AreEqual(kills, session.Character.RainbowBattleKills);

        private void _ShouldHaveNoBarRunning(ClientSession session) =>
            Assert.IsFalse(session.LastPackets.OfType<DelayPacket>().Any());

        private void _ShouldHaveNoTeam(ClientSession session) => Assert.IsNull(session.Character.RainbowBattleTeam);

        private void _ShouldSeeTheBattleWindowClose(ClientSession session)
        {
            Assert.IsFalse(session.LastPackets.OfType<FbtWindowPacket>().Last().IsInBattle);
            Assert.IsTrue(session.LastPackets.OfType<FbtLeavePacket>().Any());
        }

    }
}
