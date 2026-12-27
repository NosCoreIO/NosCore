//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Ecs.Components;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using TalentArena = NosCore.GameObject.Services.TalentArenaService.TalentArenaService;

namespace NosCore.GameObject.Tests.Services.TalentArenaService
{
    [TestClass]
    public class TalentArenaServiceTests
    {
        private TestWorld World;
        private ClientSession _attacker;
        private ClientSession _defender;
        private MapInstance _map;
        private TalentArena _service;
        private readonly List<string> _fallen = new();
        private readonly List<string> _called = new();
        private int _callsUsed;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Inject<ITalentArenaMatchCatalog>(new TalentArenaMatchCatalog());
            World.UseReal<ITalentArenaMatchProvider, TalentArenaMatchProvider>();
            _service = World.Create<TalentArena>();
            _attacker = await World.CreateSessionAsync();
            _defender = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _map.MapInstanceType = MapInstanceType.TalentArenaMapInstance;
            foreach (var session in new[] { _attacker, _defender })
            {
                session.Character.MapInstance = _map;
            }
        }

        [TestMethod]
        public async Task RingFightersOfOpposingTeamsFight()
        {
            await new Spec("The Zenas and Erenia fighters in the ring hit each other")
                .Given(TheAttackerFightsFor_, ArenaTeamType.Zenas)
                .And(TheDefenderFightsFor_, ArenaTeamType.Erenia)
                .And(BothStandInTheRing)
                .Then(TheyShouldBeOpponents_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FightersWaitForTheRoundToOpen()
        {
            await new Spec("Fighters cannot hit each other before their round opens")
                .Given(TheAttackerFightsFor_, ArenaTeamType.Zenas)
                .And(TheDefenderFightsFor_, ArenaTeamType.Erenia)
                .Then(TheyShouldBeOpponents_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TeammatesNeverFight()
        {
            await new Spec("Two fighters of the same team never hit each other")
                .Given(TheAttackerFightsFor_, ArenaTeamType.Erenia)
                .And(TheDefenderFightsFor_, ArenaTeamType.Erenia)
                .And(BothStandInTheRing)
                .Then(TheyShouldBeOpponents_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMatchGoesOnWhileBothTeamsStand()
        {
            await new Spec("A match goes on while both teams have a fighter left")
                .Then(TheMatchWithDefeated_ShouldEndIn_, "Z1,E2", (ArenaResultType?)null)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastTeamStandingWins()
        {
            await new Spec("The team with a fighter left wins once the other team has fallen")
                .Then(TheMatchWithDefeated_ShouldEndIn_, "E1,E2,E3,Z1", (ArenaResultType?)ArenaResultType.ZenasWon)
                .And(TheMatchWithDefeated_ShouldEndIn_, "Z1,Z2,Z3", (ArenaResultType?)ArenaResultType.EreniaWon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BothTeamsFallingIsADraw()
        {
            await new Spec("A last round that runs out leaves both teams down and ends in a draw")
                .Then(TheMatchWithDefeated_ShouldEndIn_, "Z1,Z2,Z3,E1,E2,E3", (ArenaResultType?)ArenaResultType.Draw)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFinishedMatchIsCountedInTheFightersRecord()
        {
            await new Spec("The winning side gains a win, the losing side a loss, and a draw changes nothing")
                .Then(Zenas_RecordAfter_Is_, ArenaResultType.ZenasWon, "1/0")
                .And(Zenas_RecordAfter_Is_, ArenaResultType.EreniaWon, "0/1")
                .And(Zenas_RecordAfter_Is_, ArenaResultType.Draw, "0/0")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheArenaOpensOnceAtATime()
        {
            await new Spec("The Arena of Talents cannot be opened twice")
                .Then(OpeningTheArenaShouldSucceed)
                .And(OpeningItAgainShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFighterInTheRingCallsTheChosenTeammate()
        {
            await new Spec("Each call button brings in the matching teammate, in fighting order")
                .Then(A_CallingButton_ShouldBring_, "Z1", (byte)0, "Z2")
                .And(A_CallingButton_ShouldBring_, "Z1", (byte)1, "Z3")
                .And(A_CallingButton_ShouldBring_, "E1", (byte)1, "E3")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheFighterInTheRingCanCall()
        {
            await new Spec("A fighter waiting on the bench cannot call anyone")
                .Then(A_CallingButton_ShouldBring_, "Z2", (byte)0, (string?)null)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FallenOrAlreadyCalledTeammatesCannotBeCalled()
        {
            await new Spec("A teammate who has fallen or is already coming cannot be called")
                .Given(_HasFallen, "Z2")
                .And(_IsAlreadyCalled, "Z3")
                .Then(A_CallingButton_ShouldBring_, "Z1", (byte)0, (string?)null)
                .And(A_CallingButton_ShouldBring_, "Z1", (byte)1, (string?)null)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeamHasFiveCallsAMatch()
        {
            await new Spec("A team that has used its five calls cannot call again")
                .Given(TheTeamHasUsed_Calls, 4)
                .Then(A_CallingButton_ShouldBring_, "Z1", (byte)0, "Z2")
                .When(TheTeamHasUsed_Calls, 5)
                .Then(A_CallingButton_ShouldBring_, "Z1", (byte)0, (string?)null)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CallingOutsideAMatchDoesNothing()
        {
            await new Spec("A call sent outside the arena ring is ignored")
                .WhenAsync(TheAttackerCallsATeammateAsync)
                .Then(NothingShouldBeSentToTheAttacker)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARegisteredPlayerCannotWatch()
        {
            await new Spec("A player waiting for a match cannot go to the stands")
                .Given(TheAttackerStandsInTheArena)
                .And(TheArenaIsOpen)
                .AndAsync(TheAttackerRegistersAsync)
                .WhenAsync(TheAttackerWatches_Async, (string?)null)
                .Then(TheAttackerShouldBeTold_, Game18NConstString.CanNotWatchWhileRegistered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThereIsNothingToWatchWithoutAMatch()
        {
            await new Spec("Asking to watch while no match runs says there is no battle")
                .Given(TheAttackerStandsInTheArena)
                .WhenAsync(TheAttackerWatches_Async, (string?)null)
                .Then(TheAttackerShouldBeTold_, Game18NConstString.NoBattleCurrently)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WatchingAFighterWhoIsNotFightingIsRefused()
        {
            await new Spec("Naming a fighter who is in no match says they are not in battle")
                .Given(TheAttackerStandsInTheArena)
                .WhenAsync(TheAttackerWatches_Async, (string?)"Nobody")
                .Then(TheAttackerShouldBeTold_, Game18NConstString.OpponentNotInBattle)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WatchingOutsideTheArenaDoesNothing()
        {
            await new Spec("Asking to watch away from the arena is ignored")
                .WhenAsync(TheAttackerWatches_Async, (string?)null)
                .Then(NothingShouldBeSentToTheAttacker)
                .ExecuteAsync();
        }

        [TestMethod]
        public void AWinBeforeTheMonthlyResetRunsIsKept()
        {
            new Spec("A win on the first of the month, before the reset job reaches the character, survives that job")
                .Given(TheLastResetWasLastMonthWith_Points, 7)
                .When(TheCharacterWinsAMastersMatchAt, Instant.FromUtc(2026, 12, 1, 0, 0, 20))
                .And(TheResetRunsAt, Instant.FromUtc(2026, 12, 1, 0, 1))
                .Then(TheCharacterShouldHave_MasterPoints, 1)
                .Execute();
        }

        [TestMethod]
        public async Task OnlyAWinEarnsMasterPoints()
        {
            await new Spec("A win in the Arena of Masters earns a master point, while a loss or a draw earns none")
                .Then(Zenas_MasterPointsAfter_Are_, ArenaResultType.ZenasWon, 1)
                .And(Zenas_MasterPointsAfter_Are_, ArenaResultType.EreniaWon, 0)
                .And(Zenas_MasterPointsAfter_Are_, ArenaResultType.Draw, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheArenaOfMastersOpensBesideTheArenaOfTalents()
        {
            await new Spec("The Arena of Masters opens while the Arena of Talents is open, and only once at a time")
                .Given(TheArenaIsOpen)
                .Then(OpeningTheArenaOfMastersShouldSucceed)
                .And(OpeningTheArenaOfMastersAgainShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OpeningAnArenaIsAnnouncedWithItsChannel()
        {
            await new Spec("Everyone on the channel is told the Arena of Masters opens there")
                .Given(ThisWorldIsTheSecondChannel)
                .And(TheArenaOfMastersIsOpen)
                .ThenAsync(TheDefenderShouldBeToldTheArenaOfMastersOpensOnChannel_Async, "2")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RegisteringForTheArenaOfMastersWhileItIsClosedIsRefused()
        {
            await new Spec("A party cannot register for the Arena of Masters while it is closed")
                .Given(TheAttackerStandsInTheArena)
                .WhenAsync(TheAttackerRegistersForTheArenaOfMastersAsync)
                .Then(TheAttackerShouldBeTold_, Game18NConstString.ArenaOfMasterOver)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheArenaOfMastersTakesAPartyOfThree()
        {
            await new Spec("A player without a party of three cannot register for the Arena of Masters")
                .Given(TheAttackerStandsInTheArena)
                .And(TheArenaOfMastersIsOpen)
                .WhenAsync(TheAttackerRegistersForTheArenaOfMastersAsync)
                .Then(TheAttackerShouldBeTold_, Game18NConstString.ThreeMemberInGroupRequired)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheArenaOfMastersIsRegisteredForInTheArena()
        {
            await new Spec("A player away from the arena is told to register there")
                .Given(TheArenaOfMastersIsOpen)
                .WhenAsync(TheAttackerRegistersForTheArenaOfMastersAsync)
                .Then(TheAttackerShouldBeTold_, Game18NConstString.RegisterAtArena)
                .ExecuteAsync();
        }

        private void TheAttackerFightsFor_(ArenaTeamType team) => _attacker.Character.TalentArenaTeam = team;

        private void TheDefenderFightsFor_(ArenaTeamType team) => _defender.Character.TalentArenaTeam = team;

        private void BothStandInTheRing()
        {
            _attacker.Character.InTalentArenaRing = true;
            _defender.Character.InTalentArenaRing = true;
        }

        private void TheyShouldBeOpponents_(bool expected) =>
            Assert.AreEqual(expected, GameObject.Services.BattleService.Hostility.CanAttack(_attacker.Character, _defender.Character));

        private static void Zenas_RecordAfter_Is_(ArenaResultType result, string record)
        {
            var dto = new ArenaRecordComponent();
            TalentArenaRules.Record(ref dto, ArenaTeamType.Zenas, result);
            Assert.AreEqual(record, $"{dto.TalentWin}/{dto.TalentLose}");
        }

        private ArenaRecordComponent _masters;

        private void TheLastResetWasLastMonthWith_Points(int points)
        {
            _masters.MasterArenaResetAt = Instant.FromUtc(2026, 11, 3, 12, 0);
            _masters.MasterPoints = points;
        }

        private void TheCharacterWinsAMastersMatchAt(Instant now) =>
            TalentArenaRules.RecordMasters(ref _masters, ArenaTeamType.Zenas, ArenaResultType.ZenasWon, now);

        private void TheResetRunsAt(Instant now) => MasterArenaSeason.ResetMasterArenaIfDue(ref _masters, now);

        private void TheCharacterShouldHave_MasterPoints(int points) => Assert.AreEqual(points, _masters.MasterPoints);

        private static void Zenas_MasterPointsAfter_Are_(ArenaResultType result, int points)
        {
            var now = Instant.FromUtc(2026, 11, 15, 18, 0);
            var dto = new ArenaRecordComponent { MasterPoints = 5, MasterArenaResetAt = now };
            Assert.AreEqual(points, TalentArenaRules.RecordMasters(ref dto, ArenaTeamType.Zenas, result, now));
            Assert.AreEqual(5 + points, dto.MasterPoints);
        }

        private static void TheMatchWithDefeated_ShouldEndIn_(string defeated, ArenaResultType? expected)
        {
            var down = defeated.Split(',');
            var fighters = new[] { ArenaTeamType.Zenas, ArenaTeamType.Erenia }
                .SelectMany(team => Enumerable.Range(1, 3).Select(i => (Team: team, Name: $"{team.ToString()[0]}{i}")))
                .Select(f => (f.Team, down.Contains(f.Name)))
                .ToList();
            Assert.AreEqual(expected, TalentArenaRules.Result(fighters));
        }

        private void _HasFallen(string name) => _fallen.Add(name);

        private void _IsAlreadyCalled(string name) => _called.Add(name);

        private void TheTeamHasUsed_Calls(int calls) => _callsUsed = calls;

        private void A_CallingButton_ShouldBring_(string caller, byte button, string? expected)
        {
            var names = new[] { ArenaTeamType.Zenas, ArenaTeamType.Erenia }
                .SelectMany(team => Enumerable.Range(1, 3).Select(i => (Team: team, Order: (byte)(i - 1), Name: $"{team.ToString()[0]}{i}")))
                .ToList();
            var fighters = names.Select((f, id) =>
            {
                var fighter = new TalentArenaFighter(new TalentArenaSeat(id, Guid.Empty, 0, 0), f.Team) { Order = f.Order };
                if (_called.Contains(f.Name))
                {
                    fighter.TryCall(TimeSpan.Zero);
                }

                if (f.Order == 0 || _fallen.Contains(f.Name))
                {
                    fighter.TryFire(FighterTrigger.Fight);
                }

                if (_fallen.Contains(f.Name))
                {
                    fighter.TryFire(FighterTrigger.Fall);
                }

                return fighter;
            }).ToList();
            long? expectedId = expected == null ? null : names.FindIndex(f => f.Name == expected);
            Assert.AreEqual(expectedId, TalentArenaRules.CallTarget(fighters, names.FindIndex(f => f.Name == caller), button, _callsUsed));
        }

        private Task TheAttackerCallsATeammateAsync() => _service.CallAsync(_attacker, 0);

        private void NothingShouldBeSentToTheAttacker() => Assert.IsFalse(_attacker.LastPackets.Any());

        private void TheAttackerStandsInTheArena() => _map.MapInstanceType = MapInstanceType.ArenaInstance;

        private void TheArenaIsOpen() => Assert.IsTrue(_service.TryStart());

        private Task TheAttackerRegistersAsync() => _service.RegisterAsync(_attacker, null);

        private Task TheAttackerWatches_Async(string? name) => _service.WatchAsync(_attacker, name);

        private void TheAttackerShouldBeTold_(Game18NConstString message) =>
            Assert.IsTrue(_attacker.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void OpeningTheArenaShouldSucceed() => Assert.IsTrue(_service.TryStart());

        private void OpeningItAgainShouldBeRefused() => Assert.IsFalse(_service.TryStart());

        private void ThisWorldIsTheSecondChannel()
        {
            var here = new Channel { ClientName = "world", Host = "127.0.0.1", Port = 1338 };
            World.ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync(new List<ChannelInfo>
            {
                new() { Id = 1, Host = "127.0.0.1", Port = 1337, Type = ServerType.WorldServer },
                new() { Id = 2, Host = here.Host, Port = here.Port, Type = ServerType.WorldServer },
            });
            World.Inject(here);
            World.Inject<ITalentArenaMatchCatalog>(new TalentArenaMatchCatalog());
            World.UseReal<ITalentArenaMatchProvider, TalentArenaMatchProvider>();
            _service = World.Create<TalentArena>();
        }

        private async Task TheDefenderShouldBeToldTheArenaOfMastersOpensOnChannel_Async(string number)
        {
            for (var i = 0; i < 100 && !_defender.LastPackets.OfType<Msgi2Packet>().Any(); i++)
            {
                await Task.Delay(20);
            }

            var told = _defender.LastPackets.OfType<Msgi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.MasterArenaOpening, told.Message);
            CollectionAssert.AreEqual(new[] { number }, told.Game18NArguments.ToArray());
        }

        private void TheArenaOfMastersIsOpen() => Assert.IsTrue(_service.TryStartMasters());

        private void OpeningTheArenaOfMastersShouldSucceed() => Assert.IsTrue(_service.TryStartMasters());

        private void OpeningTheArenaOfMastersAgainShouldBeRefused() => Assert.IsFalse(_service.TryStartMasters());

        private Task TheAttackerRegistersForTheArenaOfMastersAsync() => _service.RegisterMastersAsync(_attacker);
    }
}
