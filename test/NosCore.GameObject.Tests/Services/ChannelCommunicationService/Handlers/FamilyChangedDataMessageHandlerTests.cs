//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Services.ArenaService;
using NosCore.GameObject.Tests.Services.ArenaService;
using NosCore.Packets.ServerPackets.Arena;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.BattleService;
using NosCore.Algorithm.FamilyExperienceService;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Data.WebApi;
using FamilyQuestKind = NosCore.Packets.Enumerations.FamilyQuestKind;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ChannelCommunicationService.Handlers;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ChannelCommunicationService.Handlers
{
    [TestClass]
    public class FamilyChangedDataMessageHandlerTests
    {
        private TestWorld World;
        private ClientSession _member;
        private ClientSession _joiner;
        private ClientSession _bystander;
        private Mock<IFamilyService> _familyService;
        private Mock<IPubSubHub> _pubSubHub;
        private FamilyChangedDataMessageChannelCommunicationMessageHandler _handler;
        private readonly NosCore.GameObject.Services.FamilyService.Family _family = new() { FamilyId = 42, Name = "Testers", MaxSize = 50 };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _member = await World.CreateSessionAsync();
            _joiner = await World.CreateSessionAsync();
            _bystander = await World.CreateSessionAsync();
            _member.Character.Family = _family;
            _joiner.Character.Family = null;
            _bystander.Character.Family = null;
            var sessions = new[] { _member, _joiner, _bystander };
            var registry = new Mock<ISessionRegistry>();
            registry.Setup(s => s.GetSessions(It.IsAny<Func<ClientSession, bool>?>()))
                .Returns((Func<ClientSession, bool>? predicate) => predicate == null ? sessions : sessions.Where(predicate));
            _familyService = new Mock<IFamilyService>();
            _familyService.Setup(s => s.GetFamilyAsync(It.IsAny<long>())).ReturnsAsync(_family);
            var bystanderId = _bystander.Character.CharacterId;
            _familyService.Setup(s => s.GetFamilyAsync(bystanderId)).ReturnsAsync((NosCore.GameObject.Services.FamilyService.Family?)null);
            _familyService.Setup(s => s.GetMemberCharactersAsync(It.IsAny<NosCore.GameObject.Services.FamilyService.Family>())).ReturnsAsync(new List<CharacterDto>());
            _pubSubHub = new Mock<IPubSubHub>();
            _pubSubHub.Setup(s => s.GetOnlineCharacterIdsAsync()).ReturnsAsync(new HashSet<long>());
            var management = new FamilyManagementService(_familyService.Object, _pubSubHub.Object, new FamilyExperienceService(),
                registry.Object,
                new Mock<IFamilyLogService>().Object, new Mock<IFamilyContributionService>().Object, World.Clock);
            _handler = new FamilyChangedDataMessageChannelCommunicationMessageHandler(registry.Object,
                new FamilyNewsService(registry.Object, _familyService.Object, management, World.Create<BattleStatsProvider>(),
                    World.Create<GameObject.Services.FactionService.FactionService>(), World.Create<ArenaBoardService>()), management);
            foreach (var session in sessions)
            {
                session.LastPackets.Clear();
            }
        }

        [TestMethod]
        public async Task TheNewMemberGetsTheFamilyAndTheMapSeesTheTag()
        {
            await _handler.Handle(new FamilyChangedData { FamilyId = 42, CharacterIds = { _joiner.Character.CharacterId }, JoinedCharacterName = "Bob" });

            Assert.AreEqual(42, _joiner.Character.Family?.FamilyId);
            Assert.IsTrue(_joiner.LastPackets.OfType<GInfoPacket>().Any());
            var tag = _bystander.LastPackets.OfType<GidxPacket>().Single();
            Assert.AreEqual(_joiner.Character.VisualId, tag.VisualId);
            Assert.AreEqual(42, tag.FamilyId);
        }

        [TestMethod]
        public async Task TheFamilyArenaBoardFollowsANewMember()
        {
            var arena = World.GetBaseMap(0);
            arena.Map = ArenaTestMap.Create();
            arena.Map.Arena = ArenaType.Family;
            arena.MapInstanceType = MapInstanceType.ArenaInstance;
            _joiner.Character.MapInstance = arena;

            await _handler.Handle(new FamilyChangedData { FamilyId = 42, CharacterIds = { _joiner.Character.CharacterId } });

            Assert.AreEqual(AscrPacketType.Family, _joiner.LastPackets.OfType<AscrPacket>().Single().Type);
        }

        [TestMethod]
        public async Task OnlyAJoinTakesThePowerAwayNotANewRank()
        {
            _member.Character.Faction = FactionType.Demon;
            _joiner.Character.Faction = FactionType.Demon;

            await _handler.Handle(new FamilyChangedData
            {
                FamilyId = 42,
                CharacterIds = { _member.Character.CharacterId, _joiner.Character.CharacterId }
            });

            Assert.AreEqual(FactionType.Demon, _member.Character.Faction);
            Assert.AreEqual(FactionType.Neutral, _joiner.Character.Faction);
        }

        [TestMethod]
        public async Task EveryMemberGetsTheRefreshedMemberList()
        {
            await _handler.Handle(new FamilyChangedData { FamilyId = 42 });

            Assert.IsTrue(_member.LastPackets.OfType<GInfoPacket>().Any());
            Assert.IsTrue(_member.LastPackets.OfType<GmbrPacket>().Any());
            Assert.IsTrue(_member.LastPackets.OfType<GmsgPacket>().Any());
            Assert.AreEqual(0, _bystander.LastPackets.OfType<GmbrPacket>().Count());
        }

        [TestMethod]
        public async Task AMemberLoggingOutDuringTheUpdateDoesNotStopTheOthersGettingIt()
        {
            var member = _member.Character;
            _familyService.Setup(s => s.GetFamilyAsync(member.CharacterId)).ReturnsAsync(() =>
            {
                member.World.DestroyEntity(member.Entity);
                return _family;
            });

            await _handler.Handle(new FamilyChangedData { FamilyId = 42, CharacterIds = { _joiner.Character.CharacterId } });

            Assert.AreEqual(42, _joiner.Character.Family?.FamilyId);
            Assert.IsTrue(_joiner.LastPackets.OfType<GmbrPacket>().Any());
        }

        [TestMethod]
        public async Task EveryoneIsUpdatedWhileTheMasterDoesNotAnswer()
        {
            _pubSubHub.Setup(s => s.GetOnlineCharacterIdsAsync()).ThrowsAsync(new MasterUnavailableException("GetOnlineCharacterIdsRequest"));

            await _handler.Handle(new FamilyChangedData { FamilyId = 42, CharacterIds = { _joiner.Character.CharacterId }, JoinedCharacterName = "Bob" });

            Assert.AreEqual(42, _joiner.Character.Family?.FamilyId);
            Assert.IsTrue(_member.LastPackets.OfType<GmbrPacket>().Any());
            Assert.IsTrue(_joiner.LastPackets.OfType<GmbrPacket>().Any());
            _pubSubHub.Verify(s => s.GetOnlineCharacterIdsAsync(), Times.Once);
        }

        [TestMethod]
        public async Task OnlyTheTitledMemberHearsTheHeadGaveThemATitle()
        {
            await _handler.Handle(new FamilyChangedData { FamilyId = 42, TitledCharacterId = _member.Character.CharacterId });

            Assert.AreEqual(Game18NConstString.FamilyHeadGiveTitle, _member.LastPackets.OfType<InfoiPacket>().Single().Message);
            Assert.AreEqual(0, _joiner.LastPackets.OfType<InfoiPacket>().Count());
            Assert.AreEqual(0, _bystander.LastPackets.OfType<InfoiPacket>().Count());
        }

        [TestMethod]
        public async Task OnlyTheMemberWhoTookPartHearsOfTheirActionPoints()
        {
            _joiner.Character.Family = _family;

            await _handler.Handle(new FamilyChangedData { FamilyId = 42, Contributions = { new MissionContribution(_member.Character.CharacterId, 200) } });

            var told = _member.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.RecivedActionPoints, told.Message);
            Assert.AreEqual(200L, told.Game18NArguments[0]);
            Assert.AreEqual(0, _joiner.LastPackets.OfType<SayiPacket>().Count());
        }

        [TestMethod]
        public async Task EveryMemberHearsTheFamilyLevelledUp()
        {
            await _handler.Handle(new FamilyChangedData { FamilyId = 42, ReachedFamilyLevel = 2 });

            var announced = _member.LastPackets.OfType<MsgiPacket>().Single();
            Assert.AreEqual(Game18NConstString.FamilyLevelIncreased, announced.Message);
            Assert.AreEqual(2L, announced.Game18NArguments[0]);
            Assert.AreEqual(0, _bystander.LastPackets.OfType<MsgiPacket>().Count());
        }

        [TestMethod]
        public async Task TheMapSeesTheNewFamilyLevelOnTheTag()
        {
            await _handler.Handle(new FamilyChangedData { FamilyId = 42, ReachedFamilyLevel = 2 });

            Assert.AreEqual(_member.Character.VisualId, _bystander.LastPackets.OfType<GidxPacket>().Single().VisualId);
        }

        [TestMethod]
        public async Task EveryoneHearsWhichAchievementAFamilyUnlocked()
        {
            await _handler.Handle(new FamilyChangedData { FamilyId = 42, FamilyName = "Testers", UnlockedAchievements = { 9618 } });

            foreach (var session in new[] { _member, _joiner, _bystander })
            {
                PacketAssert.AreEqual(
                    I18NPackets.Msgi2(MessageType.Default, Game18NConstString.FamilyUnlockAchievement, 5, "Testers", (short)9618),
                    session.LastPackets.OfType<Msgi2Packet>().Single());
            }
        }

        [TestMethod]
        public async Task AnUnlockIsHeardEvenWhenOneMembersFamilyCannotBeRead()
        {
            var memberId = _member.Character.CharacterId;
            _familyService.Setup(s => s.GetFamilyAsync(memberId)).ThrowsAsync(new InvalidOperationException());

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _handler.Handle(
                new FamilyChangedData { FamilyId = 42, FamilyName = "Testers", UnlockedAchievements = { 9618 } }));

            Assert.AreEqual(1, _bystander.LastPackets.OfType<Msgi2Packet>().Count());
        }

        [TestMethod]
        public async Task EveryMemberHearsWhoJoined()
        {
            await _handler.Handle(new FamilyChangedData { FamilyId = 42, CharacterIds = { _joiner.Character.CharacterId }, JoinedCharacterName = "Bob" });

            foreach (var session in new[] { _member, _joiner })
            {
                var joined = session.LastPackets.OfType<Msgi2Packet>().Single();
                Assert.AreEqual(Game18NConstString.JoinedFamily, joined.Message);
            }

            Assert.AreEqual(0, _bystander.LastPackets.OfType<Msgi2Packet>().Count());
        }

        [TestMethod]
        public async Task TheNewMemberIsToldTheHistoryCanBeRead()
        {
            await _handler.Handle(new FamilyChangedData { FamilyId = 42, CharacterIds = { _joiner.Character.CharacterId }, JoinedCharacterName = "Bob" });

            Assert.AreEqual(1, _joiner.LastPackets.OfType<FhisStcPacket>().Count());
            Assert.AreEqual(0, _member.LastPackets.OfType<FhisStcPacket>().Count());
        }

        [TestMethod]
        public async Task SomeoneWhoLeftIsNotToldAboutTheHistory()
        {
            _bystander.Character.Family = _family;

            await _handler.Handle(new FamilyChangedData { FamilyId = 42, CharacterIds = { _bystander.Character.CharacterId } });

            Assert.AreEqual(0, _bystander.LastPackets.OfType<FhisStcPacket>().Count());
        }

        [TestMethod]
        public async Task SomeoneWhoLeftLosesTheFamily()
        {
            _bystander.Character.Family = _family;

            await _handler.Handle(new FamilyChangedData { FamilyId = 42, CharacterIds = { _bystander.Character.CharacterId } });

            Assert.IsNull(_bystander.Character.Family);
            var tag = _member.LastPackets.OfType<GidxPacket>().Single();
            Assert.AreEqual(_bystander.Character.VisualId, tag.VisualId);
            Assert.IsNull(tag.FamilyId);
        }

        [TestMethod]
        public async Task TheLastToLeaveLosesTheTagWithoutAskingWhoIsOnline()
        {
            _member.Character.Family = null;
            _bystander.Character.Family = _family;

            await _handler.Handle(new FamilyChangedData { FamilyId = 42, CharacterIds = { _bystander.Character.CharacterId } });

            Assert.IsNull(_member.LastPackets.OfType<GidxPacket>().Single().FamilyId);
            _pubSubHub.Verify(s => s.GetOnlineCharacterIdsAsync(), Times.Never);
        }
    }
}
