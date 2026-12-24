//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using Moq;
using NosCore.Data.WebApi;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Interfaces;
using System.Collections.Generic;
using NosCore.GameObject.Services.ChatService;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ChatService
{
    [TestClass]
    public class SayTests
    {
        private TestWorld World;
        private NosCore.GameObject.Services.ChatService.ChatService Chat;
        private ClientSession Session;
        private ClientSession Onlooker;
        private Mock<IBlacklistCacheService> BlacklistCache;
        private ISessionMatcher? BroadcastMatcher;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Inject<IPenaltyService>(World.Create<NosCore.GameObject.Services.PenaltyService.PenaltyService>());
            BlacklistCache = World.Freeze<Mock<IBlacklistCacheService>>();
            BlacklistCache.Setup(s => s.GetBlacklistedAsync(It.IsAny<long>()))
                .ReturnsAsync(new List<CharacterRelationStatus>());
            Chat = World.Create<NosCore.GameObject.Services.ChatService.ChatService>();
        }

        [TestMethod]
        public async Task SayMessageShouldExecuteWithoutError()
        {
            await new Spec("Say message should execute without error")
                .Given(CharacterIsOnMap)
                .WhenAsync(SendingSayMessage)
                .Then(HandlerShouldCompleteSuccessfully)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SayMessageShouldNotBeSentBackToSender()
        {
            await new Spec("Say message should not be sent back to sender")
                .Given(CharacterIsOnMap)
                .WhenAsync(SendingSayMessage)
                .Then(SenderShouldNotReceiveOwnMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALineLongerThanTheChatBoxIsCut()
        {
            await new Spec("A line longer than the chat box is cut")
                .Given(CharacterIsOnMap)
                .WhenAsync(SayingAHundredCharacters)
                .Then(TheMapHearsTheFirstSixty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EmptyMessageShouldBeHandled()
        {
            await new Spec("Empty message should be handled")
                .Given(CharacterIsOnMap)
                .WhenAsync(SendingEmptyMessage)
                .Then(HandlerShouldCompleteSuccessfully)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMutedSpeakersWordsReachNobody()
        {
            await new Spec("A muted speaker's words reach nobody")
                .Given(CharacterIsOnMap)
                .AndAsync(TheAccountIsMutedFor_Minutes, 90)
                .WhenAsync(SendingSayMessage)
                .Then(TheMapSeesThePenaltyBubbleInsteadOfTheWords)
                .And(TheSpeakerIsToldTheMinutesLeft, 90L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMinutesLeftAreRoundedUp()
        {
            await new Spec("The minutes left are rounded up")
                .Given(CharacterIsOnMap)
                .AndAsync(TheAccountIsMutedFor_Minutes, 90)
                .And(Time_Passes, Duration.FromSeconds(30))
                .WhenAsync(SendingSayMessage)
                .Then(TheSpeakerIsToldTheMinutesLeft, 90L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMuteThatHasEndedLetsTheWordsThrough()
        {
            await new Spec("A mute that has ended lets the words through")
                .Given(CharacterIsOnMap)
                .AndAsync(TheAccountIsMutedFor_Minutes, 90)
                .And(Time_Passes, Duration.FromMinutes(90))
                .WhenAsync(SendingSayMessage)
                .Then(TheMapHearsTheWords)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWhoBlockedTheSpeakerDoesNotHearThem()
        {
            await new Spec("Someone who blocked the speaker does not hear them")
                .GivenAsync(AnOnlookerStandsOnTheSameMap)
                .And(TheOnlookerBlockedTheSpeaker)
                .WhenAsync(SendingSayMessage)
                .Then(TheOnlookerIsLeftOut_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWhoDidNotBlockTheSpeakerHearsThem()
        {
            await new Spec("Someone who did not block the speaker hears them")
                .GivenAsync(AnOnlookerStandsOnTheSameMap)
                .WhenAsync(SendingSayMessage)
                .Then(TheOnlookerIsLeftOut_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(ArenaTeamType.Zenas, ArenaTeamType.Zenas, false)]
        [DataRow(ArenaTeamType.Zenas, ArenaTeamType.Erenia, true)]
        [DataRow(ArenaTeamType.Erenia, null, true)]
        [DataRow(null, ArenaTeamType.Zenas, false)]
        public async Task OnlyTheirOwnTeamHearsAnArenaFighter(ArenaTeamType? speaker, ArenaTeamType? onlooker, bool leftOut)
        {
            await new Spec("Only their own team hears an arena fighter")
                .GivenAsync(AnOnlookerStandsOnTheSameMap)
                .And(TheSpeakerFightsFor_AndTheOnlookerFor_, speaker, onlooker)
                .WhenAsync(SendingSayMessage)
                .Then(TheOnlookerIsLeftOut_, leftOut)
                .ExecuteAsync();
        }

        private void TheSpeakerFightsFor_AndTheOnlookerFor_(ArenaTeamType? speaker, ArenaTeamType? onlooker)
        {
            Session.Character.TalentArenaTeam = speaker;
            Onlooker.Character.TalentArenaTeam = onlooker;
        }

        private async Task AnOnlookerStandsOnTheSameMap()
        {
            var map = World.GetBaseMap(1);
            Session.Character.MapInstance = map;
            Onlooker = await World.CreateSessionAsync();
            Onlooker.Character.MapInstance = map;
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = Onlooker.Channel.NotNull().Id,
                SessionId = Onlooker.SessionId,
                Sender = Onlooker,
                AccountName = Onlooker.Account.Name,
                Disconnect = () => Task.CompletedTask,
                CharacterId = Onlooker.Character.CharacterId,
                MapInstanceId = map.MapInstanceId,
            });
            var mapSessions = new Mock<ISessionGroup>();
            mapSessions.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((_, matcher) => BroadcastMatcher = matcher)
                .Returns(Task.CompletedTask);
            map.Sessions = mapSessions.Object;
        }

        private void TheOnlookerBlockedTheSpeaker()
        {
            var onlookerId = Onlooker.Character.CharacterId;
            BlacklistCache.Setup(s => s.GetBlacklistedAsync(onlookerId))
                .ReturnsAsync(new List<CharacterRelationStatus>
                {
                    new() { CharacterId = Session.Character.CharacterId, RelationType = CharacterRelationType.Blocked }
                });
        }

        private void TheOnlookerIsLeftOut_(bool leftOut)
        {
            Assert.IsNotNull(BroadcastMatcher);
            Assert.AreEqual(!leftOut, BroadcastMatcher.Matches(Onlooker.Channel.NotNull().Id));
            Assert.IsFalse(BroadcastMatcher.Matches(Session.Channel.NotNull().Id));
        }

        private Task TheAccountIsMutedFor_Minutes(int minutes)
        {
            var now = World.Clock.GetCurrentInstant();
            return World.PenaltyLogDao.TryInsertOrUpdateAsync(new PenaltyLogDto
            {
                AccountId = Session.Account.AccountId,
                Penalty = PenaltyType.Muted,
                DateStart = now,
                DateEnd = now.Plus(Duration.FromMinutes(minutes)),
                AdminName = "admin",
                Reason = "test",
            });
        }

        private void Time_Passes(Duration time) => World.Clock.Advance(time);

        private void TheMapSeesThePenaltyBubbleInsteadOfTheWords()
        {
            var map = Session.Character.MapInstance;
            Assert.IsFalse(map.LastPackets.OfType<SayPacket>().Any());
            var bubble = map.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.IAmUnderPenalty, bubble.Message);
            Assert.AreEqual(SayColorType.BubbleOnly, bubble.Type);
            Assert.AreEqual(Session.Character.VisualId, bubble.VisualId);
        }

        private void TheSpeakerIsToldTheMinutesLeft(long minutes)
        {
            var told = Session.LastPackets.OfType<SayiPacket>().Single(p => p.Message == Game18NConstString.RemainingPunishment);
            Assert.AreEqual(minutes, told.Game18NArguments[0]);
        }

        private void TheMapHearsTheWords()
        {
            var map = Session.Character.MapInstance;
            Assert.AreEqual("Hello everyone!", map.LastPackets.OfType<SayPacket>().Single().Message);
            Assert.IsFalse(map.LastPackets.OfType<SayiPacket>().Any());
        }

        private void CharacterIsOnMap()
        {
            Session.Character.MapInstance = World.GetBaseMap(1);
        }

        private async Task SayingAHundredCharacters()
        {
            await Chat.SayAsync(Session, new string('a', 100));
        }

        private void TheMapHearsTheFirstSixty()
        {
            Assert.AreEqual(new string('a', 60), Session.Character.MapInstance.LastPackets.OfType<SayPacket>().Single().Message);
        }

        private async Task SendingSayMessage()
        {
            await Chat.SayAsync(Session, "Hello everyone!");
        }

        private async Task SendingEmptyMessage()
        {
            await Chat.SayAsync(Session, "");
        }

        private void HandlerShouldCompleteSuccessfully()
        {
            // If we reached here, the handler completed without throwing
            Assert.AreEqual(0, Session.LastPackets.Count);
        }

        private void SenderShouldNotReceiveOwnMessage()
        {
            Assert.AreEqual(0, Session.LastPackets.Count);
        }
    }
}
