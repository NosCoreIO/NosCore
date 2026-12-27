//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Data.StaticEntities;
using NosCore.Packets;
using NosCore.Data.Enumerations.Event;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs;
using NosCore.Shared.Enumerations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using TalentArena = NosCore.GameObject.Services.TalentArenaService.TalentArenaService;

namespace NosCore.GameObject.Tests.Services.TalentArenaService
{
    [TestClass]
    public class TalentArenaRegistrationTests
    {
        private TestWorld World;
        private TalentArena _service;
        private MapInstance _arena;
        private ClientSession _first;
        private ClientSession _second;
        private ClientSession _third;
        private NpcComponentBundle _npc;
        private int _otherTimers;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Freeze<Mock<IScriptedInstanceService>>()
                .Setup(s => s.LoadScriptAsync(TalentArena.Script))
                .ReturnsAsync(new Mock<IInstanceScript>().Object);
            World.Inject<ITalentArenaMatchCatalog>(new TalentArenaMatchCatalog());
            World.UseReal<ITalentArenaMatchProvider, TalentArenaMatchProvider>();
            _service = World.Create<TalentArena>();
            _first = await World.CreateSessionAsync();
            _second = await World.CreateSessionAsync();
            _third = await World.CreateSessionAsync();
            _arena = World.GetBaseMap(0);
            _npc = new NpcComponentBundle(_arena.EcsWorld.CreateNpc(301,
                new NpcMonsterDto { NpcMonsterVNum = 24, MaxHp = 200, Level = 5 }, _arena, 12, 14, 2, 12, 14,
                false, false, 0, 0, 0, null), _arena.EcsWorld);
            _arena.MapInstanceType = MapInstanceType.ArenaInstance;
            foreach (var session in new[] { _first, _second, _third })
            {
                session.Character.MapInstance = _arena;
                session.Character.MapInstanceId = _arena.MapInstanceId;
                session.Character.Level = 50;
                session.Character.MasterArenaResetAt = World.Clock.GetCurrentInstant();
            }
        }

