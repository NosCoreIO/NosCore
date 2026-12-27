//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.ShopService;
using NosCore.PacketHandlers.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using VerifyMSTest;

namespace NosCore.GameObject.Tests.Services.EngagementService
{
    [TestClass]
    public class EngagementServiceTests : VerifyBase
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private const string Introduction = """
            # What a player may start while busy with something else

            Generated from the code by `EngagementServiceTests`. Each column is something a player starts or is taken into,
            each row what they are busy with. A dash is no obstacle, `no` a refusal without a word, and a name the client's
            own line that says why not. The first row that refuses is the one the player hears about.


            """;

        // Whoever puts a player in a group or an event without asking, and why that is right.
        private static readonly Dictionary<Type, string> DoNotAsk = new()
        {
            [typeof(Group)] = "is the join itself",
            [typeof(PlayerGroupExtensions)] = "is the join itself, and puts whoever leaves a group back in one of their own",
            [typeof(CharacterLoadService)] = "gives a player who logs in their group back",
        };

        private TestWorld World;
        private ClientSession _session;
        private ClientSession _other;
        private GameObject.Services.EngagementService.EngagementService _engagements;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Inject(new Mock<IMinilandRegistry>().Object);
            _session = await World.CreateSessionAsync();
            _other = await World.CreateSessionAsync();
            _engagements = World.Create<GameObject.Services.EngagementService.EngagementService>();
        }

        private static IEnumerable<(string Name, Undertaking Undertaking)> Undertakings =>
            typeof(Undertaking).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(Undertaking))
                .Select(f => (f.Name, f.GetValue(null) as Undertaking ?? throw new InvalidOperationException(f.Name)));

        [TestMethod]
        public async Task TheDocumentationShowsWhatEachPlayerMayStart()
        {
            var undertakings = Undertakings.ToList();
            var page = new StringBuilder(Introduction);
            page.Append($"| | {string.Join(" | ", undertakings.Select(u => u.Name))} |\n|---|{string.Concat(undertakings.Select(_ => "---|"))}\n");
            foreach (var engagement in Enum.GetValues<Engagement>())
            {
                page.Append($"| {engagement} | {string.Join(" | ", undertakings.Select(u => Answer(u.Undertaking.While(engagement))))} |\n");
            }

            await Verify(page.ToString(), "md").UseDirectory("../../../../documentation").UseFileName("engagements");
        }

        private static string Answer(Ruling ruling) => !ruling.IsRefused ? "-" : ruling.Line?.ToString() ?? "no";

        [TestMethod]
        public void AnIdlePlayerOnTheOpenWorldIsBusyWithNothing() => Assert.IsEmpty(_engagements.Of(_session.Character));

        [TestMethod]
        [DataRow(Engagement.InInstance)]
        [DataRow(Engagement.InMiniland)]
        [DataRow(Engagement.InArena)]
        [DataRow(Engagement.Fallen)]
        [DataRow(Engagement.InRaidTeam)]
        [DataRow(Engagement.KeepingShop)]
        [DataRow(Engagement.Trading)]
        [DataRow(Engagement.FightingArenaMatch)]
        [DataRow(Engagement.WaitingForArenaMatch)]
        [DataRow(Engagement.SignedUpForMiniGame)]
        [DataRow(Engagement.SignedUpForBattle)]
        [DataRow(Engagement.InParty)]
        public void WhatAPlayerIsBusyWithIsSeen(Engagement engagement)
        {
            Start(engagement);

            CollectionAssert.AreEqual(new[] { engagement }, _engagements.Of(_session.Character).ToArray());
        }

        [TestMethod]
        public void EveryEngagementIsTried() =>
            CollectionAssert.AreEquivalent(Enum.GetValues<Engagement>(), typeof(EngagementServiceTests)
                .GetMethod(nameof(WhatAPlayerIsBusyWithIsSeen))?.GetCustomAttributes<DataRowAttribute>()
                .Select(row => row.Data[0]).ToArray());

        [TestMethod]
        public void APlayerWhoLeftMayStartNothing()
        {
            _session.ClearPlayerEntity();

            Assert.IsFalse(((IEngagementService)_engagements).Allows(_session, Undertaking.PlayBattle));
        }

        // Without this, a new way into a group or an event takes in players who are busy elsewhere.
        [TestMethod]
        public void WhoeverTakesAPlayerInAsksWhatTheyAreBusyWith()
        {
            string[] takesIn = [nameof(ActivityLobby<int, int>.TrySignUp), nameof(PlayerGroupExtensions.JoinGroup),
                nameof(ScriptedInstanceRun.TakeInAndStartAsync), nameof(IExchangeService.OpenExchange),
                nameof(PlayerOccupation.TryOpenShop), "TakeAboardAsync", nameof(ScriptedInstanceEntryExtensions.TakeRequiredItemsAsync)];
            string[] asks = [nameof(IEngagementService.RefusalFor), nameof(IEngagementService.Allows), nameof(SignUpRules.MaySignUpAsync)];
            var callers = new[] { typeof(Undertaking).Assembly, typeof(NrunPacketHandler).Assembly }
                .SelectMany(assembly => assembly.GetTypes())
                .SelectMany(type => type.GetMethods(Declared).SelectMany(MethodCalls.In).Select(call => (Caller: Outermost(type), call.Name)))
                .ToLookup(call => call.Caller, call => call.Name);

            var forgetful = callers.Where(caller => caller.Any(takesIn.Contains) && !caller.Any(asks.Contains))
                .Select(caller => caller.Key).ToList();

            CollectionAssert.AreEquivalent(DoNotAsk.Keys, forgetful,
                $"{string.Join(", ", forgetful.Select(type => type.Name))} put a player in a group or an event without asking "
                + $"{nameof(IEngagementService)} what they are busy with.");
        }

        private static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;

        private void Start(Engagement engagement)
        {
            var player = _session.Character;
            switch (engagement)
            {
                case Engagement.InInstance:
                    player.MapInstance.MapInstanceType = MapInstanceType.TimeSpaceInstance;
                    break;
                case Engagement.InMiniland:
                    player.MapInstance.MapInstanceType = MapInstanceType.NormalInstance;
                    var miniland = player.MapInstance.MapInstanceId;
                    World.Inject(Mock.Of<IMinilandRegistry>(r => r.GetByMapInstanceId(miniland) == new Miniland()));
                    _engagements = World.Create<GameObject.Services.EngagementService.EngagementService>();
                    break;
                case Engagement.InArena:
                    player.MapInstance.MapInstanceType = MapInstanceType.ArenaInstance;
                    break;
                case Engagement.Fallen:
                    player.IsAlive = false;
                    break;
                case Engagement.InRaidTeam:
                    player.JoinGroup(new Group(GroupType.Team, World.SessionGroupFactory));
                    break;
                case Engagement.KeepingShop:
                    player.TryOpenShop(new Shop());
                    break;
                case Engagement.Trading:
                    PlayerOccupation.TryStartTrade(player, _other.Character);
                    break;
                case Engagement.FightingArenaMatch:
                    player.TalentArenaTeam = ArenaTeamType.Zenas;
                    break;
                case Engagement.InParty:
                    var party = new Group(GroupType.Group, World.SessionGroupFactory);
                    player.JoinGroup(party);
                    _other.Character.JoinGroup(party);
                    break;
                default:
                    var id = player.CharacterId;
                    World.Create<ISignUpService>().Add(Mock.Of<ISignUpList>(l => l.SignedUpAs == engagement && l.Holds(id)));
                    break;
            }
        }
    }
}
