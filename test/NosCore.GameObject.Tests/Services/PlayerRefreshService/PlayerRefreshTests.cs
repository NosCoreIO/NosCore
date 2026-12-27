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
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Family;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.PlayerRefreshService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Attributes;
using NosCore.Packets.Interfaces;
using NosCore.Tests.Shared;
using VerifyMSTest;
using DeliveryOptions = Wolverine.DeliveryOptions;
using IMessageBus = Wolverine.IMessageBus;

namespace NosCore.GameObject.Tests.Services.PlayerRefreshService
{
    [TestClass]
    public class PlayerRefreshTests : VerifyBase
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private const string Introduction = """
            # What a change to a player refreshes

            Generated from the code by `PlayerRefreshTests`. Code that changes one of these tells `PlayerRefreshService`
            what changed, and the service sends every packet of that row, to the people each column names.

            | Change | The player | Everyone on the map | The others on the map | The party | The family |
            |---|---|---|---|---|---|
            """;

        private static readonly string[] Shown =
        [
            nameof(PlayerComponentBundle.Level), nameof(PlayerComponentBundle.JobLevel), nameof(PlayerComponentBundle.HeroLevel),
            nameof(PlayerComponentBundle.Class), nameof(PlayerComponentBundle.Gender), nameof(PlayerComponentBundle.HairStyle),
            nameof(PlayerComponentBundle.HairColor),
        ];

        [TestMethod]
        public async Task TheDocumentationShowsWhatEachChangeRefreshes()
        {
            var page = new StringBuilder(Introduction);
            foreach (var change in Enum.GetValues<PlayerChange>().Where(c => c != PlayerChange.None))
            {
                var seen = await SeenAfterAsync(change);
                page.Append($"\n| {change} | {string.Join(" | ", seen.Select(headers => string.Join(", ", headers)))} |");
            }

            await Verify(page.Append('\n').ToString(), "md").UseDirectory("../../../../documentation").UseFileName("player-refresh");
        }

        // Without this, a new way of changing a level or a class leaves some window with the old one.
        [TestMethod]
        public void WhoeverChangesWhatOthersSeeRefreshesIt()
        {
            var calls = typeof(PlayerComponentBundle).Assembly.GetTypes()
                .Where(type => type != typeof(PlayerComponentBundle))
                .SelectMany(type => type.GetMethods(Declared).SelectMany(MethodCalls.In).Select(called => (Caller: Outermost(type), Called: called)))
                .ToLookup(call => call.Caller, call => call.Called);

            var forgetful = calls
                .Where(caller => caller.Any(called => called.DeclaringType == typeof(PlayerComponentBundle)
                        && Shown.Any(shown => called.Name == $"set_{shown}"))
                    && !caller.Any(called => called.Name == nameof(IPlayerRefreshService.ShowAsync)))
                .Select(caller => caller.Key.Name);

            Assert.AreEqual("", string.Join(", ", forgetful));
        }

        // Without this, the others on the map keep seeing the icon that went with the old dignity or reputation.
        [TestMethod]
        public void WhoeverChangesDignityOrReputationShowsTheIcon()
        {
            var forgetful = typeof(PlayerComponentBundle).Assembly.GetTypes()
                .Where(type => type != typeof(PlayerComponentBundle))
                .SelectMany(type => type.GetMethods(Declared).SelectMany(MethodCalls.In).Select(called => (Caller: Outermost(type), Called: called)))
                .ToLookup(call => call.Caller, call => call.Called)
                .Where(caller => caller.Any(called => called.DeclaringType == typeof(PlayerComponentBundle)
                        && called.Name is $"set_{nameof(PlayerComponentBundle.Dignity)}" or $"set_{nameof(PlayerComponentBundle.Reputation)}")
                    && !caller.Any(called => called.Name == nameof(ReputationExtensions.ShowIconChangeAsync)))
                .Select(caller => caller.Key.Name);

            Assert.AreEqual("", string.Join(", ", forgetful));
        }

        private static async Task<IReadOnlyList<IEnumerable<string>>> SeenAfterAsync(PlayerChange change)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var partner = await world.CreateSessionAsync();
            var player = session.Character;
            partner.Character.MapInstance = world.GetBaseMap(1);
            player.Family = new Family { FamilyId = 1, Name = "Testers", MaxSize = 50 };
            JoinParty(world, player, partner.Character);

            List<IPacket> everyone = [], others = [];
            var map = new Mock<ISessionGroup>();
            map.Setup(s => s.Broadcast(It.IsAny<IPacket[]>())).Callback<IPacket[]>(everyone.AddRange).Returns(Task.CompletedTask);
            map.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((packets, _) => others.AddRange(packets)).Returns(Task.CompletedTask);
            player.MapInstance.Sessions = map.Object;
            var hub = world.PubSubHub;
            world.Freeze<Mock<IMessageBus>>()
                .Setup(b => b.PublishAsync(It.IsAny<FamilyMemberLevelChangedEvent>(), It.IsAny<DeliveryOptions?>()))
                .Returns<FamilyMemberLevelChangedEvent, DeliveryOptions?>((changed, _) =>
                    new ValueTask(world.Create<FamilyMemberLevelChangedHandler>().Handle(changed)));
            session.LastPackets.Clear();
            partner.LastPackets.Clear();

            await world.Create<GameObject.Services.PlayerRefreshService.PlayerRefreshService>().ShowAsync(player, change);

            return
            [
                session.LastPackets.Select(Header),
                everyone.Select(Header),
                others.Select(Header),
                partner.LastPackets.Select(Header),
                hub.Invocations.SelectMany(call => call.Arguments).OfType<IMessage>().Select(message => message.GetType().Name),
            ];
        }

        private static void JoinParty(TestWorld world, params PlayerComponentBundle[] members)
        {
            var party = new Group(GroupType.Group, world.SessionGroupFactory);
            foreach (var member in members)
            {
                party.JoinGroup(member);
                var joined = member;
                joined.Group = party;
            }
        }

        private static string Header(IPacket? packet) =>
            packet.NotNull().GetType().GetCustomAttribute<PacketHeaderAttribute>().NotNull().Identification;

        // An async method's body lives in a type nested in the one that wrote it.
        private static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;
    }
}