        [TestMethod]
        public async Task NobodyRegistersWhileTheArenaIsClosed()
        {
            await new Spec("A player cannot register while the Arena of Talents is closed")
                .WhenAsync(_RegistersAsync, 0)
                .Then(_ShouldBeTold_, 0, Game18NConstString.NotAuthorised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheArenaNpcGivesItsHoursWhileClosed()
        {
            await new Spec("Asked while the Arena of Talents is closed, its NPC says when it opens")
                .Given(TheArenaOfTalentsOpensAt_, 18)
                .WhenAsync(_RegistersAsync, 0)
                .Then(TheNpcShouldSayTheArenaIsOpenFrom_To_, "18:00", "22:00")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayersRegisterInTheArena()
        {
            await new Spec("A player away from the arena is told to register there")
                .Given(TheArenaOfTalentsIsOpen)
                .And(_StandsOnABaseMap, 0)
                .WhenAsync(_RegistersAsync, 0)
                .Then(_ShouldBeTold_, 0, Game18NConstString.RegisterAtArena)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerInAGroupCannotRegisterAlone()
        {
            await new Spec("A player in a group cannot register for the Arena of Talents")
                .Given(TheArenaOfTalentsIsOpen)
                .And(TheFirstTwoAreGrouped)
                .WhenAsync(_RegistersAsync, 0)
                .Then(_ShouldBeTold_, 0, Game18NConstString.CantRegisterInGroup)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerRegistersOnce()
        {
            await new Spec("A player already searching for teammates cannot register a second time")
                .Given(TheArenaOfTalentsIsOpen)
                .AndAsync(_RegistersAsync, 0)
                .WhenAsync(_RegistersAsync, 0)
                .Then(_ShouldBeTold_, 0, Game18NConstString.AlreadyRegistered3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWithoutEntriesLeftIsRefusedUntilTheNextDay()
        {
            await new Spec("A player who fought all their matches of the day registers again only the day after")
                .Given(TheArenaOfTalentsIsOpen)
                .And(_HasNoEntryLeftToday, 0)
                .WhenAsync(_RegistersAsync, 0)
                .Then(_ShouldBeTold_, 0, Game18NConstString.RegisterDailyLimit)
                .And(_ShouldNotBeToldTheyMayTakePart, 0)
                .When(_LastFoughtTwoDaysAgo, 0)
                .AndAsync(_RegistersAsync, 0)
                .Then(_ShouldBeToldTheyMayTakePart, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALoneRaidLeaderCannotRegister()
        {
            await new Spec("A player who leads a raid team without members yet cannot register for the Arena of Talents")
                .Given(TheArenaOfTalentsIsOpen)
                .And(TheyFormARaidTeam_, new[] { 0 })
                .WhenAsync(_RegistersAsync, 0)
                .Then(_ShouldBeTold_, 0, Game18NConstString.TeamMembersCantUseArena)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidTeamOfThreeIsNoMastersParty()
        {
            await new Spec("A raid team of three cannot register for the Arena of Masters")
                .Given(TheArenaOfMastersIsOpen)
                .And(TheyFormARaidTeam_, new[] { 0, 1, 2 })
                .And(EveryoneHasATicketBut_, -1)
                .WhenAsync(_RegistersForTheArenaOfMastersAsync, 0)
                .Then(_ShouldBeTold_, 0, Game18NConstString.TeamMembersCantUseArena)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARegisteredPlayerSearchesForTeammates()
        {
            await new Spec("A player who registers starts a five minute search for teammates")
                .Given(TheArenaOfTalentsIsOpen)
                .WhenAsync(_RegistersAsync, 0)
                .Then(_ShouldSeeTheSearchWindow_, 0, new BSInfoPacket
                {
                    Mode = BsInfoMode.Open,
                    Title = BscPacketType.TalentArena,
                    Time = 300,
                    Text = BsInfoText.SearchTeammates,
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerLeavingTheGameDoesNotCloseTheArena()
        {
            await new Spec("A registered player who is just leaving the game does not end the search of the others")
                .GivenAsync(TheArenaHasOpenedAsync, (Func<bool>)_service.TryStart)
                .AndAsync(_RegistersAsync, 0)
                .AndAsync(_RegistersAsync, 1)
                .And(_LeavesTheGame, 2)
                .And(_LeavesTheGame, 0)
                .WhenAsync(TicksAsync, 2)
                .Then(TheArenaShouldStillBeOpen)
                .ExecuteAsync();
        }

        private void _LeavesTheGame(int player) => Player(player).ClearPlayerEntity();

        private void TheArenaShouldStillBeOpen() => Assert.IsFalse(_service.TryStart());

        [TestMethod]
        public async Task RegisteringTwiceOpensOneSearch()
        {
            await new Spec("Registering a second time does not open a second search")
                .Given(TheArenaOfTalentsIsOpen)
                .AndAsync(_RegistersAsync, 0)
                .WhenAsync(_RegistersAsync, 0)
                .Then(_ShouldHaveSeen_SearchWindows, 0, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerAloneLeavesTheSearchAtOnce()
        {
            await new Spec("A player still searching alone leaves without being asked to confirm")
                .Given(TheArenaOfTalentsIsOpen)
                .AndAsync(_RegistersAsync, 0)
                .WhenAsync(_CancelsAsync, 0, false)
                .Then(_ShouldSeeTheSearchWindow_, 0, new BSInfoPacket
                {
                    Mode = BsInfoMode.Close,
                    Title = BscPacketType.TalentArena,
                    Time = 0,
                    Text = BsInfoText.WaitForEntry,
                })
                .And(_ShouldNotBeAskedToConfirm, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayersOfCloseLevelsTeamUp()
        {
            await new Spec("Two players of close levels are put in the same team")
                .Given(TheArenaOfTalentsIsOpen)
                .AndAsync(_RegistersAsync, 0)
                .AndAsync(_RegistersAsync, 1)
                .WhenAsync(TheyAreTeamedUpAsync)
                .Then(_ShouldBeToldTeammatesWereFound, 0)
                .And(_ShouldBeToldTeammatesWereFound, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LeavingATeamAsksForConfirmation()
        {
            await new Spec("A player who leaves a team is first warned of the punishment")
                .Given(TheArenaOfTalentsIsOpen)
                .AndAsync(_RegistersAsync, 0)
                .AndAsync(_RegistersAsync, 1)
                .AndAsync(TheyAreTeamedUpAsync)
                .WhenAsync(_CancelsAsync, 0, false)
                .Then(_ShouldBeAskedToConfirm, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TeammatesAreToldWhoLeft()
        {
            await new Spec("Once a player confirms leaving, the teammates are told who left")
                .Given(TheArenaOfTalentsIsOpen)
                .AndAsync(_RegistersAsync, 0)
                .AndAsync(_RegistersAsync, 1)
                .AndAsync(TheyAreTeamedUpAsync)
                .WhenAsync(_CancelsAsync, 0, true)
                .Then(_ShouldBeToldThat_LeftTheTeam, 1, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMastersPartyNeedsTickets()
        {
            await new Spec("A party with a member who has no Arena of Masters ticket cannot register")
                .Given(TheArenaOfMastersIsOpen)
                .And(TheThreeAreGrouped)
                .And(EveryoneHasATicketBut_, 2)
                .WhenAsync(_RegistersForTheArenaOfMastersAsync, 0)
                .Then(_ShouldBeTold_, 0, Game18NConstString.OneParticipantsNumberofEntriesIsTooLowForTheArenaofMasters)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMastersPartyStaysTogether()
        {
            await new Spec("A party with a member away from the arena cannot register for the Arena of Masters")
                .Given(TheArenaOfMastersIsOpen)
                .And(TheThreeAreGrouped)
                .And(EveryoneHasATicketBut_, -1)
                .And(_StandsOnABaseMap, 2)
                .WhenAsync(_RegistersForTheArenaOfMastersAsync, 0)
                .Then(_ShouldBeTold_, 0, Game18NConstString.AllParticipantMustStayOnMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMastersPartySearchesForRivalsTogether()
        {
            await new Spec("A party of three with tickets searches for an opposing team together")
                .Given(TheArenaOfMastersIsOpen)
                .And(TheThreeAreGrouped)
                .And(EveryoneHasATicketBut_, -1)
                .WhenAsync(_RegistersForTheArenaOfMastersAsync, 0)
                .Then(EveryoneShouldSeeTheMastersSearch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMastersPartyRegistersOnce()
        {
            await new Spec("A party already searching cannot register a second time")
                .Given(TheArenaOfMastersIsOpen)
                .And(TheThreeAreGrouped)
                .And(EveryoneHasATicketBut_, -1)
                .AndAsync(_RegistersForTheArenaOfMastersAsync, 0)
                .WhenAsync(_RegistersForTheArenaOfMastersAsync, 1)
                .Then(_ShouldBeTold_, 1, Game18NConstString.AmongTheUsersThereArePlayersWhoAreAlreadyRegistered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMastersPartyLeavesTogether()
        {
            await new Spec("When one member of a Masters party leaves, the whole party leaves the search")
                .Given(TheArenaOfMastersIsOpen)
                .And(TheThreeAreGrouped)
                .And(EveryoneHasATicketBut_, -1)
                .AndAsync(_RegistersForTheArenaOfMastersAsync, 0)
                .WhenAsync(_CancelsAsync, 1, false)
                .Then(EveryoneShouldLeaveTheMastersSearch)
                .And(_ShouldBeTold_, 0, Game18NConstString.ParticipantCancelledRegistration)
                .And(_ShouldBeTold_, 2, Game18NConstString.ParticipantCancelledRegistration)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASearchThatFindsNobodySaysSoAndStartsAgain()
        {
            await TheArenaHasOpenedAsync(_service.TryStart);
            await _RegistersAsync(0);

            await TicksAsync((int)TalentArena.SearchTime.TotalSeconds + 1);

            var updates = _first.LastPackets.OfType<BSInfoPacket>().Where(p => p.Mode == BsInfoMode.Update).ToList();
            PacketAssert.AreEqual(new BSInfoPacket
            {
                Mode = BsInfoMode.Update,
                Title = BscPacketType.TalentArena,
                Time = null,
                Text = BsInfoText.NoTeammatesFound,
            }, updates[0]);
            PacketAssert.AreEqual(new BSInfoPacket
            {
                Mode = BsInfoMode.Update,
                Title = BscPacketType.TalentArena,
                Time = 300,
                Text = BsInfoText.SearchTeammates,
            }, updates[1]);
        }

        [TestMethod]
        public async Task ATeammateWhoWalksOutOfTheArenaLeavesTheTeam()
        {
            await TheArenaHasOpenedAsync(_service.TryStart);
            await _RegistersAsync(0);
            await _RegistersAsync(1);
            await TheyAreTeamedUpAsync();
            await TicksAsync(2);
            var searchesBefore = SearchesAgain(_first);
            _StandsOnABaseMap(1);

            await TicksAsync(2);

            Assert.AreEqual(searchesBefore + 1, SearchesAgain(_first), "the departure restarts the search");
            Assert.AreEqual(BsInfoText.SearchTeammatesAgain, _first.LastPackets.OfType<BSInfoPacket>().Last().Text);
        }

        [TestMethod]
        public async Task APlayerWhoseSessionIsClosingIsNotTeamedUp()
        {
            await TheArenaHasOpenedAsync(_service.TryStart);
            await _RegistersAsync(0);
            await _RegistersAsync(1);
            await _second.HandOverAsync();

            await TicksAsync(2);

            Assert.IsFalse(Found(_first), "the leaving player was teamed up");
            Assert.IsFalse(Found(_second), "the leaving player was teamed up");
        }

        [TestMethod]
        public async Task AMastersPartyLeavesWhenOneMemberWalksOut()
        {
            await TheArenaHasOpenedAsync(_service.TryStartMasters);
            TheThreeAreGrouped();
            EveryoneHasATicketBut_(-1);
            await _RegistersForTheArenaOfMastersAsync(0);
            _StandsOnABaseMap(1);

            await TicksAsync(2);

            EveryoneShouldLeaveTheMastersSearch();
            _ShouldBeTold_(0, Game18NConstString.ParticipantCancelledRegistration);
            _ShouldBeTold_(2, Game18NConstString.ParticipantCancelledRegistration);
        }

        [TestMethod]
        public async Task ClosingTheArenaEndsEverySearch()
        {
            await TheArenaHasOpenedAsync(_service.TryStart);
            await _RegistersAsync(0);
            await World.Clock.WhenArmedAsync(_otherTimers);

            World.Clock.Advance(NodaTime.Duration.FromTimeSpan(TalentArena.OpenLength));
            for (var i = 0; i < 100 && _first.LastPackets.OfType<BSInfoPacket>().Last().Mode != BsInfoMode.Close; i++)
            {
                await Task.Delay(20);
            }

            _ShouldSeeTheSearchWindow_(0, new BSInfoPacket
            {
                Mode = BsInfoMode.Close,
                Title = BscPacketType.TalentArena,
                Time = 0,
                Text = BsInfoText.WaitForEntry,
            });
        }

        private static int SearchesAgain(ClientSession session) =>
            session.LastPackets.OfType<BSInfoPacket>().Count(p => p.Text == BsInfoText.SearchTeammatesAgain);

        // The arena's loop runs its first round as soon as it starts, so players sign up only once that
        // round is over and the loop waits for the next one.
        private async Task TheArenaHasOpenedAsync(Func<bool> open)
        {
            _otherTimers = World.Clock.ArmedTimers;
            Assert.IsTrue(open());
            await World.Clock.WhenArmedAsync(_otherTimers);
        }

        // The arena's loop waits one second between rounds; each second is only moved once it waits.
        private async Task TicksAsync(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await World.Clock.WhenArmedAsync(_otherTimers);
                World.Clock.AdvanceSeconds(1);
            }

            await World.Clock.WhenArmedAsync(_otherTimers);
        }

        private ClientSession Player(int index) => new[] { _first, _second, _third }[index];

        private void TheArenaOfTalentsIsOpen() => Assert.IsTrue(_service.TryStart());

        private void TheArenaOfMastersIsOpen() => Assert.IsTrue(_service.TryStartMasters());

        private void _StandsOnABaseMap(int player)
        {
            var map = World.GetBaseMap(1);
            Player(player).Character.MapInstance = map;
            Player(player).Character.MapInstanceId = map.MapInstanceId;
        }

        private void TheFirstTwoAreGrouped() => Group(_first, _second);

        private void TheyFormARaidTeam_(int[] members)
        {
            var team = new Group(GroupType.Team, World.SessionGroupFactory);
            foreach (var member in members)
            {
                Player(member).Character.JoinGroup(team);
            }
        }

        private void TheThreeAreGrouped() => Group(_first, _second, _third);

        private void Group(params ClientSession[] members)
        {
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            foreach (var member in members)
            {
                member.Character.JoinGroup(group);
            }
        }

        private void EveryoneHasATicketBut_(int player)
        {
            for (var i = 0; i < 3; i++)
            {
                Player(i).Character.MasterTicket = i == player ? 0 : 1;
            }
        }

        private Task _RegistersAsync(int player) => _service.RegisterAsync(Player(player), _npc);

        private void TheArenaOfTalentsOpensAt_(int hour) =>
            World.WorldConfiguration.Value.Events.Add(new ScheduledEventConfiguration
            {
                Type = EventType.TalentArena,
                At = { TimeSpan.FromHours(hour) },
            });

        private void TheNpcShouldSayTheArenaIsOpenFrom_To_(string from, string to) =>
            PacketAssert.AreEqual(new Sayi2Packet
            {
                VisualType = VisualType.Npc,
                VisualId = _npc.VisualId,
                Type = SayColorType.BubbleOnly,
                Message = Game18NConstString.TalentArenaOpen,
                ArgumentType = 2,
                Game18NArguments = new Game18NArguments(2) { from, to }
            }, _first.LastPackets.OfType<Sayi2Packet>().Single());

        private Task _RegistersForTheArenaOfMastersAsync(int player) => _service.RegisterMastersAsync(Player(player));

        private Task _CancelsAsync(int player, bool confirmed) => _service.CancelAsync(Player(player), confirmed);

        private async Task TheyAreTeamedUpAsync()
        {
            for (var i = 0; i < 100 && !Found(_first); i++)
            {
                World.Clock.AdvanceSeconds(1);
                await Task.Delay(20);
            }

            Assert.IsTrue(Found(_first));
        }

        private static bool Found(ClientSession session) =>
            session.LastPackets.OfType<BSInfoPacket>().Any(p => p.Text == BsInfoText.TeammatesFound);

        private void _HasNoEntryLeftToday(int player)
        {
            Player(player).Character.TalentEntriesLeft = 0;
            Player(player).Character.TalentEntriesResetAt = World.Clock.GetCurrentInstant();
        }

        private void _LastFoughtTwoDaysAgo(int player) =>
            Player(player).Character.TalentEntriesResetAt = World.Clock.GetCurrentInstant() - Duration.FromDays(2);

        private void _ShouldBeToldTheyMayTakePart(int player) => Assert.IsTrue(IsToldTheyMayTakePart(player));

        private void _ShouldNotBeToldTheyMayTakePart(int player) => Assert.IsFalse(IsToldTheyMayTakePart(player));

        private bool IsToldTheyMayTakePart(int player) =>
            Player(player).LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.MayParticipateArenaOfTalent);

        private void _ShouldBeTold_(int player, Game18NConstString message) =>
            Assert.IsTrue(Player(player).LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));

        private void _ShouldSeeTheSearchWindow_(int player, BSInfoPacket expected) =>
            PacketAssert.AreEqual(expected, Player(player).LastPackets.OfType<BSInfoPacket>().Last());

        private void _ShouldHaveSeen_SearchWindows(int player, int count) =>
            Assert.AreEqual(count, Player(player).LastPackets.OfType<BSInfoPacket>().Count(p => p.Mode == BsInfoMode.Open));

        private void _ShouldBeToldTeammatesWereFound(int player) => Assert.IsTrue(Found(Player(player)));

        private void _ShouldBeAskedToConfirm(int player)
        {
            var question = Player(player).LastPackets.OfType<QnaiPacket>().Single();
            Assert.AreEqual(Game18NConstString.IfLeavingTeamPlayerWillReceivePunishment, question.Question);
            PacketAssert.AreEqual(new BscPacket { Type = BscPacketType.TalentArena, Option = 1 }, question.YesPacket);
        }

        private void _ShouldNotBeAskedToConfirm(int player) => Assert.IsFalse(Player(player).LastPackets.OfType<QnaiPacket>().Any());

        private void _ShouldBeToldThat_LeftTheTeam(int player, int leaver)
        {
            var message = Player(player).LastPackets.OfType<Msgi2Packet>().Single(p => p.Message == Game18NConstString.LeftArenaTeam);
            Assert.AreEqual(Player(leaver).Character.Name, message.Game18NArguments[0]?.ToString());
        }

        private void EveryoneShouldSeeTheMastersSearch()
        {
            for (var i = 0; i < 3; i++)
            {
                _ShouldSeeTheSearchWindow_(i, new BSInfoPacket
                {
                    Mode = BsInfoMode.Open,
                    Title = BscPacketType.ArenaOfMasters,
                    Time = 300,
                    Text = BsInfoText.SearchOpposingTeam,
                });
            }
        }

        private void EveryoneShouldLeaveTheMastersSearch()
        {
            for (var i = 0; i < 3; i++)
            {
                _ShouldSeeTheSearchWindow_(i, new BSInfoPacket
                {
                    Mode = BsInfoMode.Close,
                    Title = BscPacketType.ArenaOfMasters,
                    Time = 0,
                    Text = BsInfoText.WaitForEntry,
                });
            }
        }
    }
}
