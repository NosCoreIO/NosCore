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
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using TalentArena = NosCore.GameObject.Services.TalentArenaService.TalentArenaService;

namespace NosCore.GameObject.Tests.Services.TalentArenaService
{
    [TestClass]
    public class TalentArenaMatchTests
    {
        private const short GiftVNum = 1012;
        private const short ConsolationVNum = 1013;

        private TestWorld World;
        private TalentArena _service;
        private Mock<IMapChangeService> _mapChange;
        private readonly Mock<ISessionGroup> _ring = new();
        private MapInstance _arena;
        private readonly List<ClientSession> _players = [];
        private ScriptedInstanceRun? _run;

        private sealed class OneRingArena : InstanceScript
        {
            public OneRingArena()
            {
                var built = InstanceDefinitionBuilder.Named(0, TalentArena.Script, TalentArena.Script)
                    .WithRoom(TestWorld.TestMapId, out _)
                    .WithSide(new Spot(2, 2), new Spot(2, 6), new Spot(5, 5))
                    .WithSide(new Spot(9, 2), new Spot(9, 6), new Spot(6, 5))
                    .Build();
                Definition = built with
                {
                    GiftItems = [new InstanceGift(GiftVNum, 2)],
                    ConsolationItems = [new InstanceGift(ConsolationVNum, 1)],
                };
            }
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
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
                        new GameObject.Services.BattleService.NpcMonsterCatalog([]), new GameObject.Services.BattleService.RandomProvider(), World.Clock,
                        World.SessionRegistry, World.Create<GameObject.Services.BattleService.AggroService>(),
                        World.Create<GameObject.Services.MapItemGenerationService.ItemThrowService>(), NullLogger.Instance,
                        World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30));
                    return _run;
                });
            scripts.Setup(s => s.GetRun(It.IsAny<Guid>())).Returns(() => _run);
            _service = World.Create<TalentArena>();

            for (var i = 0; i < 6; i++)
            {
                var session = await World.CreateSessionAsync();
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
        public async Task AFighterGoesBackToWhereTheyRegistered()
        {
            await new Spec("After the match a fighter goes back to the arena spot they registered from")
                .GivenAsync(TheMatchIsMadeAsync)
                .WhenAsync(TheFirstOf_IsSentBackAsync, ArenaTeamType.Zenas)
                .Then(TheFirstOf_ShouldBeBackInTheArena, ArenaTeamType.Zenas)
                .ExecuteAsync();
        }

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

        private IInstanceRunHost Host => _run.NotNull().Host;

        private List<ClientSession> Side(ArenaTeamType team) =>
            _players.Where(p => p.Character.TalentArenaTeam == team).ToList();

        private ClientSession FirstOf(ArenaTeamType team) =>
            Side(team).OrderBy(p => p.LastPackets.OfType<TaPnPacket>().Last().Position).First();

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
            foreach (var fighter in Side(ArenaTeamType.Zenas).OrderBy(p => p.LastPackets.OfType<TaPnPacket>().Last().Position))
            {
                Assert.IsTrue(Host.CallFighters(_run.NotNull(), _arena));
                await FlushAsync();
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

        private Task TheFirstOf_IsSentBackAsync(ArenaTeamType team)
        {
            _leaver = FirstOf(team);
            return Host.ReturnAsync(_leaver);
        }

        private void _PlayersShouldFightFor_(int count, ArenaTeamType team) => Assert.AreEqual(count, Side(team).Count);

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
                Assert.AreEqual(won, player.Character.CharacterDto.TalentWin);
                Assert.AreEqual(lost, player.Character.CharacterDto.TalentLose);
            }
        }

        private void _ShouldHold_Of_(ArenaTeamType team, short amount, short vNum)
        {
            foreach (var player in Side(team))
            {
                Assert.AreEqual(amount, (short)player.Character.InventoryService.Values
                    .Where(i => i.ItemInstance.ItemVNum == vNum).Sum(i => i.ItemInstance.Amount));
            }
        }

        private void TheFirstOf_ShouldHaveSurrendered(ArenaTeamType team)
        {
            var leaver = _leaver.NotNull().Character;
            Assert.AreEqual(1, leaver.CharacterDto.TalentSurrender);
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
