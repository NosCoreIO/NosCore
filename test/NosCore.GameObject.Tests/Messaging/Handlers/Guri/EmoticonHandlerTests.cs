//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Data.WebApi;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Guri
{
    [TestClass]
    public class EmoticonHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private ClientSession _onlooker;
        private EmoticonHandler _handler;
        private ISessionMatcher? _broadcastMatcher;
        private IPacket[]? _broadcastPackets;
        private Mock<IBlacklistCacheService> _blacklistCache;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _onlooker = await World.CreateSessionAsync();
            var map = World.GetBaseMap(1);
            _session.Character.MapInstance = map;
            _onlooker.Character.MapInstance = map;
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = _onlooker.Channel.NotNull().Id,
                SessionId = _onlooker.SessionId,
                Sender = _onlooker,
                AccountName = _onlooker.Account.Name,
                Disconnect = () => Task.CompletedTask,
                CharacterId = _onlooker.Character.CharacterId,
                MapInstanceId = map.MapInstanceId,
            });
            var mapSessions = new Mock<ISessionGroup>();
            mapSessions.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((packets, matcher) =>
                {
                    _broadcastPackets = packets;
                    _broadcastMatcher = matcher;
                })
                .Returns(Task.CompletedTask);
            map.Sessions = mapSessions.Object;
            _blacklistCache = World.Freeze<Mock<IBlacklistCacheService>>();
            _blacklistCache.Setup(s => s.GetBlacklistedAsync(It.IsAny<long>()))
                .ReturnsAsync(new List<CharacterRelationStatus>());
            _handler = World.Create<EmoticonHandler>();
        }

        [TestMethod]
        public async Task DataBelowRangeIsIgnored()
        {
            await new Spec("Data < 973 is out of the emoticon range and ignored")
                .Given(EmoticonsAreAllowed)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 972, _Owner())
                .Then(NoEffPacketShouldHaveBeenBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DataAboveRangeIsIgnored()
        {
            await new Spec("Data > 999 is out of the emoticon range and ignored")
                .Given(EmoticonsAreAllowed)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 1000, _Owner())
                .Then(NoEffPacketShouldHaveBeenBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WrongGuriTypeIsIgnored()
        {
            await new Spec("Guri type other than TextInput is ignored by the emoticon handler")
                .Given(EmoticonsAreAllowed)
                .WhenAsync(HandlingGuri_, GuriPacketType.AfterSumming, 973, _Owner())
                .Then(NoEffPacketShouldHaveBeenBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EmoticonsBlockedSuppressesBroadcast()
        {
            await new Spec("Character with EmoticonsBlocked flag does not broadcast the effect")
                .Given(EmoticonsAreBlocked)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 975, _Owner())
                .Then(NoEffPacketShouldHaveBeenBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlookerBlockingEmoticonsDoesNotSeeTheEffect()
        {
            await new Spec("An onlooker who blocks emoticons is left out of the broadcast")
                .Given(EmoticonsAreAllowed)
                .And(OnlookerBlocksEmoticons)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 975, _Owner())
                .Then(OnlookerShouldNotReceiveTheEffect)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlookerAllowingEmoticonsSeesTheEffect()
        {
            await new Spec("An onlooker who allows emoticons receives the broadcast")
                .Given(EmoticonsAreAllowed)
                .And(OnlookerAllowsEmoticons)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 975, _Owner())
                .Then(OnlookerShouldReceiveTheEffect)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlookerWhoBlacklistedTheSenderDoesNotSeeTheEffect()
        {
            await new Spec("An onlooker who blacklisted the sender is left out of the broadcast")
                .Given(EmoticonsAreAllowed)
                .And(OnlookerAllowsEmoticons)
                .And(OnlookerBlacklistedTheSender)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 975, _Owner())
                .Then(OnlookerShouldNotReceiveTheEffect)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SpoofedVisualIdIsIgnored()
        {
            await new Spec("Packet with a VisualId not matching the caller's character is anti-spoof ignored")
                .Given(EmoticonsAreAllowed)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 975, 999999L)
                .Then(NoEffPacketShouldHaveBeenBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEmoticonOnTheOwnPetIsShownAboveThePet()
        {
            await new Spec("An emoticon aimed at the player's own pet is shown above the pet")
                .Given(EmoticonsAreAllowed)
                .AndAsync(ThePlayerHasAPetOut)
                .WhenAsync(EmotingOnThePet)
                .Then(ThePetShouldShowTheEmoticon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEmoticonOnAnotherPlayersPetIsIgnored()
        {
            await new Spec("An emoticon aimed at someone else's pet is ignored")
                .Given(EmoticonsAreAllowed)
                .AndAsync(TheOnlookerHasAPetOut)
                .WhenAsync(EmotingOnTheOnlookersPet)
                .Then(NoEffPacketShouldHaveBeenBroadcast)
                .ExecuteAsync();
        }

        private Mate? _pet;
        private Mate? _onlookerPet;

        private async Task ThePlayerHasAPetOut() => _pet = await PetOutFor(_session);

        private async Task TheOnlookerHasAPetOut() => _onlookerPet = await PetOutFor(_onlooker);

        private async Task<Mate> PetOutFor(ClientSession owner)
        {
            var pet = TestMates.Pet(owner.Character.CharacterId);
            owner.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(owner.Character, owner.Character.MapInstance,
                owner.Character.PositionX, owner.Character.PositionY, World.Create<PartnerSkillCatalog>());
            _broadcastMatcher = null;
            _broadcastPackets = null;
            return pet;
        }

        private Task EmotingOnThePet() => HandlingGuri_(GuriPacketType.TextInput, 975, _pet.NotNull().MateTransportId);

        private Task EmotingOnTheOnlookersPet() =>
            HandlingGuri_(GuriPacketType.TextInput, 975, _onlookerPet.NotNull().MateTransportId);

        private void ThePetShouldShowTheEmoticon()
        {
            var eff = _broadcastPackets.NotNull().OfType<EffectPacket>().Single();
            Assert.AreEqual(VisualType.Npc, eff.EffectType);
            Assert.AreEqual(_pet.NotNull().MateTransportId, eff.VisualEntityId);
            Assert.AreEqual(975 + 4099, eff.Id);
        }

        private void OnlookerBlacklistedTheSender()
        {
            var onlookerId = _onlooker.Character.CharacterId;
            _blacklistCache.Setup(s => s.GetBlacklistedAsync(onlookerId))
                .ReturnsAsync(new List<CharacterRelationStatus>
                {
                    new() { CharacterId = _session.Character.CharacterId, RelationType = CharacterRelationType.Blocked }
                });
        }

        private long _Owner() => _session.Character.CharacterId;

        private void EmoticonsAreAllowed() => _session.Character.EmoticonsBlocked = false;
        private void EmoticonsAreBlocked() => _session.Character.EmoticonsBlocked = true;
        private void OnlookerBlocksEmoticons() => _onlooker.Character.EmoticonsBlocked = true;
        private void OnlookerAllowsEmoticons() => _onlooker.Character.EmoticonsBlocked = false;

        private void OnlookerShouldNotReceiveTheEffect()
        {
            Assert.IsNotNull(_broadcastMatcher);
            Assert.IsFalse(_broadcastMatcher.Matches(_onlooker.Channel.NotNull().Id));
            Assert.IsTrue(_broadcastMatcher.Matches(_session.Channel.NotNull().Id));
        }

        private void OnlookerShouldReceiveTheEffect()
        {
            Assert.IsNotNull(_broadcastMatcher);
            Assert.IsTrue(_broadcastMatcher.Matches(_onlooker.Channel.NotNull().Id));
        }

        private async Task HandlingGuri_(GuriPacketType type, int data, long visualId)
        {
            var packet = new GuriPacket
            {
                Type = type,
                Data = data,
                VisualId = visualId,
            };
            await _handler.HandleRoutedAsync(new GuriPacketReceivedEvent(_session, packet));
        }

        private void NoEffPacketShouldHaveBeenBroadcast()
        {
            Assert.IsNull(_broadcastMatcher, "Expected no broadcast");
            Assert.IsFalse(_session.LastPackets.OfType<EffectPacket>().Any(),
                "Expected no EffectPacket broadcast");
        }
    }
}
