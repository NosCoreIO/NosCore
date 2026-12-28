//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.TimeSpace;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Instances.Abstractions;
using NosCore.Packets;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.Helpers;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Messaging.Handlers.Raid;
using NosCore.GameObject.Services.QuestService;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ScriptedInstances = NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.RaidService;
using Wolverine;
using ReinvitePacket = NosCore.Packets.ServerPackets.Event.ReinvitePacket;

namespace NosCore.GameObject.Tests.Services.RaidService
{
    [TestClass]
    public class RaidTests
    {
        private const short Seal = 1012;
        private const short Box = 1013;
        private const short EquipmentBox = 4684;
        private const short Certificate = 1015;
        private const short HardcoreSeal = 1016;
        private const short Amulet = 1017;
        private const short Claw = 1258;
        private const short Boss = 282;
        // Leaving clears the leader with an explicit -1, not an empty field.
        private const long NoLeader = -1;
        private const short Cuby = 283;
        private const short BoxesWon = 2;
        private const byte HudValue = 25;
        private const short LeverOff = 1135;
        private const short LeverOn = 1136;
        private const int Lever = 1;
        private const int ReputationWon = 900;
        private const byte WinsPerDay = 5;

        // Mother Cuby's maximum HP.
        private const int BossMaxHp = 1006894;

        private sealed class Raid : InstanceScript
        {
            private readonly int _room;

            public Raid(bool inAct6 = false, bool raidfPackets = true, bool needsAmulet = false, short map = TestWorld.TestMapId,
                bool paysClaw = false, short box = Box, byte winsPerDay = 0)
            {
                var builder = InstanceDefinitionBuilder.Named(0, "raid", "raid")
                    .ForLevels(30, 49)
                    .ForTeams(2, 4)
                    .Requiring(Seal, 1)
                    .StartingAt(1, 1)
                    .AlsoStartingAt(3, 2)
                    .WithRoom(map, out _room)
                    .WithObjective(ObjectiveKind.UseObject, LeverOff, 1)
                    .WithReward(box, BoxesWon, randomRare: true)
                    .WithHelperReward(Certificate, 1)
                    .WithReputation(ReputationWon)
                    .WithRaidHudValue(HudValue)
                    .WithBoss(Boss);
                if (needsAmulet)
                {
                    builder.RequiringWornAmulet(Amulet, Game18NConstString.GlacerusAmuletNeeded);
                }

                if (winsPerDay > 0)
                {
                    builder.LimitedToWinsPerDay(winsPerDay);
                }

                if (paysClaw)
                {
                    builder.WithSpecialReward(Claw, 1);
                }

                Definition = (inAct6 ? builder.InAct6(raidfPackets) : builder).Build();
            }

            public bool LeverToggles { get; set; }

            public MonsterSpawn[] Spawns { get; set; } = [new MonsterSpawn(Boss, new Spot(3, 3), IsBoss: true)];

            public override void OnFirstEnter(IInstanceRun run)
            {
                run.StartClock(TimeSpan.FromMinutes(40));
                run.SetMonsterLocker(_room, 1, Boss);
                run.PlaceButton(_room, Lever, new Spot(2, 2), LeverOff, LeverOn, LeverToggles);
                run.Summon(_room, Spawns);
            }

            public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
            {
                if (vNum == Boss)
                {
                    run.AfterWin(TimeSpan.FromSeconds(6), CountAStep);
                    run.Succeed();
                }
            }

            public override void OnButtonUsed(IInstanceRun run, int room, int button) => LeverAnswers++;

            public int LeverAnswers { get; private set; }

            public int StepsAfterTheWin { get; private set; }

            public void CountAStep(IInstanceRun run) => StepsAfterTheWin++;

            public override void OnTimeout(IInstanceRun run) => run.Fail();
        }

        private TestWorld World;
        private readonly List<ClientSession> _players = [];
        private readonly Mock<IQuestService> _questService = new();
        private IRaidTeamService _teams;
        private IRaidBoardService _board;
        private IRaidGateService _gate;
        private Raid _raid = new();

        private ClientSession? _dropsOut;
        private ClientSession? _paidSlowly;
        private ClientSession? _leaves;
        private Task<bool>? _departure;
        private bool? _stayedToBePaid;
        private readonly TaskCompletionSource _anotherIsPaid = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _bus = World.Freeze<Mock<IMessageBus>>();
            World.ItemList.Add(new ItemDto { Type = NoscorePocketType.Equipment, VNum = EquipmentBox, ItemType = ItemType.Box });
            for (var i = 0; i < 4; i++)
            {
                var session = await World.CreateSessionAsync();
                session.Character.Level = 40;
                session.Character.PositionX = 2;
                session.Character.PositionY = 2;
                World.SessionRegistry.Register(new SessionInfo
                {
                    ChannelId = session.Channel.NotNull().Id,
                    SessionId = session.SessionId,
                    Sender = session,
                    AccountName = session.Account.Name,
                    Disconnect = () => Task.CompletedTask,
                    CharacterId = session.Character.CharacterId,
                    MapInstanceId = session.Character.MapInstance.MapInstanceId,
                });
                _players.Add(session);
            }

            var loader = new Mock<IInstanceScriptLoader>();
            loader.Setup(s => s.LoadAsync("raid")).ReturnsAsync(() => _raid);
            World.Inject(loader.Object);
            World.Inject(new List<ScriptedInstanceDto>
            {
                new() { ScriptedInstanceId = 7, MapId = TestWorld.TestMapId, PositionX = 2, PositionY = 2, Type = ScriptedInstanceType.Raid, Script = "raid" }
            });
            World.Inject(new List<NpcMonsterDto>
            {
                new() { NpcMonsterVNum = Boss, MaxHp = BossMaxHp },
                new() { NpcMonsterVNum = Cuby, MaxHp = 10 }
            });
            World.Inject(new InlineGameEvents<RaidMemberWonEvent>(async won =>
            {
                _dropsOut?.Player.Clear();
                if (_leaves != null)
                {
                    _departure ??= _leaves.Departure.StartAsync(TimeSpan.FromSeconds(5));
                }

                if (_paidSlowly?.Character.CharacterId == won.Character.CharacterId)
                {
                    await _anotherIsPaid.Task.WaitAsync(TimeSpan.FromSeconds(5));
                }

                await World.Create<RaidWinnerRewardHandler>().Handle(won);
                _anotherIsPaid.TrySetResult();
                if (_leaves?.Character.CharacterId == won.Character.CharacterId)
                {
                    _stayedToBePaid = _departure is { IsCompleted: false };
                }

                await new RaidBossHuntHandler(_questService.Object, World.Create<INpcMonsterCatalog>()).Handle(won);
            }).Object);
            World.Inject(new Lazy<IMapInstanceGeneratorService>(World.MapInstanceGeneratorService));
            World.Inject(new Lazy<IMapChangeService>(World.MapChangeService));
            World.Inject<ScriptedInstances.IScriptedInstanceService>(World.Create<ScriptedInstances.ScriptedInstanceService>());
            World.Inject(new Lazy<ScriptedInstances.IScriptedInstanceService>(World.Create<ScriptedInstances.IScriptedInstanceService>));
            _combatCatalog = World.Freeze<Mock<INpcCombatCatalog>>();
            _combatCatalog.Setup(c => c.GetSkillBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            World.UseReal<IPassiveSkillService, PassiveSkillService>();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            World.UseReal<IRaidHelpService, RaidHelpService>();
            World.UseReal<IRaidWinService, RaidWinService>();
            _random = World.Freeze<Mock<IRandomProvider>>();
            _random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns((int min, int max) => min);
            _equipment = World.Freeze<Mock<IEquipmentStatsService>>();
            World.Inject<IIdService<Group>>(new IdService<Group>(1));
            World.UseReal<IRaidTeamBroadcastService, RaidTeamBroadcastService>();
            World.UseReal<IRaidTeamService, RaidTeamService>();
            World.UseReal<IRaidRunHostProvider, RaidRunHostProvider>();
            CreateRaids();
        }

        private void CreateRaids()
        {
            _teams = World.Create<IRaidTeamService>();
            _board = World.Create<RaidBoardService>();
            _gate = World.Create<RaidGateService>();
        }

        [TestMethod]
        public async Task ASealOpensATeamLedByWhoeverUsedIt()
        {
            await new Spec("Using a raid seal makes its user the leader of a team for that raid")
                .WhenAsync(Player_UsesTheSealAsync, 0)
                .Then(Player_LeadsTheTeam, 0)
                .And(TheSealIsUsedUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInvitedPlayerJoinsTheTeam()
        {
            await new Spec("A player the leader invited joins the team on answering")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .AndAsync(TheLeaderInvites_Async, 1)
                .WhenAsync(Player_AnswersTheLeaderAsync, 1)
                .Then(Player_IsInTheTeam, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerBlockingGroupRequestsIsNotAskedToJoin()
        {
            await new Spec("A player who blocks group requests is not asked to join, and the leader is told so")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .And(Player_BlocksGroupRequests, 1)
                .WhenAsync(TheLeaderInvites_Async, 1)
                .Then(Player_IsNotAskedToJoin, 1)
                .And(TheLeaderIsToldTheTargetBlocksGroups)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlacklistedPlayerIsNotAskedToJoin()
        {
            await new Spec("A player on the leader's blacklist, or who blacklisted the leader, is not asked to join")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .And(Player_BlacklistedTheLeader, 1)
                .WhenAsync(TheLeaderInvites_Async, 1)
                .Then(Player_IsNotAskedToJoin, 1)
                .And(TheLeaderIsToldOfTheBlacklist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryMemberSeesTheTeamWindow()
        {
            await new Spec("Every member's raid team window lists the team, leader first")
                .GivenAsync(ATeamOf_Async, 2)
                .Then(Player_SeesTheTeam_, 0, new[] { 0, 1 })
                .And(Player_SeesTheTeam_, 1, new[] { 0, 1 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallIsCountedOnTheTeamWindow()
        {
            await new Spec("The team window counts each member's falls in the run")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(Player_FallsAsync, 1)
                .Then(Player_ShowsFalls_, 1, 1)
                .And(Player_ShowsFalls_, 0, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AListedTeamIsOnTheBoard()
        {
            await new Spec("A team its leader listed is on the raid board")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .AndAsync(TheLeaderListsTheTeamAsync)
                .WhenAsync(Player_OpensTheBoardAsync, 1)
                .Then(Player_SeesTheLeaderOnTheBoard, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnlistedTeamIsOffTheBoard()
        {
            await new Spec("Taking a team off the board hides it")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .AndAsync(TheLeaderListsTheTeamAsync)
                .AndAsync(TheLeaderUnlistsTheTeamAsync)
                .WhenAsync(Player_OpensTheBoardAsync, 1)
                .Then(Player_SeesAnEmptyBoard, 1)
                .And(Player_WasInformed_, 0, Game18NConstString.RemovedFromRaidList)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AListedTeamTakesAnyoneFromTheBoard()
        {
            await new Spec("A player joins a listed team from the board without an invitation")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .AndAsync(TheLeaderListsTheTeamAsync)
                .WhenAsync(Player_JoinsFromTheBoardAsync, 1)
                .Then(Player_IsInTheTeam, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClickingAListedTeamShowsWhoIsInIt()
        {
            await new Spec("A player who clicks a team on the board sees its raid and its members")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .AndAsync(TheLeaderListsTheTeamAsync)
                .AndAsync(Player_JoinsFromTheBoardAsync, 1)
                .WhenAsync(Player_ClicksTheTeamAsync, 2)
                .Then(Player_SeesTheListedTeam_, 2, new[] { 0, 1 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClickingATeamThatIsNoLongerListedShowsNothing()
        {
            await new Spec("A team taken off the board since is not shown")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .WhenAsync(Player_ClicksTheTeamAsync, 1)
                .Then(Player_SeesNoListedTeam, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnlistedTeamTakesNobodyFromTheBoard()
        {
            await new Spec("A team that is not on the board cannot be joined from it")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .WhenAsync(Player_JoinsFromTheBoardAsync, 1)
                .Then(Player_IsNotInTheTeam, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStartedTeamLeavesTheBoard()
        {
            await new Spec("A team is off the board once its raid has started")
                .GivenAsync(ATeamOf_Async, 2)
                .AndAsync(TheLeaderListsTheTeamAsync)
                .AndAsync(TheLeaderStartsAsync)
                .WhenAsync(Player_OpensTheBoardAsync, 2)
                .Then(Player_SeesAnEmptyBoard, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLeaderAtTheGateIsAskedToOpenTheRaid()
        {
            await new Spec("Stepping on the raid's gate asks its team leader whether to open the raid")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(Player_StepsOnTheGateAsync, 0)
                .Then(Player_IsAskedToOpenTheRaid, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UsingTheSealTellsTheLeaderInTheChatAndOnTheScreen()
        {
            await new Spec("The player whose seal opens the team reads that they lead it in yellow in the chat and in the middle of the screen")
                .WhenAsync(Player_UsesTheSealAsync, 0)
                .Then(Player_Reads_In_, 0, Game18NConstString.YouAreRaidLeader, SayColorType.Yellow)
                .And(Player_WasTold_, 0, Game18NConstString.YouAreRaidLeader)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheLeaderOpensTheRaidFromTheGate()
        {
            await new Spec("A member who is not the leader is told the leader must lead the raid")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(Player_StepsOnTheGateAsync, 1)
                .Then(Player_Says_, 1, Game18NConstString.LeaderMustLeadRaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheGateNeedsATeam()
        {
            await new Spec("Stepping on the gate without a raid team says a team comes first")
                .WhenAsync(Player_StepsOnTheGateAsync, 3)
                .Then(Player_Says_, 3, Game18NConstString.CreateTeamFirst)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLeaderComesBackOnTheGateAndAMemberWhereTheyStood()
        {
            await new Spec("The leader's way home is the gate's own cell, a member's is the cell they were on")
                .GivenAsync(ATeamOf_Async, 2)
                .And(Player_StandsOn_, 0, 3, 3)
                .And(Player_StandsOn_, 1, 5, 6)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(Player_WouldComeBackOn_, 0, 2, 2)
                .And(Player_WouldComeBackOn_, 1, 5, 6)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRaidStartsOnlyFromItsGate()
        {
            await new Spec("A leader away from the gate cannot start the raid")
                .GivenAsync(ATeamOf_Async, 2)
                .And(TheLeaderWalksAwayFromTheGate)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(TheRaidHasNotStarted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerInAPartyCannotOpenARaid()
        {
            await new Spec("A player in a party cannot open a raid team, and keeps the seal")
                .Given(Players_AreInAParty, new[] { 0, 1 })
                .WhenAsync(Player_UsesTheSealAsync, 0)
                .Then(Player_SeesTheRefusal_, 0, Game18NConstString.LeavePartyToFormTeam)
                .And(Player_StillHasTheSeal, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWaitingForAnArenaMatchCannotOpenARaid()
        {
            await new Spec("A player who waits for an arena match cannot open a raid team, and keeps the seal")
                .Given(Player_WaitsForAnArenaMatch, 0)
                .WhenAsync(Player_UsesTheSealAsync, 0)
                .Then(Player_SeesTheRefusal_, 0, Game18NConstString.CantPartyDuringQueue)
                .And(Player_StillHasTheSeal, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWaitingForAnArenaMatchCannotBeInvitedToARaid()
        {
            await new Spec("The leader who invites a player waiting for an arena match is told they cannot join")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .And(Player_WaitsForAnArenaMatch, 2)
                .WhenAsync(TheLeaderInvites_Async, 2)
                .Then(Player_IsNotAskedToJoin, 2)
                .And(TheLeaderSaidInTheChat_, Game18NConstString.CannotJoinParty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWhoWaitsForAnArenaMatchSinceTheInviteDoesNotJoin()
        {
            await new Spec("A player who registered for the arena after the invite is refused when they answer it")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .AndAsync(TheLeaderInvites_Async, 2)
                .And(Player_WaitsForAnArenaMatch, 2)
                .WhenAsync(Player_AnswersTheLeaderAsync, 2)
                .Then(Player_IsNotInTheTeam, 2)
                .And(Player_WasTold_, 2, Game18NConstString.CantPartyDuringQueue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartyMemberCannotJoinFromTheBoard()
        {
            await new Spec("A player in a party cannot join a listed team")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .AndAsync(TheLeaderListsTheTeamAsync)
                .And(Players_AreInAParty, new[] { 2, 3 })
                .WhenAsync(Player_JoinsFromTheBoardAsync, 2)
                .Then(Player_IsNotInTheTeam, 2)
                .And(Player_WasTold_, 2, Game18NConstString.PartyMembersNotAllowedToBeTeamMembers)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberOfAnotherTeamCannotJoinFromTheBoard()
        {
            await new Spec("A player already in a raid team cannot join another one")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .AndAsync(TheLeaderListsTheTeamAsync)
                .AndAsync(Player_UsesTheSealAsync, 3)
                .WhenAsync(Player_JoinsFromTheBoardAsync, 3)
                .Then(Player_ReadsInYellow_, 3, Game18NConstString.AlreadyMemberOfAnotherTeam)
                .And(Player_LeadsTheTeam, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyIsInvitedIntoARaidUnderWay()
        {
            await new Spec("The leader cannot invite anyone once the raid has started")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheLeaderInvites_Async, 2)
                .Then(Player_IsNotAskedToJoin, 2)
                .And(TheLeaderSaidInTheChat_, Game18NConstString.RaidAlreadyStarted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNextMemberLeadsWhenTheLeaderLeaves()
        {
            await new Spec("When the leader leaves, the next member leads and the team is told")
                .GivenAsync(ATeamOf_Async, 3)
                .WhenAsync(Player_LeavesAsync, 0)
                .Then(Player_LeadsTheTeamOf_, 1, 2)
                .And(Player_ReadsInTheMiddleOfTheScreen__, 2, Game18NConstString.LeaderLeftTeam2, 0)
                .And(Player_ReadsInRed__, 2, Game18NConstString.LeaderLeftTeam2, 0)
                .And(Player_ReadsInTheMiddleOfTheScreen__, 2, Game18NConstString.PlayerBecameNewRaidLeader, 1)
                .And(Player_ReadsInRed__, 2, Game18NConstString.PlayerBecameNewRaidLeader, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheLeaderTakesTheTeamOffTheBoard()
        {
            await new Spec("A member who is not the leader cannot take the team off the board")
                .GivenAsync(ATeamOf_Async, 2)
                .AndAsync(TheLeaderListsTheTeamAsync)
                .WhenAsync(Player_UnlistsTheTeamAsync, 1)
                .Then(Player_WasTold_, 1, Game18NConstString.OnlyLeaderCanDeleteRaid)
                .And(TheTeamIsStillListed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyJoinsWithoutAnInvitation()
        {
            await new Spec("A player who was not invited cannot join")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .WhenAsync(Player_AnswersTheLeaderAsync, 1)
                .Then(Player_IsNotInTheTeam, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnInvitationLapsesWhenItsTeamIsGone()
        {
            await new Spec("An invitation is for the team it was sent from, not the next team its sender leads")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .AndAsync(TheLeaderInvites_Async, 1)
                .AndAsync(Player_LeavesAsync, 0)
                .AndAsync(Player_UsesTheSealAsync, 0)
                .WhenAsync(Player_AnswersTheLeaderAsync, 1)
                .Then(Player_IsNotInTheTeam, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeamOfTwoIsLeftThroughTheRaidOnDisconnect()
        {
            await new Spec("A disconnecting member of a two-member raid team does not disband it as a party")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(Player_DropsAsAGroupMemberAsync, 1)
                .Then(TheTeamHas_Members, 2)
                .And(Player_IsInTheTeam, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWhoLeavesIsOnTheirOwnAgain()
        {
            await new Spec("A member who leaves goes back to being alone and the team keeps its leader")
                .GivenAsync(ATeamOf_Async, 3)
                .WhenAsync(Player_LeavesAsync, 2)
                .Then(Player_IsNotInTheTeam, 2)
                .And(Player_LeadsTheTeam, 0)
                .And(TheTeamHas_Members, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberLeavingBeforeTheStartIsNamedInTheChat()
        {
            await new Spec("The leader reads in the chat who left before the raid started")
                .GivenAsync(ATeamOf_Async, 3)
                .WhenAsync(Player_LeavesAsync, 2)
                .Then(Player_LastSawInTheChat_, 0, new Sayi2Packet
                {
                    VisualType = VisualType.Player,
                    VisualId = _players[0].Character.CharacterId,
                    Type = SayColorType.Yellow,
                    Message = Game18NConstString.PlayerHasLeftTeam,
                    ArgumentType = 1,
                    Game18NArguments = { _players[2].Character.Name }
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheLeaderReadsWhoLeft()
        {
            await new Spec("The other members read nothing when one of them leaves")
                .GivenAsync(ATeamOf_Async, 3)
                .And(Player_ForgetsWhatTheySaw, 1)
                .WhenAsync(Player_LeavesAsync, 2)
                .Then(Player_ReadsNothing, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberLeavingARaidUnderWayIsAnnounced()
        {
            await new Spec("The leader is told who left a raid under way")
                .GivenAsync(AStartedRaidOf_Async, 3)
                .WhenAsync(Player_LeavesAsync, 2)
                .Then(Player_LastSawInTheChat_, 0, new Sayi2Packet
                {
                    VisualType = VisualType.Player,
                    VisualId = _players[0].Character.CharacterId,
                    Type = SayColorType.Yellow,
                    Message = Game18NConstString.PlayerLeftTeam1,
                    ArgumentType = 1,
                    Game18NArguments = { _players[2].Character.Name }
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberLeavingARaidUnderWayHasTheHudCleared()
        {
            await new Spec("A member who leaves a raid under way is sent back without the raid's HUD")
                .GivenAsync(AStartedRaidOf_Async, 3)
                .And(Player_ForgetsWhatTheySaw, 2)
                .WhenAsync(Player_LeavesAsync, 2)
                .Then(Player_LastSaw_, 2, new IPacket[] { new RaidPacket { Type = 2, Value = NoLeader }, HudCleared })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AJoinerIsNamedInTheChat()
        {
            await new Spec("The team reads in the chat who joined")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(ATeamGrowsBy_Async, 2)
                .Then(Player_LastSawInTheChat_, 0, new Sayi2Packet
                {
                    VisualType = VisualType.Player,
                    VisualId = _players[0].Character.CharacterId,
                    Type = SayColorType.Yellow,
                    Message = Game18NConstString.PlayerJoinedToTeam,
                    ArgumentType = 1,
                    Game18NArguments = { _players[2].Character.Name }
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ListingTheTeamIsConfirmed()
        {
            await new Spec("The leader who lists the team is told it is on the board")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(TheLeaderListsTheTeamAsync)
                .Then(Player_LastSawInformation_, 0, new InfoiPacket { Message = Game18NConstString.AlreadyRegistered2 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ListingTheTeamCallsTheOthersForMembers()
        {
            await new Spec("Players outside a listed team are asked to join it, the raid named by its boss")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(TheLeaderListsTheTeamAsync)
                .Then(Player_IsCalledToTheRaid, 2)
                .And(Player_IsCalledToTheRaid, 3)
                .And(Player_IsNotCalled, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AListedTeamIsOnlyCalledForOnce()
        {
            await new Spec("Listing a team that is already listed calls nobody again")
                .GivenAsync(ATeamOf_Async, 2)
                .AndAsync(TheLeaderListsTheTeamAsync)
                .WhenAsync(TheLeaderListsTheTeamAsync)
                .Then(Player_WasCalled_Times, 2, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(9, 1)]
        [DataRow(10, 2)]
        public async Task ListingATeamAgainCallsTheOthersOnlyAfterTenSeconds(int seconds, int calls)
        {
            await new Spec("A team taken off the raid board and listed again calls the other players again, but not within ten seconds")
                .GivenAsync(ATeamOf_Async, 2)
                .AndAsync(TheLeaderListsTheTeamAsync)
                .AndAsync(TheLeaderUnlistsTheTeamAsync)
                .And(TheClockAdvances_Seconds, seconds)
                .WhenAsync(TheLeaderListsTheTeamAsync)
                .Then(Player_WasCalled_Times, 2, calls)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKickedMemberIsOutOfTheTeam()
        {
            await new Spec("The leader can kick a member before the raid starts")
                .GivenAsync(ATeamOf_Async, 3)
                .WhenAsync(TheLeaderKicks_Async, 1)
                .Then(Player_IsNotInTheTeam, 1)
                .And(TheTeamHas_Members, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALeaderAloneCannotStart()
        {
            await new Spec("The raid does not start below its team size")
                .GivenAsync(ATeamOf_Async, 1)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(TheRaidHasNotStarted)
                .And(TheLeaderWasTold_, Game18NConstString.TooFewRaidMember)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberOutOfTheLevelRangeHoldsTheStart()
        {
            await new Spec("The raid does not start while a member is outside its level range")
                .GivenAsync(ATeamOf_Async, 2)
                .And(Player_IsLevel_, 1, (byte)20)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(TheRaidHasNotStarted)
                .And(TheLeaderWasTold_, Game18NConstString.LevelDoesNotMatch)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWithoutTheAmuletCannotOpenTheRaid()
        {
            await new Spec("A raid that needs a worn amulet is not opened by a player without it, and the seal is kept")
                .Given(TheRaidNeedsTheAmulet)
                .WhenAsync(Player_UsesTheSealAsync, 0)
                .Then(Player_HasNoRaid, 0)
                .And(Player_WasToldTheAmuletIsNeeded, 0)
                .And(TheSealIsKept)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWearingTheAmuletOpensTheRaid()
        {
            await new Spec("A player wearing the raid's amulet opens it with the seal")
                .Given(TheRaidNeedsTheAmulet)
                .And(Player_WearsTheAmulet, 0)
                .WhenAsync(Player_UsesTheSealAsync, 0)
                .Then(Player_LeadsTheTeam, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWithoutTheAmuletCannotJoin()
        {
            await new Spec("A player without the raid's amulet is refused when joining the team")
                .Given(TheRaidNeedsTheAmulet)
                .And(Player_WearsTheAmulet, 0)
                .WhenAsync(ATeamOf_Async, 2)
                .Then(Player_IsNotInTheTeam, 1)
                .And(Player_WasToldTheAmuletIsNeeded, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWhoTookOffTheAmuletHoldsTheStart()
        {
            await new Spec("The raid does not start while a member no longer wears its amulet, and that member is told")
                .Given(TheRaidNeedsTheAmulet)
                .And(Player_WearsTheAmulet, 0)
                .And(Player_WearsTheAmulet, 1)
                .AndAsync(ATeamOf_Async, 2)
                .And(Player_TakesOffTheAmulet, 1)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(TheRaidHasNotStarted)
                .And(Player_WasToldTheAmuletIsNeeded, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberAboveTheLevelRangeStillStarts()
        {
            await new Spec("A member above the raid's level range does not hold the start")
                .GivenAsync(ATeamOf_Async, 2)
                .And(Player_IsLevel_, 1, (byte)91)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(EveryMemberIsInTheRaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALeaderAboveTheLevelRangeIsWarnedOfNoBox()
        {
            await new Spec("A leader above the raid's level range is warned on opening it that the win gives them no box")
                .Given(Player_IsLevel_, 0, (byte)91)
                .WhenAsync(Player_UsesTheSealAsync, 0)
                .Then(Player_WasWarnedOfNoBox, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AJoinerAboveTheLevelRangeIsWarnedOfNoBox()
        {
            await new Spec("A player above the raid's level range is warned on joining that the win gives them no box")
                .Given(Player_IsLevel_, 1, (byte)91)
                .WhenAsync(ATeamOf_Async, 2)
                .Then(Player_WasWarnedOfNoBox, 1)
                .And(Player_WasNotWarnedOfNoBox, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task StartingARaidLimitedPerDayTellsEachMemberTheirWinsLeft()
        {
            await new Spec("Starting a raid limited to a number of wins a day tells each member how many they have left")
                .Given(TheRaidAllows_WinsADay, WinsPerDay)
                .AndAsync(ATeamOf_Async, 2)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(EveryMemberIsInTheRaid)
                .And(Player_WasToldTheyHave_WinsLeft, 1, WinsPerDay)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoiningATeamTellsTheJoinerTheirWinsLeft()
        {
            await new Spec("Joining a team for a raid limited per day tells the joiner how many wins they have left today")
                .Given(TheRaidAllows_WinsADay, WinsPerDay)
                .And(Player_Won_TimesToday, 1, 2)
                .WhenAsync(ATeamOf_Async, 2)
                .Then(Player_WasToldTheyHave_WinsLeft, 1, (byte)(WinsPerDay - 2))
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWithNoWinLeftTodayHoldsTheStart()
        {
            await new Spec("A member who already won the raid as often as the day allows keeps the team out, and is told so")
                .Given(TheRaidAllows_WinsADay, WinsPerDay)
                .AndAsync(ATeamOf_Async, 2)
                .And(Player_Won_TimesToday, 1, (int)WinsPerDay)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(TheRaidHasNotStarted)
                .And(Player_WasToldTheyHaveNoWinLeft, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASealIsKeptByALeaderWithNoWinLeftToday()
        {
            await new Spec("A player who already won the raid as often as the day allows cannot open a team with its seal, and keeps it")
                .Given(TheRaidAllows_WinsADay, WinsPerDay)
                .And(Player_Won_TimesToday, 0, (int)WinsPerDay)
                .WhenAsync(Player_UsesTheSealAsync, 0)
                .Then(Player_WasToldTheyHaveNoWinLeft, 0)
                .And(Player_KeepsTheSealOutsideATeam, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WinningARaidLimitedPerDayUsesOneWin()
        {
            await new Spec("Winning a raid limited to a number of wins a day uses one of them, and the winner is told how many remain")
                .Given(TheRaidAllows_WinsADay, WinsPerDay)
                .AndAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_WasToldTheyHave_WinsLeftIn_, 0, (byte)(WinsPerDay - 1), SayColorType.Yellow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task StartingTakesTheWholeTeamIn()
        {
            await new Spec("Starting moves every member into the raid's first room")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(EveryMemberIsInTheRaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTeamIsDealtBetweenTheStartsInJoiningOrder()
        {
            await new Spec("Members start on the raid's start cells in turn, the leader on the first")
                .GivenAsync(ATeamOf_Async, 3)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(Player_StartsAt__, 0, 1, 1)
                .And(Player_StartsAt__, 1, 3, 2)
                .And(Player_StartsAt__, 2, 1, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHardcoreSealOpensItsRaidAsAHardcoreTeam()
        {
            await new Spec("A hardcore seal opens the raid of the normal seal with the same raid number, as a hardcore team")
                .Given(TheSealHasAHardcoreTwin)
                .WhenAsync(Player_UsesTheHardcoreSealAsync, 0)
                .Then(Player_LeadsTheTeam, 0)
                .And(TheTeamIsHardcore)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WinningAHardcoreRaidIsAnnouncedToEveryPlayer()
        {
            await new Spec("Winning a hardcore raid tells every player whose team beat which boss")
                .Given(TheSealHasAHardcoreTwin)
                .AndAsync(Player_UsesTheHardcoreSealAsync, 0)
                .AndAsync(TheLeaderInvites_Async, 1)
                .AndAsync(Player_AnswersTheLeaderAsync, 1)
                .AndAsync(TheLeaderStartsAsync)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_WasToldTheHardcoreRaidWasCompleted, 3)
                .And(TheFamiliesHearOfARaidThatWasHardcore_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WinningANormalRaidIsNotAnnounced()
        {
            await new Spec("Winning a normal raid sends no hardcore line")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_WasNotToldOfAHardcoreRaid, 3)
                .And(TheFamiliesHearOfARaidThatWasHardcore_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillingTheBossRewardsEveryMember()
        {
            await new Spec("Killing the boss wins the raid and gives every member its box")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(TheRaidEnded_, EndStateType.Success)
                .And(EveryMemberHasTheBox)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWhoDropsOutAsTheRaidIsWonCostsTheOthersNothing()
        {
            await new Spec("The members paid after one who drops out still get their box")
                .GivenAsync(AStartedRaidOf_Async, 3)
                .And(Player_DropsOutWhileTheFirstIsPaid, 1)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_Boxes_, 0, BoxesWon)
                .And(Player_Holds_Boxes_, 2, BoxesWon)
                .ExecuteAsync();
        }

        private void Player_DropsOutWhileTheFirstIsPaid(int index) => _dropsOut = _players[index];

        [TestMethod]
        public async Task AWinnerWhoseConnectionDropsStaysUntilTheyArePaid()
        {
            await new Spec("A winner whose connection drops as the raid is won gets their box before they leave the world")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .And(Player_StartsLeavingWhileTheFirstIsPaid, 1)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_Boxes_, 1, BoxesWon)
                .AndAsync(TheyLeftOnceTheyWerePaid)
                .ExecuteAsync();
        }

        private void Player_StartsLeavingWhileTheFirstIsPaid(int index) => _leaves = _players[index];

        private async Task TheyLeftOnceTheyWerePaid()
        {
            Assert.IsTrue(_stayedToBePaid);
            Assert.IsTrue(await _departure.NotNull());
        }

        [TestMethod]
        public async Task NoMemberWaitsForAnotherToBePaid()
        {
            await new Spec("A member whose reward takes long keeps nobody waiting for theirs")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .And(Player_IsPaidSlowly, 0)
                .WhenAsync(TheBossDiesAsync)
                .Then(EveryMemberHasTheBox)
                .ExecuteAsync();
        }

        private void Player_IsPaidSlowly(int index) => _paidSlowly = _players[index];

        [TestMethod]
        public async Task WinningCountsTheBossOnceForEveryMembersHunt()
        {
            await new Spec("Winning the raid counts its boss once for every member's hunt quests")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(TheBossCountedOnceForPlayer_, 0)
                .And(TheBossCountedOnceForPlayer_, 1)
                .ExecuteAsync();
        }

        private void TheBossCountedOnceForPlayer_(int index)
        {
            var id = _players[index].Character.VisualId;
            _questService.Verify(q => q.OnMonsterKilledAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == id),
                It.Is<NpcMonsterDto>(m => m.NpcMonsterVNum == Boss)), Times.Once);
        }

        [TestMethod]
        public async Task AMemberAboveTheLevelRangeWinsReputationButNoBox()
        {
            await new Spec("A member above the raid's level range wins its reputation but not its box")
                .GivenAsync(ATeamOf_Async, 2)
                .And(Player_IsLevel_, 1, (byte)91)
                .AndAsync(TheLeaderStartsAsync)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_Boxes_, 0, BoxesWon)
                .And(Player_Holds_Boxes_, 1, (short)0)
                .And(Player_HasReputation_, 1, (long)ReputationWon)
                .And(Player_WasNotToldOfABox, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHelperBesideThreeRecommendedWinnersGetsTheCertificate()
        {
            await new Spec("A member above the level range who wins beside three members of the recommended level gets the helper reward")
                .GivenAsync(ATeamOf_Async, 4)
                .And(Player_IsLevel_, 3, (byte)91)
                .AndAsync(TheLeaderStartsAsync)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_Certificates_, 3, 1)
                .And(Player_Holds_Certificates_, 0, 0)
                .And(Player_Holds_Boxes_, 3, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOthersAreRewardedWhenAHelpersRewardFails()
        {
            await new Spec("When a helper's reward cannot be given, the other winners still get theirs")
                .Given(AHelpCannotBeRecorded)
                .AndAsync(ATeamOf_Async, 4)
                .And(Player_IsLevel_, 3, (byte)91)
                .AndAsync(TheLeaderStartsAsync)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_Boxes_, 0, BoxesWon)
                .And(Player_Holds_Boxes_, 1, BoxesWon)
                .ExecuteAsync();
        }

        private void AHelpCannotBeRecorded()
        {
            World.Freeze<Mock<IRaidHelpService>>()
                .Setup(h => h.TryRecord(It.IsAny<PlayerComponentBundle>(), It.IsAny<short>()))
                .Throws(new TimeoutException());
            CreateRaids();
        }

        [TestMethod]
        public async Task AHelperBesideTwoRecommendedWinnersGetsNoCertificate()
        {
            await new Spec("A member above the level range gets no helper reward when fewer than three winners were of the recommended level")
                .GivenAsync(ATeamOf_Async, 3)
                .And(Player_IsLevel_, 2, (byte)91)
                .AndAsync(TheLeaderStartsAsync)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_Certificates_, 2, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBoxComesAtARolledRarity()
        {
            await new Spec("The raid's box comes at a rarity rolled between -2 and 6")
                .Given(TheRaidGivesAnEquipmentBox)
                .AndAsync(AStartedRaidOf_Async, 2)
                .And(TheNextBoxRarityIs_, (sbyte)5)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_HoldsABoxOfRarity_, 0, (sbyte)5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBoxComesWithTheRaidBoxLine()
        {
            await new Spec("A member given the raid's box is told so in the chat")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_LastSawInTheChat_, 0, new SayiPacket
                {
                    VisualType = VisualType.Player,
                    VisualId = _players[0].Character.CharacterId,
                    Type = SayColorType.Red,
                    Message = Game18NConstString.RaidBoxReceived
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemGivenBesideTheBoxComesWithTheReceivedItemLine()
        {
            await new Spec("A raid that pays an item beside its box gives it to each winner and names it in the chat")
                .Given(TheRaidPaysAClaw)
                .AndAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_HoldsAClaw, 1)
                .And(Player_LastSawInTheChat_, 1, new SayiPacket
                {
                    VisualType = VisualType.Player,
                    VisualId = _players[1].Character.CharacterId,
                    Type = SayColorType.Yellow,
                    Message = Game18NConstString.ReceivedItem,
                    ArgumentType = 2,
                    Game18NArguments = { Claw }
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCollectorsGuideCanGiveASecondBox()
        {
            await new Spec("A member who knows the Collector's Guide gets a second box when its chance comes up")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .And(Player_KnowsTheCollectorsGuide, 0)
                .And(TheNextRollIs_, 0)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_BoxesInAll, 0, (int)(2 * BoxesWon))
                .And(Player_Holds_BoxesInAll, 1, (int)BoxesWon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWornPieceCanGiveASecondBox()
        {
            await new Spec("A member wearing a piece with a raid box chance gets a second box when its chance comes up")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .And(Player_WearsAPieceWithARaidBoxChance, 0)
                .And(TheNextRollIs_, 0)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_BoxesInAll, 0, (int)(2 * BoxesWon))
                .And(Player_Holds_BoxesInAll, 1, (int)BoxesWon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCollectorsGuideGivesNoSecondBoxOnAMissedRoll()
        {
            await new Spec("The Collector's Guide gives nothing more when its chance does not come up")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .And(Player_KnowsTheCollectorsGuide, 0)
                .And(TheNextRollIs_, CollectorsGuideChance)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_BoxesInAll, 0, (int)BoxesWon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARewardSplitOverTwoStacksShowsBothSlots()
        {
            await new Spec("A reward that tops up a stack and spills into a new slot shows both slots")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .And(Player_Holds_Boxes, 1, 998)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_IsShownSlot_With_, 1, 0, 999)
                .And(Player_IsShownSlot_With_, 1, 1, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenMemberStandsUpTwentySecondsLater()
        {
            await new Spec("A member who falls for the first time is revived with full HP twenty seconds later")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_FallsAsync, 1)
                .WhenAsync(TwentySecondsPassAsync)
                .Then(Player_IsStandingWithFullHp, 1)
                .And(Player_WasInformed_, 1, Game18NConstString.MessageRevivedInTwentySecondWithAnotherDeathAvailable)
                .And(TheRaidIsStillRunning)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberBetweenTwoRoomsWhenTheyShouldStandUpStandsUpOnArriving()
        {
            await new Spec("A fallen member who is in no room as the twenty seconds end is revived once they are in one again")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_FallsAsync, 1)
                .AndAsync(TwentySecondsPassWhilePlayer_IsBetweenRoomsAsync, 1)
                .And(Player_IsStillDown, 1)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(Player_IsStandingWithFullHp, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallIsToldToTheWholeTeam()
        {
            await new Spec("Every member, the fallen one too, is told which teammate fell")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(Player_FallsAsync, 1)
                .Then(Player_WasToldThat_, 0, new Msgi2Packet
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.TeammateDied,
                    ArgumentType = 1,
                    Game18NArguments = new Game18NArguments(1) { _players[1].Character.Name }
                })
                .And(Player_WasToldThat_, 1, new Msgi2Packet
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.TeammateDied,
                    ArgumentType = 1,
                    Game18NArguments = new Game18NArguments(1) { _players[1].Character.Name }
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberDownWhenTheBossFallsStillStandsUp()
        {
            await new Spec("A member who is down when the boss falls stands up twenty seconds after their fall, before the return")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_FallsAsync, 1)
                .AndAsync(TheBossDiesAsync)
                .WhenAsync(TwentySecondsPassAsync)
                .Then(Player_IsStandingWithFullHp, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenMemberWaitsBeforeStandingUp()
        {
            await new Spec("A fallen member is not revived before twenty seconds have passed")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_FallsAsync, 1)
                .WhenAsync(TenSecondsPassAsync)
                .Then(Player_IsStillDown, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASecondFallIsTheLastWarning()
        {
            await new Spec("A member falling a second time is warned the next fall takes them out")
                .GivenAsync(AStartedRaidOf_Async, 3)
                .AndAsync(Player_FallsAndStandsUpAsync, 1)
                .WhenAsync(Player_FallsAsync, 1)
                .Then(Player_WasInformed_, 1, Game18NConstString.MessageRevivedInTwentySecondWithNoMoreDeathsAvailable)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFallThatUsesTheTeamsLastLifeWarnsTheRaidIsAtStake()
        {
            await new Spec("A member falling on the team's last life is warned the next fall cancels the raid")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_FallsAndStandsUpAsync, 0)
                .WhenAsync(Player_FallsAsync, 1)
                .Then(Player_WasInformed_, 1, Game18NConstString.MessageRevivedInTwentySecondWithNoMoreDeathsDuringRaid)
                .And(TheRaidIsStillRunning)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallWithNoLifeLeftLosesTheRaid()
        {
            await new Spec("A fall once the team has used all its lives loses the raid")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_FallsAndStandsUpAsync, 0)
                .AndAsync(Player_FallsAndStandsUpAsync, 1)
                .WhenAsync(Player_FallsAsync, 0)
                .Then(TheRaidEnded_, EndStateType.LivesExhausted)
                .And(NobodyHasTheBox)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidLostOnLivesSendsTheFallenOutFirst()
        {
            await new Spec("A raid lost on lives shows the banner, sends the fallen member out after three seconds and the rest a second later")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_FallsAndStandsUpAsync, 0)
                .AndAsync(Player_FallsAndStandsUpAsync, 1)
                .AndAsync(Player_FallsAsync, 0)
                .Then(Player_SawTheBanner_, 0, RaidBannerType.MemberOut)
                .And(Player_SawTheBanner_, 1, RaidBannerType.MemberOut)
                .WhenAsync(_SecondsPassAsync, 3)
                .Then(Player_IsOutOfTheRaidAndAlive, 0)
                .And(Player_WasTold_, 0, Game18NConstString.DiedAndLeftTeam)
                .And(Player_IsStillInARoomOfTheRaid, 1)
                .WhenAsync(_SecondsPassAsync, 1)
                .Then(Player_IsOutOfTheRaidAndAlive, 1)
                .And(TheTeamIsDissolved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberDisconnectingWithNoLifeLeftLosesTheRaid()
        {
            await new Spec("Once the team has used its last life, a member who disconnects loses the raid for the others")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_FallsAndStandsUpAsync, 0)
                .AndAsync(Player_FallsAndStandsUpAsync, 1)
                .WhenAsync(Player_DisconnectsAsync, 1)
                .Then(TheRaidEnded_, EndStateType.LivesExhausted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADisconnectedMemberLeavesTheTeamOneLifeShort()
        {
            await new Spec("Once a member has lost their connection, the team runs out of lives one fall sooner")
                .GivenAsync(AStartedRaidOf_Async, 3)
                .AndAsync(Player_DisconnectsAsync, 2)
                .AndAsync(Player_FallsAndStandsUpAsync, 0)
                .AndAsync(Player_FallsAndStandsUpAsync, 1)
                .WhenAsync(Player_FallsAsync, 0)
                .Then(TheRaidEnded_, EndStateType.LivesExhausted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTeamIsToldAJoinerAboveTheLevelRangeBringsNoLife()
        {
            await new Spec("The team is told that a member joining above the level range counts in neither lives nor rewards")
                .Given(Player_IsLevel_, 1, (byte)91)
                .WhenAsync(ATeamOf_Async, 2)
                .Then(Player_LastSawInTheChat_, 0, new Sayi2Packet
                {
                    VisualType = VisualType.Player,
                    VisualId = _players[0].Character.CharacterId,
                    Type = SayColorType.Yellow,
                    Message = Game18NConstString.PlayerLevelDoesNotMatchRaidRequirementsToReceiveReward,
                    ArgumentType = 1,
                    Game18NArguments = { _players[1].Character.Name },
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberAboveTheLevelRangeBringsNoLife()
        {
            await new Spec("A member above the level range adds no life, so the team runs out one fall sooner")
                .Given(Player_IsLevel_, 2, (byte)91)
                .AndAsync(AStartedRaidOf_Async, 3)
                .AndAsync(Player_FallsAndStandsUpAsync, 0)
                .AndAsync(Player_FallsAndStandsUpAsync, 1)
                .WhenAsync(Player_FallsAsync, 0)
                .Then(TheRaidEnded_, EndStateType.LivesExhausted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallAboveTheLevelRangeCostsTheTeamNoLife()
        {
            await new Spec("A member above the level range who falls costs the team none of its lives")
                .Given(Player_IsLevel_, 1, (byte)91)
                .AndAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_FallsAndStandsUpAsync, 1)
                .AndAsync(Player_FallsAndStandsUpAsync, 1)
                .WhenAsync(Player_FallsAsync, 0)
                .Then(Player_WasInformed_, 0, Game18NConstString.MessageRevivedInTwentySecondWithNoMoreDeathsDuringRaid)
                .And(TheRaidIsStillRunning)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberAboveTheLevelRangeDisconnectingCostsTheTeamNoLife()
        {
            await new Spec("A member above the level range who disconnects takes no life with them")
                .Given(Player_IsLevel_, 2, (byte)91)
                .AndAsync(AStartedRaidOf_Async, 3)
                .AndAsync(Player_DisconnectsAsync, 2)
                .AndAsync(Player_FallsAndStandsUpAsync, 0)
                .WhenAsync(Player_FallsAsync, 1)
                .Then(Player_WasInformed_, 1, Game18NConstString.MessageRevivedInTwentySecondWithNoMoreDeathsDuringRaid)
                .And(TheRaidIsStillRunning)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AThirdFallTakesAMemberOutOfTheRaid()
        {
            await new Spec("A member falling a third time has used all their lives and leaves the team and the raid")
                .GivenAsync(AStartedRaidOf_Async, 3)
                .AndAsync(Player_FallsAndStandsUpAsync, 2)
                .AndAsync(Player_FallsAndStandsUpAsync, 2)
                .WhenAsync(Player_FallsAsync, 2)
                .Then(Player_WasInformed_, 2, Game18NConstString.FinishedLives)
                .And(Player_IsNotInTheTeam, 2)
                .And(Player_IsOutOfTheRaidAndAlive, 2)
                .And(TheRaidIsStillRunning)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RunningOutOfTimeFails()
        {
            await new Spec("The raid fails when its clock runs out")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(FortyMinutesPassAsync)
                .Then(TheRaidEnded_, EndStateType.Fail)
                .And(NobodyHasTheBox)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADisconnectedMemberLeavesTheTeam()
        {
            await new Spec("A member who disconnects inside the raid is taken out of the team")
                .GivenAsync(AStartedRaidOf_Async, 3)
                .WhenAsync(Player_DisconnectsAsync, 2)
                .Then(Player_IsNotInTheTeam, 2)
                .And(TheRaidIsStillRunning)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MembersDisconnectingTogetherInsideTheRaidAllLeaveTheTeam()
        {
            await new Spec("Members who disconnect at once inside the raid all leave the team, though the first one through tears the raid down")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_StepsOffTheMapWhileDisconnectingAsync, 0)
                .AndAsync(Player_StepsOffTheMapWhileDisconnectingAsync, 1)
                .AndAsync(Player_FinishesDisconnectingAsync, 0)
                .WhenAsync(Player_FinishesDisconnectingAsync, 1)
                .Then(TheStartedTeamIsGone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADisconnectIsToldToTheTeamWhenAnotherMemberIsAlreadyGone()
        {
            await new Spec("A member who disconnects while another member's character is already gone still leaves and is announced")
                .GivenAsync(AStartedRaidOf_Async, 3)
                .And(Player_sCharacterIsGone, 1)
                .WhenAsync(Player_DisconnectsAsync, 2)
                .Then(Player_IsNotInTheTeam, 2)
                .And(Player_ReadsInTheMiddleOfTheScreen__, 0, Game18NConstString.PlayerLeftTeam2, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTeamWindowLeavesOutAMemberWhoGoesWhileItIsDrawn()
        {
            await new Spec("The team window leaves out a member who goes while it is drawn")
                .GivenAsync(ATeamOf_Async, 3)
                .WhenAsync(TheWindowIsRedrawnAsPlayer_GoesAsync, 1)
                .Then(Player_SeesTheTeam_, 2, new[] { 0, 2 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALeaderWhoDisconnectsLeavesWhenTheNextMemberIsAlreadyGone()
        {
            await new Spec("A leader who disconnects while the member next in line is already gone still leaves the team")
                .GivenAsync(ATeamOf_Async, 3)
                .And(Player_sCharacterIsGone, 1)
                .WhenAsync(Player_DisconnectsAsync, 0)
                .Then(Player_sTeamNoLongerHas_, 2, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterThatSaysALineSpeaksItAsItAppears()
        {
            await new Spec("A monster summoned with a line speaks it right after it appears, and the others say nothing")
                .GivenAsync(AStartedRaidWhereTheCubySays_Async, Game18NConstString.ItsAnAmbushSneekyAngels)
                .Then(TheLeaderHeardTheCubySay_, Game18NConstString.ItsAnAmbushSneekyAngels)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillingTheBossRanksTheDamageDealtToIt()
        {
            await new Spec("When the boss dies every member is shown who dealt it the most damage, highest first")
                .GivenAsync(AStartedRaidAgainstTheBossOf_Async, 3)
                .AndAsync(Player_HitsTheBossFor_Async, 2, 2047)
                .AndAsync(Player_HitsTheBossFor_Async, 0, 578566)
                .AndAsync(Player_HitsTheBossFor_Async, 2, 5768)
                .AndAsync(Player_HitsTheBossFor_Async, 1, 552348)
                .WhenAsync(Player_KillsTheBossAsync, 0)
                .Then(EveryMemberIsShownTheRanking_, new[] { (0, 57856, 57), (1, 55234, 54), (2, 780, 0) })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheThreeHighestDamageDealersAreRanked()
        {
            await new Spec("A fourth member who dealt less damage than the other three is left out of the ranking")
                .GivenAsync(AStartedRaidAgainstTheBossOf_Async, 4)
                .AndAsync(Player_HitsTheBossFor_Async, 3, 100)
                .AndAsync(Player_HitsTheBossFor_Async, 0, 400)
                .AndAsync(Player_HitsTheBossFor_Async, 1, 300)
                .AndAsync(Player_HitsTheBossFor_Async, 2, 200)
                .WhenAsync(Player_KillsTheBossAsync, 0)
                .Then(EveryMemberIsShownTheRanking_, new[] { (0, 40, 0), (1, 30, 0), (2, 20, 0) })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyHitsOnTheBossAreRanked()
        {
            await new Spec("Damage dealt to another monster of the raid is not counted in the ranking")
                .GivenAsync(AStartedRaidAgainstTheBossOf_Async, 2)
                .AndAsync(Player_HitsACubyFor_Async, 0, 900000)
                .AndAsync(Player_HitsTheBossFor_Async, 1, 5000)
                .WhenAsync(Player_KillsTheBossAsync, 1)
                .Then(EveryMemberIsShownTheRanking_, new[] { (1, 500, 0) })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonstersHitsOnTheBossAreNotRanked()
        {
            await new Spec("Only the players' own hits count: a hit on the boss from anything else is not ranked")
                .GivenAsync(AStartedRaidAgainstTheBossOf_Async, 2)
                .AndAsync(ACubyHitsTheBossFor_Async, 900000)
                .WhenAsync(Player_KillsTheBossAsync, 0)
                .Then(NobodyIsShownARanking)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHitWhoseDamageEventComesAfterTheKillIsStillRanked()
        {
            await new Spec("A hit applied before the killing blow is ranked even when its damage event is raised after the boss died")
                .GivenAsync(AStartedRaidAgainstTheBossOf_Async, 2)
                .AndAsync(Player_HitsTheBossFor_Async, 1, 1000)
                .WhenAsync(Player_KillsTheBossWithAHitOf_Async, 0, 100)
                .AndAsync(TheDamageEventOfPlayer_sHitOf_IsRaisedAsync, 1, 1000)
                .Then(EveryMemberIsShownTheRanking_, new[] { (1, 100, 0), (0, 10, 0) })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheKillingBlowCountsInFull()
        {
            await new Spec("The killing blow is counted in full, even past the HP the boss had left")
                .GivenAsync(AStartedRaidAgainstTheBossOf_Async, 2)
                .AndAsync(Player_HitsTheBossFor_Async, 1, 1000)
                .WhenAsync(Player_KillsTheBossWithAHitOf_Async, 0, 578566)
                .Then(EveryMemberIsShownTheRanking_, new[] { (0, 57856, 57), (1, 100, 0) })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRankingFollowsTheRewards()
        {
            await new Spec("The ranking comes after the raid's reward is handed out")
                .GivenAsync(AStartedRaidAgainstTheBossOf_Async, 2)
                .AndAsync(Player_HitsTheBossFor_Async, 0, 1000)
                .WhenAsync(Player_KillsTheBossAsync, 0)
                .Then(EveryMemberIsShownTheRankingAfterTheReward)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABossNobodyHitShowsNoRanking()
        {
            await new Spec("A raid won without a player hitting the boss shows no ranking")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(TheRaidEnded_, EndStateType.Success)
                .And(NobodyIsShownARanking)
                .ExecuteAsync();
        }

        private ClientSession Leader => _players[0];

        private Group Team => Leader.Character.Group;

        private ScriptedInstances.ScriptedInstanceRun? _run;
        private Mock<IMessageBus> _bus = new();

        private async Task Player_UsesTheSealAsync(int player)
        {
            var character = _players[player].Character;
            var seal = World.InventoryService.AddItemToPocket(character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(Seal, 1), character.CharacterId)).NotNull().First();
            await _teams.OpenAsync(_players[player], seal);
        }

        private void TheSealHasAHardcoreTwin()
        {
            World.ItemList.RemoveAll(i => i.VNum == Seal);
            World.ItemList.Add(new NosCore.GameObject.Services.ItemGenerationService.Item.Item { Type = NoscorePocketType.Main, VNum = Seal, Effect = ItemEffectType.RaidSeal, EffectValue = 0 });
            World.ItemList.Add(new NosCore.GameObject.Services.ItemGenerationService.Item.Item { Type = NoscorePocketType.Main, VNum = HardcoreSeal, Effect = ItemEffectType.RaidSeal, EffectValue = 0, IsHardcoreRaidSeal = true });
            World.Inject<IItemCatalog>(new ItemCatalog(World.ItemList));
            CreateRaids();
        }

        private async Task Player_UsesTheHardcoreSealAsync(int player)
        {
            var character = _players[player].Character;
            var seal = World.InventoryService.AddItemToPocket(character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(HardcoreSeal, 1), character.CharacterId)).NotNull().First();
            await _teams.OpenAsync(_players[player], seal);
        }

        private void TheTeamIsHardcore() => Assert.IsTrue(Team.IsHardcore);

        private void Player_WasToldTheHardcoreRaidWasCompleted(int player) =>
            PacketAssert.AreEqual(new Msgi2Packet
            {
                Type = MessageType.Default,
                Message = Game18NConstString.STeamHasCompletedTheHardcore,
                ArgumentType = 14,
                Game18NArguments = { Leader.Character.Name, Boss },
            }, _players[player].LastPackets.OfType<Msgi2Packet>().Last(p => p.Message == Game18NConstString.STeamHasCompletedTheHardcore));

        private void TheFamiliesHearOfARaidThatWasHardcore_(bool isHardcore) =>
            _bus.Verify(b => b.PublishAsync(It.Is<RaidWonEvent>(e => e.IsHardcore == isHardcore), It.IsAny<DeliveryOptions?>()), Times.Once);

        private void Player_WasNotToldOfAHardcoreRaid(int player) =>
            Assert.IsFalse(_players[player].LastPackets.OfType<Msgi2Packet>().Any(p => p.Message == Game18NConstString.STeamHasCompletedTheHardcore));

        private void Player_BlocksGroupRequests(int player) => _players[player].Character.GroupRequestBlocked = true;

        private void Player_BlacklistedTheLeader(int player)
        {
            var targetId = _players[player].Character.CharacterId;
            World.BlacklistHub.Setup(s => s.GetBlacklistedAsync(targetId))
                .ReturnsAsync(new List<CharacterRelationStatus> { new() { CharacterId = Leader.Character.CharacterId } });
        }

        private void Player_IsNotAskedToJoin(int player) =>
            Assert.IsFalse(_players[player].LastPackets.OfType<Qnai2Packet>().Any());

        private void TheLeaderIsToldTheTargetBlocksGroups() =>
            Assert.IsTrue(Leader.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.TargetGroupBlocked));

        private void TheLeaderIsToldOfTheBlacklist() =>
            Assert.IsTrue(Leader.LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.AlreadyBlacklisted));

        private Task TheLeaderInvites_Async(int player) =>
            _teams.InviteAsync(Leader, _players[player].Character.CharacterId);

        private Task Player_AnswersTheLeaderAsync(int player) =>
            _teams.JoinAsync(_players[player], Leader.Character.CharacterId);

        private Task Player_LeavesAsync(int player) => _teams.LeaveAsync(_players[player]);

        private Task Player_StepsOnTheGateAsync(int player) => _gate.UseGateAsync(_players[player]);

        private void Player_StandsOn_(int player, int x, int y)
        {
            var character = _players[player].Character;
            (character.PositionX, character.PositionY) = ((short)x, (short)y);
        }

        private void Player_WouldComeBackOn_(int player, int x, int y) =>
            Assert.AreEqual(((short)x, (short)y), (_players[player].Character.MapX, _players[player].Character.MapY));

        private void TheLeaderWalksAwayFromTheGate() => Leader.Character.PositionX = 9;

        private void Player_IsAskedToOpenTheRaid(int player) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<QnaiPacket>()
                .Any(s => s.Question == Game18NConstString.AskCreateRaidMap && s.YesPacket is MkRaidPacket));

        private void TheClockAdvances_Seconds(int seconds) => World.Clock.Advance(Duration.FromSeconds(seconds));

        private Task TheLeaderListsTheTeamAsync() => _board.ListAsync(Leader);

        private Task Player_UnlistsTheTeamAsync(int player) => _board.UnlistAsync(_players[player]);

        private void TheTeamIsStillListed() => Assert.IsTrue(Team.Listed);

        private void Players_AreInAParty(int[] players)
        {
            var party = new Group(GroupType.Group, World.SessionGroupFactory);
            foreach (var player in players)
            {
                _players[player].Character.JoinGroup(party);
            }
        }

        private void Player_WaitsForAnArenaMatch(int player)
        {
            var id = _players[player].Character.CharacterId;
            World.Create<ISignUpService>().Add(Mock.Of<ISignUpList>(l => l.SignedUpAs == Engagement.WaitingForArenaMatch && l.Holds(id)));
        }

        private void Player_StillHasTheSeal(int player) =>
            Assert.AreEqual(1, _players[player].Character.Inventory.CountItem(Seal));

        private void TheLeaderSaidInTheChat_(Game18NConstString message) =>
            Assert.IsTrue(Leader.LastPackets.OfType<SayiPacket>().Any(s => s.Message == message));

        private void Player_LeadsTheTeamOf_(int player, int members)
        {
            Player_LeadsTheTeam(player);
            Assert.AreEqual(members, _players[player].Character.Group.Count);
        }

        private void Player_ReadsInYellow_(int player, Game18NConstString message) =>
            PacketAssert.AreEqual(_players[player].Character.GenerateSayi(SayColorType.Yellow, message),
                _players[player].LastPackets.OfType<SayiPacket>().Single(p => p.Message == message));

        private void Player_ReadsNothing(int player) =>
            Assert.IsFalse(_players[player].LastPackets.Any(p => p is Msgi2Packet or Sayi2Packet));

        private void Player_ReadsInTheMiddleOfTheScreen__(int player, Game18NConstString message, int about) =>
            PacketAssert.AreEqual(new Msgi2Packet
            {
                Type = MessageType.Default, Message = message, ArgumentType = 1, Game18NArguments = new Game18NArguments(1) { _players[about].Character.Name }
            }, _players[player].LastPackets.OfType<Msgi2Packet>().Single(p => p.Message == message));

        private void Player_ReadsInRed__(int player, Game18NConstString message, int about) =>
            PacketAssert.AreEqual(_players[player].Character.GenerateSayi2(SayColorType.Red, message, 1, _players[about].Character.Name),
                _players[player].LastPackets.OfType<Sayi2Packet>().Single(p => p.Message == message));

        private Task TheLeaderUnlistsTheTeamAsync() => _board.UnlistAsync(Leader);

        private Task Player_OpensTheBoardAsync(int player) => _board.ShowAsync(_players[player]);

        private Task Player_JoinsFromTheBoardAsync(int player) =>
            _board.JoinListedAsync(_players[player], Leader.Character.Name);

        private Task Player_ClicksTheTeamAsync(int player) => _board.ShowTeamAsync(_players[player], Leader.Character.Name);

        private void Player_SeesTheListedTeam_(int player, int[] members)
        {
            var team = _players[player].LastPackets.OfType<RdlstvPacket>().Single();
            Assert.AreEqual(Team.Raid?.Definition?.Id, team.RaidId);
            Assert.AreEqual(Team.Raid?.EffectiveLevelMinimum ?? 0, team.LevelMinimum);
            Assert.AreEqual(Team.Raid?.EffectiveLevelMaximum ?? 0, team.LevelMaximum);
            CollectionAssert.AreEqual(members.Select(m => _players[m].Character.Name).ToList(),
                (team.Members ?? []).Select(m => m?.Name).ToList());
        }

        private void Player_SeesNoListedTeam(int player) =>
            Assert.IsFalse(_players[player].LastPackets.OfType<RdlstvPacket>().Any());

        private void Player_SeesTheTeam_(int player, int[] members)
        {
            var window = _players[player].LastPackets.OfType<RdlstPacket>().Last();
            CollectionAssert.AreEqual(members.Select(s => _players[s].Character.CharacterId).ToList(),
                window.Members.NotNull().Select(s => s.NotNull().CharacterId).ToList());
        }

        private void Player_ShowsFalls_(int player, int falls)
        {
            var id = _players[player].Character.CharacterId;
            var window = Leader.LastPackets.OfType<RdlstPacket>().Last();
            Assert.AreEqual(falls, window.Members.NotNull().Single(s => s.NotNull().CharacterId == id).NotNull().Deaths);
        }

        private void Player_SeesTheLeaderOnTheBoard(int player)
        {
            var board = _players[player].LastPackets.OfType<ServerRlPacket>().Last();
            Assert.AreEqual(Leader.Character.Name, board.Teams.NotNull().Single().NotNull().LeaderName);
        }

        private void Player_SeesAnEmptyBoard(int player) =>
            Assert.AreEqual(0, _players[player].LastPackets.OfType<ServerRlPacket>().Last().Teams.NotNull().Count);

        private Task TheLeaderKicks_Async(int player) => _teams.KickAsync(Leader, _players[player].Character.CharacterId, true);

        [TestMethod]
        public async Task EveryMemberSeesTheStartBannerAndTheCounters()
        {
            await new Spec("Entering the raid shows each member the start banner, the boss to kill and the team's lives")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(TheTeamEntersTheRaidAsync)
                .Then(Player_SawTheBanner_, 0, RaidBannerType.Started)
                .And(Player_SawTheBanner_, 1, RaidBannerType.Started)
                .And(Player_LastSawTheCounters_, 1, new RaidmbfPacket { MonsterGoal = 1, MonstersLeft = 1, SecondGoal = 1, SecondGoalLeft = 1, LivesLeft = 2, Lives = 2, Unknown = HudValue })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillingTheBossCountsItAndShowsTheEndBanner()
        {
            await new Spec("Killing the boss brings its counter to zero and shows every member the end banner")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_LastSawTheCounters_, 1, new RaidmbfPacket { MonsterGoal = 1, MonstersLeft = 0, SecondGoal = 1, SecondGoalLeft = 1, LivesLeft = 2, Lives = 2, Unknown = HudValue })
                .And(Player_SawTheBanner_, 0, RaidBannerType.BossDefeated)
                .And(Player_SawTheBanner_, 1, RaidBannerType.BossDefeated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLeversToPullAreCountedFromTheStart()
        {
            await new Spec("The levers a raid's objective counts are shown to every member as soon as they are placed")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(Player_LastSawTheCounters_, 1, new RaidmbfPacket { MonsterGoal = 1, MonstersLeft = 1, SecondGoal = 1, SecondGoalLeft = 1, LivesLeft = 2, Lives = 2, Unknown = HudValue })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PullingALeverTheRaidCountsTakesItOffTheCounter()
        {
            await new Spec("Pulling a lever an objective counts shows every member one lever fewer to operate")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(Player_PullsTheLeverAsync, 0)
                .Then(Player_LastSawTheCounters_, 1, new RaidmbfPacket { MonsterGoal = 1, MonstersLeft = 1, SecondGoal = 1, SecondGoalLeft = 0, LivesLeft = 2, Lives = 2, Unknown = HudValue })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALeverIsAnsweredOnTheNextTick()
        {
            await new Spec("What a raid's lever brings waits for the next one-second tick")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(Player_PullsTheLeverAsync, 0)
                .Then(TheLeverWasAnswered_Times, 0)
                .AndAsync(ASecondPassesAsync)
                .And(TheLeverWasAnswered_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWinComesOnTheSecondTickAfterTheBossFalls()
        {
            await new Spec("A boss counts as dead a second and a half after its fall, so the raid is won on the second tick")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossHasJustDiedAsync)
                .AndAsync(ASecondPassesAsync)
                .Then(TheRaidIsStillRunning)
                .AndAsync(ASecondPassesAsync)
                .And(TheRaidEnded_, EndStateType.Success)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStepAfterTheWinIsCountedFromTheWin()
        {
            await new Spec("What a script asks for six seconds after the win comes six seconds after the banner, not after the fall")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .AndAsync(_SecondsPassAsync, 5)
                .Then(TheStepAfterTheWinRan_Times, 0)
                .AndAsync(ASecondPassesAsync)
                .And(TheStepAfterTheWinRan_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALostRaidTakesNoStepAfterTheWin()
        {
            await new Spec("A raid lost on its lives runs nothing that was asked for after a win")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .And(TheScriptAsksForAStepAfterTheWin)
                .WhenAsync(TheTeamRunsOutOfLivesAsync)
                .AndAsync(_SecondsPassAsync, 7)
                .Then(TheStepAfterTheWinRan_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWinHeldBackIsNotLostWithTheLastLives()
        {
            await new Spec("Once the boss has fallen the raid is won, even if the team runs out of lives before the banner")
                .GivenAsync(AStartedRaidAgainstTheBossOf_Async, 2)
                .WhenAsync(Player_HasJustKilledTheBossWithAHitOf_Async, 0, 100)
                .AndAsync(TheTeamRunsOutOfLivesAsync)
                .Then(TheRaidEnded_, EndStateType.Success)
                .And(EveryMemberIsShownTheRanking_, new[] { (0, 10, 0) })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PullingACountedLeverAnnouncesTheNextGoal()
        {
            await new Spec("Pulling a lever the raid counts tells every member there is a new goal, and nothing about the lever itself")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(Player_PullsTheLeverAsync, 0)
                .Then(Player_WasTold_, 1, Game18NConstString.NewGoal)
                .And(Player_WasNotTold_, 1, Game18NConstString.LeverHasBeenPulled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SwitchingACountedLeverBackOffAnnouncesNoGoal()
        {
            await new Spec("Switching a counted lever back off announces no new goal")
                .Given(TheLeverSwitchesBackAndForth)
                .AndAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_PullsTheLeverAsync, 0)
                .And(Player_ForgetsWhatTheySaw, 1)
                .WhenAsync(Player_PullsTheLeverAsync, 0)
                .Then(Player_WasNotTold_, 1, Game18NConstString.NewGoal)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KillingACountedMonsterAnnouncesTheNextGoal()
        {
            await new Spec("A kill the monster counter waits for tells every member there is a new goal")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_WasTold_, 1, Game18NConstString.NewGoal)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WinningTheRaidPaysReputation()
        {
            await new Spec("Every member of a team that wins the raid gains its reputation")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_HasReputation_, 0, (long)ReputationWon)
                .And(Player_HasReputation_, 1, (long)ReputationWon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALostRaidPaysNoReputation()
        {
            await new Spec("A team whose clock runs out gains no reputation")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(FortyMinutesPassAsync)
                .Then(Player_HasReputation_, 0, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EachFallCostsTheTeamALife()
        {
            await new Spec("Each fall takes one of the team's lives, and standing up again gives none back")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(Player_FallsAndStandsUpAsync, 1)
                .WhenAsync(Player_FallsAsync, 0)
                .Then(Player_LastSawTheCounters_, 1, new RaidmbfPacket { MonsterGoal = 1, MonstersLeft = 1, SecondGoal = 1, SecondGoalLeft = 1, LivesLeft = 0, Lives = 2, Unknown = HudValue })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberLeavingARaidUnderWayCostsTheTeamNoLife()
        {
            await new Spec("A member who leaves the raid while it runs leaves the team all of its lives")
                .GivenAsync(AStartedRaidOf_Async, 3)
                .WhenAsync(Player_LeavesAsync, 2)
                .Then(Player_LastSawTheCounters_, 1, new RaidmbfPacket { MonsterGoal = 1, MonstersLeft = 1, SecondGoal = 1, SecondGoalLeft = 1, LivesLeft = 3, Lives = 3, Unknown = HudValue })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberDisconnectingFromARaidUnderWayCostsTheTeamALife()
        {
            await new Spec("A member who disconnects while the raid runs takes one of the team's lives with them")
                .GivenAsync(AStartedRaidOf_Async, 3)
                .AndAsync(Player_FallsAndStandsUpAsync, 0)
                .WhenAsync(Player_DisconnectsAsync, 2)
                .Then(Player_LastSawTheCounters_, 1, new RaidmbfPacket { MonsterGoal = 1, MonstersLeft = 1, SecondGoal = 1, SecondGoalLeft = 1, LivesLeft = 1, Lives = 3, Unknown = HudValue })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ArrivingShowsTheBossBar()
        {
            await new Spec("A member arriving in the boss's room is shown its HP bar")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(Player_ArrivesAsync, 1)
                .Then(Player_SawTheBossBar_Times, 1, 1)
                .And(Player_LastSawTheBossBarAt_Hp, 1, BossMaxHp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBossBarFollowsItsHp()
        {
            await new Spec("The boss's HP bar is shown to its room every second with its HP")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .And(TheRoomIsWatchedBy_, 1)
                .AndAsync(TheBossIsDownTo_Hp, 4)
                .WhenAsync(ASecondPassesAsync)
                .Then(Player_SawTheBossBar_Times, 1, 1)
                .And(Player_LastSawTheBossBarAt_Hp, 1, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenBossShowsItsBarOnceMoreEmpty()
        {
            await new Spec("A boss that has fallen shows its bar one last time with no HP, then no more")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .And(TheRoomIsWatchedBy_, 1)
                .AndAsync(TheBossFallsAsync)
                .WhenAsync(ASecondPassesAsync)
                .AndAsync(ASecondPassesAsync)
                .Then(Player_SawTheBossBar_Times, 1, 1)
                .And(Player_LastSawTheBossBarAt_Hp, 1, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringTheRaidShowsTheTeamHud()
        {
            await new Spec("A member's first room closes the team window and shows the team's HUD with every member's HP and MP")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(TheTeamEntersTheRaidAsync)
                .Then(Player_LastSaw_, 1, new IPacket[]
                {
                    new RaidPacket { Type = 1, Value = 0 }, new RdlstPacket(), new RaidPacket { Type = 5, Value = 0 },
                    new RaidPacket { Type = 4 }, new RaidMemberStatsPacket()
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryMemberSeesTheTeamsHpAndMpEverySecond()
        {
            await new Spec("Every second, each member inside is shown every member's HP and MP in percent, in team order")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(EveryMemberIsAtFullHpAndMpAsync)
                .AndAsync(Player_IsAtHalfHpAndAQuarterMpAsync, 1)
                .WhenAsync(ASecondPassesAsync)
                .Then(Player_LastSawTheTeamAt_, 0, new[] { "100.100", "50.25" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTeamsHpAndMpStayShownUntilTheMembersAreSentBack()
        {
            await new Spec("After the win the members are still shown the team's HP and MP until they are sent back")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(EveryMemberIsAtFullHpAndMpAsync)
                .AndAsync(TheBossDiesAsync)
                .And(Player_ForgetsWhatTheySaw, 0)
                .WhenAsync(ASecondPassesAsync)
                .Then(Player_LastSawTheTeamAt_, 0, new[] { "100.100", "100.100" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheEndOfTheRaidTakesEachMemberOutOfTheTeamAsTheyAreSentBack()
        {
            await new Spec("When the members are sent back after the win, each leaves the team and has the raid HUD cleared")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(TheBossDiesAsync)
                .And(Player_ForgetsWhatTheySaw, 0)
                .WhenAsync(TheReturnDelayPassesAsync)
                .Then(Player_LastSaw_, 0, new IPacket[] { new RaidPacket { Type = 2, Value = NoLeader }, HudCleared })
                .And(Player_IsOutOfTheRaidAndAlive, 0)
                .And(TheTeamIsDissolved)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheTeamStaysTogetherUntilItIsSentBack()
        {
            await new Spec("The win itself does not break up the team")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_IsInTheTeam, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASealUsedAfterAWinOffersToInviteTheLastTeamAgain()
        {
            await new Spec("A player who won a raid is asked, on opening the next team, whether to invite the last team again")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .AndAsync(TheBossDiesAsync)
                .AndAsync(TheReturnDelayPassesAsync)
                .And(Player_ForgetsWhatTheySaw, 0)
                .WhenAsync(Player_UsesTheSealAsync, 0)
                .Then(Player_IsAskedToInviteTheLastTeamAgain, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFirstSealDoesNotOfferALastTeam()
        {
            await new Spec("A player who has not won a raid since logging in is not asked about a last team")
                .WhenAsync(Player_UsesTheSealAsync, 0)
                .Then(Player_IsNotAskedToInviteTheLastTeamAgain, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLeaderAgreeingIsToldToInviteTheLastTeam()
        {
            await new Spec("When the leader agrees, the client is told to invite the members it remembers")
                .GivenAsync(Player_UsesTheSealAsync, 0)
                .WhenAsync(Player_AgreesToInviteTheLastTeamAsync, 0)
                .Then(Player_IsToldToInviteTheLastTeam, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheLeaderInvitesTheLastTeam()
        {
            await new Spec("A member who is not the leader cannot invite their last team into it")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(Player_AgreesToInviteTheLastTeamAsync, 1)
                .Then(Player_IsNotToldToInviteTheLastTeam, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStartedRaidTakesNoLastTeam()
        {
            await new Spec("Once the raid has started, the leader cannot invite the last team")
                .GivenAsync(AStartedRaidOf_Async, 2)
                .WhenAsync(Player_AgreesToInviteTheLastTeamAsync, 0)
                .Then(Player_IsNotToldToInviteTheLastTeam, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAct6TeamUsesTheAct6TeamWindow()
        {
            await new Spec("An Act 6 raid's team is shown with rdlstf and raidf")
                .Given(TheRaidIsInAct6)
                .WhenAsync(ATeamOf_Async, 2)
                .Then(Player_LastSawTheAct6TeamLedByTheLeader, 1)
                .And(Player_SawTheAct6TeamWindow, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EnteringAnAct6RaidShowsItsTeamHud()
        {
            await new Spec("An Act 6 raid closes the team window before the move and shows the members' HP and MP with raidfhp and raidfmp")
                .Given(TheRaidIsInAct6)
                .AndAsync(ATeamOf_Async, 2)
                .And(Player_ForgetsWhatTheySaw, 1)
                .WhenAsync(TheTeamEntersTheRaidAsync)
                .Then(Player_FirstSaw_, 1, new RaidfPacket { Type = 1, Value = 0 })
                .And(Player_LastSaw_, 1, new IPacket[]
                {
                    new RdlstfPacket(), new RaidfPacket { Type = 5, Value = 0 }, new RaidfPacket { Type = 4 },
                    new RaidfhpPacket(), new RaidfmpPacket()
                })
                .And(Player_SawNoOrdinaryRaidPacket, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAct6RaidCanKeepTheOrdinaryTeamPackets()
        {
            await new Spec("Erenia closes the team window before the move like Zenas, but with raid, rdlst and raid 3")
                .Given(TheRaidIsInAct6WithTheOrdinaryTeamPackets)
                .AndAsync(ATeamOf_Async, 2)
                .And(Player_ForgetsWhatTheySaw, 1)
                .WhenAsync(TheTeamEntersTheRaidAsync)
                .Then(Player_FirstSaw_, 1, new RaidPacket { Type = 1, Value = 0 })
                .And(Player_LastSaw_, 1, new IPacket[]
                {
                    new RdlstPacket(), new RaidPacket { Type = 5, Value = 0 }, new RaidPacket { Type = 4 }, new RaidMemberStatsPacket()
                })
                .And(Player_SawNoRaidfPacket, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheEndOfAnAct6RaidClearsItsTeamWithRaidf()
        {
            await new Spec("When an Act 6 raid's members are sent back, the team is closed with raidf")
                .Given(TheRaidIsInAct6)
                .AndAsync(AStartedRaidOf_Async, 2)
                .AndAsync(TheBossDiesAsync)
                .And(Player_ForgetsWhatTheySaw, 0)
                .WhenAsync(TheReturnDelayPassesAsync)
#pragma warning disable NosCorePacketMinusOne // raidf's value is optional: null drops the field, and the client needs the -1.
                .Then(Player_LastSaw_, 0, new IPacket[] { new RaidfPacket { Type = 2, Value = NoLeader }, HudCleared })
                .ExecuteAsync();
#pragma warning restore NosCorePacketMinusOne
        }

        private static readonly EventPacket HudCleared = new()
        {
            Type = EventPacketType.ClearTimeSpaceUI,
            State = EventTimerState.Running
        };

        private void TheLeverSwitchesBackAndForth() => _raid.LeverToggles = true;

        private void TheRaidIsInAct6() => _raid = new Raid(inAct6: true);

        private void TheRaidIsInAct6WithTheOrdinaryTeamPackets() => _raid = new Raid(inAct6: true, raidfPackets: false);

        private void Player_SawNoRaidfPacket(int player) =>
            Assert.IsFalse(RaidPackets(player).Any(p => p is RaidfPacket or RdlstfPacket or RaidfhpPacket or RaidfmpPacket));

        private void Player_ForgetsWhatTheySaw(int player) => _players[player].LastPackets.Clear();

        private void Player_IsAskedToInviteTheLastTeamAgain(int player) =>
            PacketAssert.AreEqual(new QnaiPacket
            {
                YesPacket = new NosCore.Packets.ClientPackets.Event.ReinvitePacket(),
                Question = Game18NConstString.DoYouWantToInviteThe
            }, _players[player].LastPackets.OfType<QnaiPacket>().Single());

        private void Player_IsNotAskedToInviteTheLastTeamAgain(int player) =>
            Assert.IsFalse(_players[player].LastPackets.OfType<QnaiPacket>().Any(p => p.Question == Game18NConstString.DoYouWantToInviteThe));

        private Task Player_AgreesToInviteTheLastTeamAsync(int player) => _teams.ReinviteAsync(_players[player]);

        private void Player_IsToldToInviteTheLastTeam(int player) =>
            PacketAssert.AreEqual(new ReinvitePacket(), _players[player].LastPackets.OfType<ReinvitePacket>().Single());

        private void Player_IsNotToldToInviteTheLastTeam(int player) =>
            Assert.IsFalse(_players[player].LastPackets.OfType<ReinvitePacket>().Any());

        private async Task EveryMemberIsAtFullHpAndMpAsync()
        {
            foreach (var character in _players.Take(2).Select(s => s.Character))
            {
                await character.MapInstance.Executor.RunAsync(() =>
                {
                    character.Hp = character.MaxHp;
                    character.Mp = character.MaxMp;
                    return Task.CompletedTask;
                });
            }
        }

        private async Task Player_IsAtHalfHpAndAQuarterMpAsync(int player)
        {
            var character = _players[player].Character;
            await character.MapInstance.Executor.RunAsync(() =>
            {
                character.Hp = (character.MaxHp + 1) / 2;
                character.Mp = (character.MaxMp + 3) / 4;
                return Task.CompletedTask;
            });
        }

        // The raid team and HUD packets a player was shown, in order.
        private List<IPacket> RaidPackets(int player) =>
            _players[player].LastPackets
                .Where(p => p is RaidPacket or RaidfPacket or RdlstPacket or RdlstfPacket or RaidMemberStatsPacket
                    or RaidfhpPacket or RaidfmpPacket or EventPacket { Type: EventPacketType.ClearTimeSpaceUI })
                .OfType<IPacket>()
                .ToList();

        // A team state or a cleared HUD must match field for field; a list packet only has to come in its place.
        private static void AssertSame(IPacket expected, IPacket actual)
        {
            if (expected is RaidPacket or RaidfPacket or EventPacket)
            {
                PacketAssert.AreEqual(expected, actual);
                return;
            }

            Assert.AreEqual(expected.GetType(), actual.GetType());
        }

        private void Player_LastSaw_(int player, IPacket[] expected)
        {
            var seen = RaidPackets(player);
            Assert.IsTrue(seen.Count >= expected.Length);
            var last = seen.Skip(seen.Count - expected.Length).ToList();
            for (var i = 0; i < expected.Length; i++)
            {
                AssertSame(expected[i], last[i]);
            }
        }

        private void Player_FirstSaw_(int player, IPacket expected) => AssertSame(expected, RaidPackets(player).First());

        private void Player_SawNoOrdinaryRaidPacket(int player) =>
            Assert.IsFalse(RaidPackets(player).Any(p => p is RaidPacket or RdlstPacket or RaidMemberStatsPacket));

        private void Player_LastSawTheAct6TeamLedByTheLeader(int player) =>
            Player_LastSaw_(player, new IPacket[]
            {
                new RaidfPacket { Type = 2, Value = Leader.Character.CharacterId },
                new RaidfPacket { Type = 1, Value = 1 },
                new RdlstfPacket()
            });

        private void Player_SawTheAct6TeamWindow(int player)
        {
            Assert.IsTrue(_players[player].LastPackets.OfType<RdlstfPacket>().Any());
            Assert.IsFalse(_players[player].LastPackets.OfType<RdlstPacket>().Any());
        }

        private void Player_LastSawTheTeamAt_(int player, string[] percents)
        {
            var stats = _players[player].LastPackets.OfType<RaidMemberStatsPacket>().Last();
            CollectionAssert.AreEqual(_players.Take(percents.Length).Select(s => s.Character.CharacterId).ToList(),
                stats.Members.NotNull().Select(m => m.NotNull().CharacterId).ToList());
            Assert.AreEqual(string.Join(" ", percents),
                string.Join(" ", stats.Members.NotNull().Select(m => $"{m.NotNull().HpPercent}.{m.NotNull().MpPercent}")));
        }

        // The arrival a map change raises is not dispatched here, so the test raises it.
        private async Task TheTeamEntersTheRaidAsync()
        {
            await TheLeaderStartsAsync();
            foreach (var player in Enumerable.Range(0, 2))
            {
                await Player_ArrivesAsync(player);
            }
        }

        private Task Player_ArrivesAsync(int player) =>
            Run.EnteredAsync(_players[player], _players[player].Character.MapInstance.MapInstanceId);

        private void TheRoomIsWatchedBy_(int player)
        {
            var watcher = _players[player];
            var room = new Mock<ISessionGroup>();
            room.Setup(s => s.Broadcast(It.IsAny<IPacket[]>()))
                .Callback<IPacket[]>(Receive).Returns(Task.CompletedTask);
            room.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((packets, _) => Receive(packets)).Returns(Task.CompletedTask);
            watcher.Character.MapInstance.Sessions = room.Object;

            void Receive(IPacket[] packets)
            {
                foreach (var packet in packets)
                {
                    watcher.LastPackets.Enqueue(packet);
                }
            }
        }

        private void Player_SawTheBanner_(int player, RaidBannerType type) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<RaidbfPacket>().Any(p => p.Type == type && p.Unknown == HudValue));

        private void Player_LastSawTheCounters_(int player, RaidmbfPacket expected) =>
            PacketAssert.AreEqual(expected, _players[player].LastPackets.OfType<RaidmbfPacket>().Last());

        private void Player_LastSawTheBossBarAt_Hp(int player, int hp)
        {
            var bar = _players[player].LastPackets.OfType<RbossPacket>().Last();
            Assert.AreEqual(hp, bar.CurrentHp);
            Assert.AreEqual(BossMaxHp, bar.MaxHp);
            Assert.AreEqual(Boss, bar.VNum);
        }

        private void Player_SawTheBossBar_Times(int player, int times) =>
            Assert.AreEqual(times, _players[player].LastPackets.OfType<RbossPacket>().Count());

        private Task TheBossIsDownTo_Hp(int hp) => OnTheBossAsync(boss => boss.Hp = hp);

        private Task TheBossFallsAsync() => OnTheBossAsync(boss =>
        {
            boss.Hp = 0;
            boss.IsAlive = false;
        });

        private async Task OnTheBossAsync(Action<MonsterComponentBundle> change)
        {
            var room = Leader.Character.MapInstance;
            await room.Executor.RunAsync(() =>
            {
                change(room.EnumerateMonsters().Single(m => m.VNum == Boss));
                return Task.CompletedTask;
            });
        }

        private async Task ASecondPassesAsync()
        {
            World.Clock.Advance(Duration.FromSeconds(1));
            await Run.TickAsync();
        }

        private async Task ATeamOf_Async(int size)
        {
            await Player_UsesTheSealAsync(0);
            for (var i = 1; i < size; i++)
            {
                await TheLeaderInvites_Async(i);
                await Player_AnswersTheLeaderAsync(i);
            }
        }

        private async Task TheLeaderStartsAsync()
        {
            await _gate.StartAsync(Leader);
            _run = Team.RaidRun;
        }

        private async Task AStartedRaidOf_Async(int size)
        {
            await ATeamOf_Async(size);
            await TheLeaderStartsAsync();
            Assert.IsNotNull(_run);
        }

        private ScriptedInstances.ScriptedInstanceRun Run => _run.NotNull();

        private Task Player_PullsTheLeverAsync(int player) =>
            Run.UseButtonAsync(Run.Rooms.Values.First(), Lever, _players[player].Character.VisualId);

        private async Task TheBossDiesAsync()
        {
            await TheBossHasJustDiedAsync();
            await TheBossCountsAsDeadAsync();
        }

        private Task TheTeamRunsOutOfLivesAsync() => Run.RunOutOfLivesAsync();

        private Task TheBossHasJustDiedAsync() => Run.MonsterKilledAsync(Run.Rooms.Values.First(), Boss);

        private async Task TheBossCountsAsDeadAsync()
        {
            await ASecondPassesAsync();
            await ASecondPassesAsync();
        }

        private void TheScriptAsksForAStepAfterTheWin() => Run.AfterWin(TimeSpan.FromSeconds(6), _raid.CountAStep);

        private void TheStepAfterTheWinRan_Times(int times) => Assert.AreEqual(times, _raid.StepsAfterTheWin);

        private void TheLeverWasAnswered_Times(int times) => Assert.AreEqual(times, _raid.LeverAnswers);

        private async Task AStartedRaidAgainstTheBossOf_Async(int size)
        {
            _raid.Spawns = [new MonsterSpawn(Boss, new Spot(1, 1), IsBoss: true), new MonsterSpawn(Cuby, new Spot(3, 1))];
            _members = size;
            await AStartedRaidOf_Async(size);
        }

        private int _members;

        private async Task AStartedRaidWhereTheCubySays_Async(Game18NConstString line)
        {
            _raid.Spawns = [new MonsterSpawn(Boss, new Spot(1, 1), IsBoss: true), new MonsterSpawn(Cuby, new Spot(3, 1), Says: line)];
            await AStartedRaidOf_Async(2);
        }

        private void TheLeaderHeardTheCubySay_(Game18NConstString line)
        {
            var cuby = Monster(Cuby);
            var packets = Leader.Character.MapInstance.LastPackets.ToList();
            var said = packets.OfType<SayiPacket>().Where(p => p.VisualType == VisualType.Monster).ToList();
            Assert.AreEqual(1, said.Count);
            Assert.AreEqual(cuby.VisualId, said[0].VisualId);
            Assert.AreEqual(line, said[0].Message);
            Assert.AreEqual(SayColorType.Default, said[0].Type);
            var appeared = packets.FindIndex(p => p is InPacket { VisualType: VisualType.Monster } inPacket && inPacket.VisualId == cuby.VisualId);
            Assert.IsTrue(appeared >= 0 && packets.IndexOf(said[0]) == appeared + 1);
        }

        private MonsterComponentBundle Monster(short vNum) =>
            Leader.Character.MapInstance.EnumerateMonsters().Single(s => s.VNum == vNum);

        private void Lands(IAliveEntity origin, IAliveEntity target, int damage) =>
            World.Create<ScriptedInstances.RaidDamageService>().Landed(origin, target, damage);

        private Task Player_HitsTheBossFor_Async(int player, int damage)
        {
            Lands(_players[player].Character, Monster(Boss), damage);
            return Task.CompletedTask;
        }

        private Task Player_HitsACubyFor_Async(int player, int damage)
        {
            Lands(_players[player].Character, Monster(Cuby), damage);
            return Task.CompletedTask;
        }

        private Task ACubyHitsTheBossFor_Async(int damage)
        {
            Lands(Monster(Cuby), Monster(Boss), damage);
            return Task.CompletedTask;
        }

        private Task Player_KillsTheBossAsync(int player) => Player_KillsTheBossWithAHitOf_Async(player, 0);

        private async Task Player_KillsTheBossWithAHitOf_Async(int player, int damage)
        {
            await Player_HasJustKilledTheBossWithAHitOf_Async(player, damage);
            await TheBossCountsAsDeadAsync();
        }

        private Task Player_HasJustKilledTheBossWithAHitOf_Async(int player, int damage)
        {
            var boss = Monster(Boss);
            Lands(_players[player].Character, boss, damage);
            return World.Create<TimeSpaceProgressHandler>().Handle(new EntityDiedEvent(boss, _players[player].Character));
        }

        // The damage event of a blow the queue applied before the kill can be raised after the death is handled.
        private Task TheDamageEventOfPlayer_sHitOf_IsRaisedAsync(int player, int damage) =>
            World.Create<TimeSpaceProgressHandler>().Handle(
                new EntityDamagedEvent(_players[player].Character, Monster(Boss), damage, false, BossMaxHp - 1,
                    BossMaxHp - 1 + damage));

        private void EveryMemberIsShownTheRanking_((int Player, int Score, int Percent)[] ranking)
        {
            var expected = new HcscorePacket
            {
                Ranking = ranking.Select(s => (HcscoreSubPacket?)new HcscoreSubPacket
                {
                    Class = _players[s.Player].Character.Class,
                    Name = _players[s.Player].Character.Name,
                    Gender = _players[s.Player].Character.Gender,
                    Score = s.Score,
                    DamagePercent = (byte)s.Percent
                }).ToList()
            };
            foreach (var player in _players.Take(_members))
            {
                PacketAssert.AreEqual(expected, player.LastPackets.OfType<HcscorePacket>().Single());
            }
        }

        private void EveryMemberIsShownTheRankingAfterTheReward()
        {
            foreach (var player in _players.Take(_members))
            {
                var packets = player.LastPackets.ToList();
                var ranking = packets.FindIndex(s => s is HcscorePacket);
                var reward = packets.FindLastIndex(s => s is SayiPacket { Message: Game18NConstString.RaidBoxReceived });
                Assert.IsTrue(reward >= 0 && ranking > reward);
            }
        }

        private void NobodyIsShownARanking() =>
            Assert.IsFalse(_players.Any(s => s.LastPackets.OfType<HcscorePacket>().Any()));

        private async Task Player_FallsAsync(int player)
        {
            var character = _players[player].Character;
            await character.MapInstance.Executor.RunAsync(() =>
            {
                character.Hp = 0;
                character.IsAlive = false;
                return Task.CompletedTask;
            });
            await Run.PlayerDownAsync(character);
        }

        private async Task Player_FallsAndStandsUpAsync(int player)
        {
            await Player_FallsAsync(player);
            await TwentySecondsPassAsync();
        }

        private async Task TenSecondsPassAsync()
        {
            World.Clock.Advance(Duration.FromSeconds(10));
            await Run.TickAsync();
        }

        private async Task TheReturnDelayPassesAsync()
        {
            World.Clock.Advance(Duration.FromSeconds(28));
            await Run.TickAsync();
        }

        private async Task _SecondsPassAsync(int seconds)
        {
            World.Clock.Advance(Duration.FromSeconds(seconds));
            await Run.TickAsync();
        }

        private async Task TwentySecondsPassAsync()
        {
            World.Clock.Advance(Duration.FromSeconds(20));
            await Run.TickAsync();
        }

        private async Task TwentySecondsPassWhilePlayer_IsBetweenRoomsAsync(int player)
        {
            var session = _players[player];
            var channel = session.Channel.NotNull().Id;
            World.SessionRegistry.UpdateCharacter(channel, session.Character.CharacterId, Guid.NewGuid());
            await TwentySecondsPassAsync();
            World.SessionRegistry.UpdateCharacter(channel, session.Character.CharacterId, session.Character.MapInstance.MapInstanceId);
        }

        private async Task FortyMinutesPassAsync()
        {
            World.Clock.Advance(Duration.FromMinutes(41));
            await Run.TickAsync();
        }

        private async Task Player_DisconnectsAsync(int player)
        {
            var session = _players[player];
            var channel = session.Channel.NotNull();
            session.Character.MapInstance.Sessions.Remove(channel);
            await _teams.DisconnectAsync(session);
            World.SessionRegistry.Unregister(channel.Id);
        }

        private Group? _startedTeam;

        private async Task Player_StepsOffTheMapWhileDisconnectingAsync(int player)
        {
            _startedTeam ??= Team;
            var session = _players[player];
            session.Character.IsDisconnecting = true;
            await World.Create<MapDisconnectHandler>().HandleDisconnectAsync(session);
        }

        // The member after this one is held halfway, so the raid's rooms go once the wait for them is over.
        private async Task Player_FinishesDisconnectingAsync(int player)
        {
            var finishing = FinishDisconnectingAsync(player);
            while (!finishing.IsCompleted)
            {
                World.Clock.AdvanceSeconds(1);
                await Task.Delay(1);
            }

            await finishing;
        }

        private async Task FinishDisconnectingAsync(int player)
        {
            await World.Create<TimeSpaceDisconnectHandler>().HandleDisconnectAsync(_players[player]);
            await World.Create<InstanceDisconnectHandler>().HandleDisconnectAsync(_players[player]);
        }

        private void TheStartedTeamIsGone()
        {
            Assert.AreEqual(0, _startedTeam.NotNull().Count);
            Assert.IsFalse(World.Create<IIdService<Group>>().Items.ContainsKey(_startedTeam.NotNull().GroupId));
        }

        private Task TheWindowIsRedrawnAsPlayer_GoesAsync(int player)
        {
            var last = _players[2].Character.CharacterId;
            var registry = new Mock<ISessionRegistry>();
            registry.Setup(r => r.GetSessionByCharacterId(It.IsAny<long>())).Returns((long id) =>
            {
                if (id == last)
                {
                    Player_sCharacterIsGone(player);
                }

                return World.SessionRegistry.GetSessionByCharacterId(id);
            });
            return new RaidTeamBroadcastService(registry.Object).RefreshAsync(Team);
        }

        private void Player_sCharacterIsGone(int player) => _players[player].ClearPlayerEntity();

        private Task Player_DropsAsAGroupMemberAsync(int player) =>
            World.Create<GroupDisconnectHandler>().HandleDisconnectAsync(_players[player]);

        private void Player_IsLevel_(int player, byte level) => _players[player].Character.Level = level;

        private void Player_LeadsTheTeam(int player)
        {
            var team = _players[player].Character.Group;
            Assert.IsNotNull(team.Raid);
            Assert.AreEqual(_players[player].Character.CharacterId, team.LeaderId);
        }

        private void TheRaidNeedsTheAmulet()
        {
            _raid = new Raid(needsAmulet: true);
            World.ItemList.Add(new NosCore.GameObject.Services.ItemGenerationService.Item.Item
            {
                Type = NoscorePocketType.Equipment, VNum = Amulet, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Amulet
            });
        }

        private void Player_WearsTheAmulet(int player)
        {
            var character = _players[player].Character;
            var amulet = World.InventoryService.AddItemToPocket(character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(Amulet, 1), character.CharacterId)).NotNull().First();
            amulet.Type = NoscorePocketType.Wear;
            amulet.Slot = (short)EquipmentType.Amulet;
        }

        private void Player_TakesOffTheAmulet(int player) =>
            World.InventoryService.DeleteFromTypeAndSlot(_players[player].Character, NoscorePocketType.Wear, (short)EquipmentType.Amulet);

        private void Player_WasToldTheAmuletIsNeeded(int player) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<MsgiPacket>().Any(s => s.Message == Game18NConstString.GlacerusAmuletNeeded));

        private void Player_HasNoRaid(int player) => Assert.IsNull(_players[player].Character.Group.Raid);

        private void TheSealIsKept() =>
            Assert.AreEqual(1, Leader.Character.Inventory.CountItem(Seal));

        private void TheSealIsUsedUp() =>
            Assert.AreEqual(0, Leader.Character.Inventory.CountItem(Seal));

        private void Player_IsInTheTeam(int player) =>
            Assert.AreSame(Team, _players[player].Character.Group);

        private void Player_sTeamNoLongerHas_(int player, int gone)
        {
            Assert.IsNotNull(_players[player].Character.Group.Raid);
            Assert.IsFalse(_players[player].Character.Group.IsMember(_players[gone].Character.CharacterId));
            Assert.IsNull(_players[gone].Character.Group.Raid);
        }

        private void Player_IsNotInTheTeam(int player)
        {
            Assert.IsFalse(Team.IsMember(_players[player].Character.CharacterId));
            Assert.IsNull(_players[player].Character.Group.Raid);
        }

        private void TheTeamHas_Members(int count) => Assert.AreEqual(count, Team.Count);

        private void TheRaidHasNotStarted() => Assert.IsNull(Team.RaidRun);

        private void TheLeaderWasTold_(Game18NConstString message) =>
            Assert.IsTrue(Leader.LastPackets.OfType<MsgiPacket>().Any(s => s.Message == message));

        private void EveryMemberIsInTheRaid()
        {
            var room = Run.Rooms.Values.First();
            foreach (var player in _players.Take(2))
            {
                Assert.AreEqual(room, player.Character.MapInstance.MapInstanceId);
            }
        }

        private void Player_StartsAt__(int player, int x, int y) =>
            Assert.AreEqual(((short)x, (short)y), (_players[player].Character.PositionX, _players[player].Character.PositionY));

        private void TheRaidEnded_(EndStateType state) => Assert.AreEqual(state, Run.EndState);

        private void TheRaidIsStillRunning() => Assert.IsNull(Run.EndState);

        private void Player_IsStandingWithFullHp(int player)
        {
            var character = _players[player].Character;
            Assert.IsTrue(character.IsAlive);
            Assert.AreEqual(character.MaxHp, character.Hp);
            Assert.IsFalse(Run.IsDown(character.CharacterId));
        }

        private void Player_IsStillDown(int player)
        {
            Assert.IsFalse(_players[player].Character.IsAlive);
            Assert.IsTrue(Run.IsDown(_players[player].Character.CharacterId));
        }

        private void Player_WasTold_(int player, Game18NConstString message) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<MsgiPacket>().Any(s => s.Message == message));

        private void Player_Says_(int player, Game18NConstString message) =>
            Player_Reads_In_(player, message, SayColorType.BubbleOnly);

        private void Player_Reads_In_(int player, Game18NConstString message, SayColorType color) =>
            PacketAssert.AreEqual(_players[player].Character.GenerateSayi(color, message),
                _players[player].LastPackets.OfType<SayiPacket>().Last(s => s.Message == message));

        private void Player_SeesTheRefusal_(int player, Game18NConstString message) =>
            PacketAssert.AreEqual(_players[player].Character.GenerateSayi(SayColorType.Green, message),
                _players[player].LastPackets.OfType<SayiPacket>().Last());

        private void Player_WasInformed_(int player, Game18NConstString message) =>
            Assert.IsTrue(_players[player].LastPackets.OfType<InfoiPacket>().Any(s => s.Message == message));

        private void Player_IsCalledToTheRaid(int player) =>
            PacketAssert.AreEqual(new Qnamli2Packet
            {
                Type = QnamlType.RaidListing,
                YesPacket = new RlPacket(),
                Question = Game18NConstString.PlayerSearchingMembersForRaidX,
                ArgumentType = 11,
                Game18NArguments = { Boss, Leader.Character.Name },
            }, _players[player].LastPackets.OfType<Qnamli2Packet>().Single());

        private void Player_IsNotCalled(int player) =>
            Assert.IsFalse(_players[player].LastPackets.OfType<Qnamli2Packet>().Any());

        private void Player_WasCalled_Times(int player, int times) =>
            Assert.AreEqual(times, _players[player].LastPackets.OfType<Qnamli2Packet>().Count());

        private void Player_LastSawInformation_(int player, InfoiPacket expected) =>
            PacketAssert.AreEqual(expected, _players[player].LastPackets.OfType<InfoiPacket>().Last());

        private void Player_WasToldThat_(int player, Msgi2Packet expected) =>
            PacketAssert.AreEqual(expected, _players[player].LastPackets.OfType<Msgi2Packet>().Last(s => s.Message == expected.Message));

        private void Player_LastSawInTheChat_(int player, SayiPacket expected) =>
            PacketAssert.AreEqual(expected, _players[player].LastPackets.OfType<SayiPacket>().Last());

        private void Player_LastSawInTheChat_(int player, Sayi2Packet expected) =>
            PacketAssert.AreEqual(expected, _players[player].LastPackets.OfType<Sayi2Packet>().Last());

        private void Player_WasWarnedOfNoBox(int player) =>
            Assert.IsTrue(WarnedOfNoBox(player));

        private void Player_WasNotWarnedOfNoBox(int player) =>
            Assert.IsFalse(WarnedOfNoBox(player));

        private bool WarnedOfNoBox(int player) =>
            _players[player].LastPackets.OfType<SayiPacket>()
                .Any(s => s.Message == Game18NConstString.PlayerLevelDoesNotMatchRaidRequirementsToReceiveBox);

        private void Player_WasNotToldOfABox(int player) =>
            Assert.IsFalse(_players[player].LastPackets.OfType<SayiPacket>().Any(s => s.Message == Game18NConstString.RaidBoxReceived));

        private void Player_Holds_Certificates_(int player, int amount) =>
            Assert.AreEqual(amount, _players[player].Character.Inventory.CountItem(Certificate));

        private void Player_Holds_Boxes_(int player, short amount) =>
            Assert.AreEqual(amount, _players[player].Character.Inventory.CountItem(Box));

        private async Task ATeamGrowsBy_Async(int player)
        {
            await TheLeaderInvites_Async(player);
            await Player_AnswersTheLeaderAsync(player);
        }

        private void Player_WasNotTold_(int player, Game18NConstString message) =>
            Assert.IsFalse(_players[player].LastPackets.OfType<MsgiPacket>().Any(s => s.Message == message));

        private void Player_HasReputation_(int player, long reputation) =>
            Assert.AreEqual(reputation, _players[player].Character.Reputation);

        private void Player_IsStillInARoomOfTheRaid(int player) =>
            Assert.IsTrue(Run.Rooms.Values.Contains(_players[player].Character.MapInstance.MapInstanceId));

        private void Player_IsOutOfTheRaidAndAlive(int player)
        {
            var character = _players[player].Character;
            Assert.IsFalse(Run.Rooms.Values.Contains(character.MapInstance.MapInstanceId));
            Assert.IsTrue(character.IsAlive);
        }

        private void EveryMemberHasTheBox()
        {
            foreach (var player in _players.Take(2))
            {
                Assert.AreEqual(BoxesWon, player.Character.Inventory.CountItem(Box));
            }
        }

        private void Player_Holds_Boxes(int player, int amount)
        {
            var character = _players[player].Character;
            World.InventoryService.AddItemToPocket(character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(Box, (short)amount), character.CharacterId));
        }

        private void Player_IsShownSlot_With_(int player, int slot, int amount)
        {
            var shown = _players[player].LastPackets.OfType<IvnPacket>().SelectMany(p => p.IvnSubPackets ?? [])
                .OfType<IvnSubPacket>().Last(i => i.Slot == slot && i.VNum == Box);
            Assert.AreEqual(amount, shown.RareAmount);
        }

        private const short CollectorsGuide = 136;
        private const int CollectorsGuideChance = 5;
        private Mock<INpcCombatCatalog> _combatCatalog;
        private Mock<IRandomProvider> _random;

        private void Player_KnowsTheCollectorsGuide(int player)
        {
            _combatCatalog.Setup(c => c.GetSkillBCards(CollectorsGuide)).Returns(new[]
            {
                new BCardDto
                {
                    SkillVNum = CollectorsGuide, Type = BCardEffect.ExtraRaidBoxChance.Type(),
                    SubType = BCardEffect.ExtraRaidBoxChance.SubType(), FirstData = CollectorsGuideChance
                }
            });
            var guide = new SkillDto { SkillVNum = CollectorsGuide, SkillType = 0, CastId = 39 };
            _players[player].Character.Skills[CollectorsGuide] = new CharacterSkill { SkillVNum = CollectorsGuide, Skill = guide };
        }

        private Mock<IEquipmentStatsService> _equipment;

        private void Player_WearsAPieceWithARaidBoxChance(int player)
        {
            var characterId = _players[player].Character.CharacterId;
            _equipment.Setup(e => e.Resolve(It.Is<IAliveEntity>(a => a is PlayerComponentBundle && ((PlayerComponentBundle)a).CharacterId == characterId)))
                .Returns(default(EquipmentStats) with
                {
                    BCards = [new BCardDto
                    {
                        Type = BCardEffect.ExtraRaidBoxChance.Type(), SubType = BCardEffect.ExtraRaidBoxChance.SubType(),
                        FirstData = CollectorsGuideChance
                    }]
                });
        }

        private void TheRaidGivesAnEquipmentBox() => _raid = new Raid(box: EquipmentBox);

        private void TheNextBoxRarityIs_(sbyte rare) =>
            _random.Setup(r => r.Next(RaidBoxRarity.Lowest, RaidBoxRarity.Highest + 1)).Returns(rare);

        private void Player_HoldsABoxOfRarity_(int player, sbyte rare)
        {
            var boxes = _players[player].Character.Inventory.Values.Where(s => s.ItemInstance.ItemVNum == EquipmentBox).ToList();
            Assert.IsTrue(boxes.Count > 0);
            Assert.IsTrue(boxes.All(s => s.ItemInstance.Rare == rare));
        }

        private void TheNextRollIs_(int roll) =>
            _random.Setup(r => r.Next(0, 100)).Returns(roll);

        private void Player_Holds_BoxesInAll(int player, int amount) =>
            Assert.AreEqual(amount, _players[player].Character.Inventory.CountItem(Box));

        private void NobodyHasTheBox() =>
            Assert.IsTrue(_players.All(s => s.Character.Inventory.CountItem(Box) == 0));

        private void TheTeamIsDissolved()
        {
            foreach (var player in _players.Take(2))
            {
                Assert.IsNull(player.Character.Group.Raid);
            }
        }
            [TestMethod]
        public async Task ASecondSealIsRefusedToSomeoneAlreadyInARaidTeam()
        {
            await Player_UsesTheSealAsync(0);

            await Player_UsesTheSealAsync(0);

            Player_SeesTheRefusal_(0, Game18NConstString.AlreadyRaidLeader);
            Assert.AreEqual(1, Leader.Character.Inventory.CountItem(Seal));
        }

        [TestMethod]
        public async Task ATeamMemberCannotOpenARaidOfTheirOwn()
        {
            await new Spec("A member of a raid team who uses a seal is told so, and keeps the seal")
                .GivenAsync(ATeamOf_Async, 2)
                .WhenAsync(Player_UsesTheSealAsync, 1)
                .Then(Player_SeesTheRefusal_, 1, Game18NConstString.AlreadyTeamMember)
                .And(Player_StillHasTheSeal, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemThatSealsNoRaidOpensNothing()
        {
            var character = _players[0].Character;
            var notASeal = World.InventoryService.AddItemToPocket(character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(Box, 1), character.CharacterId)).NotNull().First();

            await _teams.OpenAsync(_players[0], notASeal);

            Player_WasTold_(0, Game18NConstString.RaidDoesNotExist);
            Assert.IsNull(character.Group.Raid);
        }

        [TestMethod]
        public async Task JoiningTheBoardTeamOfSomeoneOfflineIsRefused()
        {
            await _board.JoinListedAsync(_players[1], "nobody-by-that-name");

            Player_WasTold_(1, Game18NConstString.RaidDoesNotExist);
        }

        [TestMethod]
        public async Task OnlyTheLeaderInvites()
        {
            await ATeamOf_Async(2);

            await _teams.InviteAsync(_players[1], _players[2].Character.CharacterId);
            await Player_AnswersTheLeaderAsync(2);

            Player_IsNotInTheTeam(2);
        }

        [TestMethod]
        public async Task TheLeaderIsAskedBeforeAKick()
        {
            await ATeamOf_Async(2);

            await _teams.KickAsync(Leader, _players[1].Character.CharacterId, false);

            Player_IsInTheTeam(1);
            PacketAssert.AreEqual(new Qnai2Packet
            {
                YesPacket = new RdPacket { Type = RdPacketType.Kick, CharacterId = _players[1].Character.CharacterId, Parameter = 1 },
                Question = Game18NConstString.AskKickPlayerFromTeam,
                ArgumentType = 1,
                Game18NArguments = { _players[1].Character.Name }
            }, Leader.LastPackets.OfType<Qnai2Packet>().Last());
        }

        [TestMethod]
        public async Task OnlyTheLeaderHoldsTheListOfMembersToKick()
        {
            await ATeamOf_Async(3);

            CollectionAssert.AreEqual(_players.Take(3).Select(s => (long?)s.Character.CharacterId).ToList(), KickList(0));
            Assert.IsNull(KickList(1));

            await TheLeaderKicks_Async(1);

            CollectionAssert.AreEqual(new List<long?> { Leader.Character.CharacterId, _players[2].Character.CharacterId }, KickList(0));
        }

        private List<long?>? KickList(int player) =>
            _players[player].LastPackets.OfType<RaidPacket>().LastOrDefault(p => p.Type == 0)?.Values;

        [TestMethod]
        public async Task OnlyTheLeaderKicks()
        {
            await ATeamOf_Async(3);

            await _teams.KickAsync(_players[1], _players[2].Character.CharacterId, true);

            Player_IsInTheTeam(2);
        }

        [TestMethod]
        public async Task NobodyIsKickedOnceTheRaidHasStarted()
        {
            await AStartedRaidOf_Async(2);

            await _teams.KickAsync(Leader, _players[1].Character.CharacterId, true);

            Player_IsInTheTeam(1);
        }

        [TestMethod]
        public async Task KickingSomeoneOutsideTheTeamDoesNothing()
        {
            await ATeamOf_Async(2);

            await _teams.KickAsync(Leader, _players[3].Character.CharacterId, true);

            TheTeamHas_Members(2);
        }

        [TestMethod]
        public async Task TheLeaderDisbandingSendsEveryoneOffOnTheirOwn()
        {
            await ATeamOf_Async(2);
            var team = Team;

            await _teams.DisbandAsync(Leader);

            Player_Reads_In_(0, Game18NConstString.TeamDisbanded, SayColorType.Red);
            Player_Reads_In_(1, Game18NConstString.TeamDisbanded, SayColorType.Red);
            Assert.IsFalse(Leader.LastPackets.OfType<InfoiPacket>().Any());
            Assert.AreEqual(0, team.Count);
            Assert.IsNull(_players[1].Character.Group.Raid);
        }

        [TestMethod]
        public async Task DisbandingAListedTeamTakesItOffTheBoardFirst()
        {
            await ATeamOf_Async(2);
            await TheLeaderListsTheTeamAsync();

            await _teams.DisbandAsync(Leader);

            PacketAssert.AreEqual(new ServerRlPacket { Mode = (byte)RlPacketType.WantToUnregister, Teams = [] },
                Leader.LastPackets.OfType<ServerRlPacket>().Last());
            Player_WasInformed_(0, Game18NConstString.RemovedFromRaidList);
            Assert.IsFalse(_players[1].LastPackets.OfType<InfoiPacket>().Any(s => s.Message == Game18NConstString.RemovedFromRaidList));
        }

        [TestMethod]
        public async Task OnlyTheLeaderDisbands()
        {
            await ATeamOf_Async(2);

            await _teams.DisbandAsync(_players[1]);

            TheTeamHas_Members(2);
        }

        [TestMethod]
        public async Task LeavingWithoutARaidTeamDoesNothing()
        {
            await _teams.LeaveAsync(_players[3]);

            Assert.IsFalse(_players[3].LastPackets.Any());
        }

        [TestMethod]
        public async Task OnlyTheLeaderStartsTheRaid()
        {
            await ATeamOf_Async(2);

            await _gate.StartAsync(_players[1]);

            TheRaidHasNotStarted();
        }

        [TestMethod]
        public async Task AStartedRaidCannotBeStartedAgain()
        {
            await AStartedRaidOf_Async(2);
            var run = Team.RaidRun;

            await _gate.StartAsync(Leader);

            Assert.AreSame(run, Team.RaidRun);
        }
        [TestMethod]
        public async Task AnotherRaidsGateRefusesTheTeam()
        {
            await new Spec("A team opened for one raid is told its seal does not match at another raid's gate, and cannot start there")
                .Given(AnotherRaidsGateStandsAt__, 6, 6)
                .AndAsync(ATeamOf_Async, 2)
                .And(TheLeaderWalksTo__, 6, 6)
                .WhenAsync(Player_StepsOnTheGateAsync, 0)
                .AndAsync(TheLeaderStartsAsync)
                .Then(Player_WasTold_, 0, Game18NConstString.RaidDoNotMatchSeal)
                .And(TheRaidHasNotStarted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberOnAnotherMapHoldsTheStart()
        {
            await new Spec("The raid does not start while a member is away from the leader's map")
                .GivenAsync(ATeamOf_Async, 2)
                .And(Player_IsOnAnotherMap, 1)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(TheRaidHasNotStarted)
                .And(TheLeaderWasTold_, Game18NConstString.AllRaidMembersShouldBeOn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARaidWhoseRoomsCannotBeBuiltDoesNotStart()
        {
            await new Spec("A raid whose room map is missing does not start, and the leader is told the raid does not exist")
                .Given(TheRaidsRoomIsOnAMissingMap)
                .AndAsync(ATeamOf_Async, 2)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(TheRaidHasNotStarted)
                .And(TheLeaderWasTold_, Game18NConstString.RaidDoesNotExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWinnerWithAFullBagGetsTheBoxByParcel()
        {
            await new Spec("A winner whose bag has no room for the box is sent it as a parcel, and the others get theirs in the bag")
                .Given(ParcelsAreCounted)
                .AndAsync(AStartedRaidOf_Async, 2)
                .And(Player_sBagIsFull, 1)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_Boxes_, 0, BoxesWon)
                .And(Player_Holds_Boxes_, 1, (short)0)
                .And(OnlyPlayer_WasSentABox, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWhoLevelsPastTheRangeInsideStillWinsTheBox()
        {
            await new Spec("A member who started within the level range and levels past it during the raid wins the box, not the helper reward")
                .GivenAsync(AStartedRaidOf_Async, 4)
                .And(Player_IsLevel_, 3, (byte)50)
                .WhenAsync(TheBossDiesAsync)
                .Then(Player_Holds_Boxes_, 3, BoxesWon)
                .And(Player_Holds_Certificates_, 3, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWhoDropsOutAsTheTeamMovesInDoesNotStopTheRaid()
        {
            await new Spec("A member who drops out while the team is being moved in leaves the others to start the raid")
                .Given(Player_DropsOutWhenTheFirstIsMovedIn, 1)
                .AndAsync(ATeamOf_Async, 4)
                .WhenAsync(TheLeaderStartsAsync)
                .Then(Player_IsInTheFirstRoom, 0)
                .And(Player_IsInTheFirstRoom, 2)
                .And(Player_IsInTheFirstRoom, 3)
                .ExecuteAsync();
        }

        private Mock<IParcelPostService>? _parcels;

        private void ParcelsAreCounted()
        {
            _parcels = World.Freeze<Mock<IParcelPostService>>();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
        }

        private void OnlyPlayer_WasSentABox(int player)
        {
            var id = _players[player].Character.CharacterId;
            _parcels.NotNull().Verify(p => p.SendAsync(It.Is<PlayerComponentBundle>(c => c.CharacterId == id),
                It.Is<IItemInstance>(i => i.ItemVNum == Box), BoxesWon), Times.Once);
            _parcels.NotNull().Verify(p => p.SendAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<IItemInstance>(), It.IsAny<short>()), Times.Once);
        }

        private void Player_DropsOutWhenTheFirstIsMovedIn(int player)
        {
            var moves = new Mock<IMapChangeService>();
            moves.Setup(m => m.ChangeMapInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int?>(), It.IsAny<int?>()))
                .Returns((ClientSession session, Guid map, int? x, int? y) => World.MapChangeService.ChangeMapInstanceAsync(session, map, x, y));
            moves.Setup(m => m.EnterInstanceAsync(It.IsAny<ClientSession>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<HomeCell>()))
                .Returns(async (ClientSession session, Guid map, int x, int y, HomeCell comesBackTo) =>
                {
                    await Player_DisconnectsAsync(player);
                    Player_sCharacterIsGone(player);
                    await World.MapChangeService.EnterInstanceAsync(session, map, x, y, comesBackTo);
                });
            World.Inject(moves.Object);
            CreateRaids();
        }

        private void Player_IsInTheFirstRoom(int player) =>
            Assert.AreEqual(Run.Rooms.Values.First(), _players[player].Character.MapInstance.MapInstanceId);

        private void AnotherRaidsGateStandsAt__(int x, int y)
        {
            World.Inject(new List<ScriptedInstanceDto>
            {
                new() { ScriptedInstanceId = 7, MapId = TestWorld.TestMapId, PositionX = 2, PositionY = 2, Type = ScriptedInstanceType.Raid, Script = "raid" },
                new() { ScriptedInstanceId = 8, MapId = TestWorld.TestMapId, PositionX = (short)x, PositionY = (short)y, Type = ScriptedInstanceType.Raid, Script = "other" }
            });
            World.Inject<ScriptedInstances.IScriptedInstanceService>(World.Create<ScriptedInstances.ScriptedInstanceService>());
            CreateRaids();
        }

        private void TheLeaderWalksTo__(int x, int y)
        {
            Leader.Character.PositionX = (short)x;
            Leader.Character.PositionY = (short)y;
        }

        private void Player_IsOnAnotherMap(int player) =>
            _players[player].Character.MapInstance = World.MapInstanceGeneratorService.CreateMapInstance(
                World.GetBaseMap(TestWorld.TestMapId).Map, Guid.NewGuid(), false, NosCore.Data.Enumerations.Map.MapInstanceType.BaseMapInstance);

        private void TheRaidsRoomIsOnAMissingMap() => _raid = new Raid(map: 9999);

        private void TheRaidPaysAClaw() => _raid = new Raid(paysClaw: true);

        private void TheRaidAllows_WinsADay(byte wins) => _raid = new Raid(winsPerDay: wins);

        private void Player_Won_TimesToday(int player, int times)
        {
            var wins = World.Create<RaidWinService>();
            for (var i = 0; i < times; i++)
            {
                wins.CountWin(_players[player].Character, _raid.Definition.Id, WinsPerDay);
            }
        }

        private void Player_WasToldTheyHave_WinsLeft(int player, byte left) =>
            Player_WasToldTheyHave_WinsLeftIn_(player, left, SayColorType.Red);

        private void Player_WasToldTheyHave_WinsLeftIn_(int player, byte left, SayColorType color) =>
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = _players[player].Character.CharacterId,
                Type = color,
                Message = Game18NConstString.DailyEntriesLimitInfo,
                ArgumentType = 8,
                Game18NArguments = { Boss, left }
            }, _players[player].LastPackets.OfType<SayiPacket>().Last(s => s.Message == Game18NConstString.DailyEntriesLimitInfo));

        private void Player_WasToldTheyHaveNoWinLeft(int player) =>
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = _players[player].Character.CharacterId,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.RaidEntriesLimitReached,
                ArgumentType = 8,
                Game18NArguments = { Boss, 0 }
            }, _players[player].LastPackets.OfType<SayiPacket>().Last(s => s.Message == Game18NConstString.RaidEntriesLimitReached));

        private void Player_KeepsTheSealOutsideATeam(int player)
        {
            Assert.IsNull(_players[player].Character.Group.Raid);
            Assert.AreEqual(1, _players[player].Character.Inventory.CountItem(Seal));
        }

        private void Player_HoldsAClaw(int player) =>
            Assert.AreEqual(1, _players[player].Character.Inventory.CountItem(Claw));

        private void Player_sBagIsFull(int player)
        {
            var character = _players[player].Character;
            for (short slot = 0; slot < 200; slot++)
            {
                World.InventoryService.AddItemToPocket(character, InventoryItemInstance.Create(
                    World.GenerateItemProvider().Create(Seal, 999), character.CharacterId), NoscorePocketType.Main, slot);
            }
        }
    }
}
