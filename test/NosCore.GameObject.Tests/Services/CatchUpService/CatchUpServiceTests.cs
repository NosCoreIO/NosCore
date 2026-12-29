//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ChannelCommunicationService.Handlers;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.CatchUpService;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using CatchUp = NosCore.GameObject.Services.CatchUpService.CatchUpService;

namespace NosCore.GameObject.Tests.Services.CatchUpService
{
    [TestClass]
    public class CatchUpServiceTests
    {
        private const long FamilyId = 42;
        private TestWorld World;
        private ClientSession First;
        private ClientSession Second;
        private Mock<IChannel> FirstChannel;
        private Mock<IChannel> SecondChannel;
        private Mock<IFamilyService> Families;
        private Mock<IFamilyNewsService> FamilyNews;
        private Mock<IMailHub> Mail;
        private CatchUp Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.PubSubHub.Setup(h => h.GetOnlineCharacterIdsAsync()).ReturnsAsync(new HashSet<long>());
            World.FriendHub.Setup(h => h.GetFriendsAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>());
            World.BlacklistHub.Setup(h => h.GetBlacklistedAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>());
            Families = World.Freeze<Mock<IFamilyService>>();
            Families.Setup(f => f.GetFamilyAsync(It.IsAny<long>())).ReturnsAsync((Family?)null);
            FamilyNews = World.Freeze<Mock<IFamilyNewsService>>();
            Mail = World.Freeze<Mock<IMailHub>>();
            Mail.Setup(m => m.GetMails(-1, It.IsAny<long>(), false)).ReturnsAsync(new List<MailData>());
            First = await World.CreateSessionAsync();
            Second = await World.CreateSessionAsync();
            FirstChannel = ChannelOf(First);
            SecondChannel = ChannelOf(Second);
            First.Character.Family = null;
            Second.Character.Family = null;
            First.LastPackets.Clear();
            Second.LastPackets.Clear();
            Service = World.Create<CatchUp>();
        }

        [TestMethod]
        public async Task ADelayedSignOutRefreshesOnlyFriends()
        {
            var clients = new MasterClientList();
            World.Inject(clients);
            World.Inject<ICatchUpService>(Service);
            var handler = World.Create<CatchUpDataMessageChannelCommunicationMessageHandler>();
            World.PubSubHub.Setup(h => h.SendMessageAsync(It.IsAny<CatchUpData>()))
                .Returns(async (IMessage data) =>
                {
                    await handler.Handle((CatchUpData)data);
                    return true;
                });

            clients.Channels["world"] = new ChannelInfo { Host = "127.0.0.1" };
            World.Create<ChannelHub>().PingChannel("world", [new ReleasedSession(7, Guid.NewGuid())]);
            World.Clock.Advance(ChannelHub.ReturnWindow);
            await World.Create<CatchUpMonitor>().SweepAsync();

            Assert.AreEqual(1, First.LastPackets.OfType<FinitPacket>().Count());
            Assert.AreEqual(1, Second.LastPackets.OfType<FinitPacket>().Count());
            Families.Verify(h => h.GetFamilyAsync(It.IsAny<long>()), Times.Never);
            Mail.Verify(h => h.GetMails(-1, It.IsAny<long>(), false), Times.Never);
            World.BlacklistHub.Verify(h => h.GetBlacklistedAsync(It.IsAny<long>()), Times.Never);
        }

        [TestMethod]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public async Task TheLatestFriendStatusSurvivesARefresh(bool failed, bool returned)
        {
            const long traveller = 999;
            var id = First.Character.CharacterId;
            var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var family = new TaskCompletionSource<Family?>(TaskCreationOptions.RunContinuationsAsynchronously);
            Families.Setup(f => f.GetFamilyAsync(id)).Callback(() => reading.TrySetResult()).Returns(family.Task);
            World.FriendHub.Setup(h => h.GetFriendsAsync(id))
                .ReturnsAsync([new CharacterRelationStatus { CharacterId = traveller, CharacterName = "Traveller" }]);
            var online = true;
            World.PubSubHub.Setup(h => h.GetOnlineCharacterIdsAsync()).ReturnsAsync(() =>
                online ? new HashSet<long> { traveller } : new HashSet<long>());
            var notice = World.Create<FriendConnectionDataMessageChannelCommunicationMessageHandler>();

            var refresh = ThePlayersCatchUp();
            await reading.Task.WaitAsync(TimeSpan.FromSeconds(5));
            online = returned;
            var departure = notice.Handle(new FriendConnectionData
            {
                CharacterId = traveller, Name = "Traveller", FriendIds = [id], IsConnected = false
            });
            var queued = departure.IsCompletedSuccessfully;
            if (failed)
            {
                family.SetException(new InvalidOperationException());
            }
            else
            {
                family.SetResult(null);
            }

            await Task.WhenAll(refresh, departure);
            Assert.IsTrue(queued, "A slow list held up the channel's next friend notice.");

            var packets = First.LastPackets.Where(p => p is FinitPacket or FinfoPacket).ToList();
            if (failed)
            {
                Assert.IsEmpty(packets.OfType<FinitPacket>());
            }
            else
            {
                Assert.IsTrue(packets.OfType<FinitPacket>().Single().SubPackets.NotNull().Single().NotNull().IsOnline);
            }

            if (returned)
            {
                Assert.IsEmpty(packets.OfType<FinfoPacket>());
                return;
            }

            Assert.IsFalse(packets.OfType<FinfoPacket>().Single().FriendList.NotNull().Single().NotNull().IsConnected);
            Assert.IsInstanceOfType<FinfoPacket>(packets.Last());
        }

        [TestMethod]
        public async Task AnUnrelatedPacketDoesNotHoldUpTheNextFriendsNotice()
        {
            var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            async Task HoldSecondAsync()
            {
                using var turn = await Second.PacketLock.AcquireAsync();
                held.SetResult();
                await done.Task;
            }

            var busy = HoldSecondAsync();
            await held.Task;
            var notice = World.Create<FriendConnectionDataMessageChannelCommunicationMessageHandler>();
            async Task SendInOrderAsync()
            {
                await notice.Handle(new FriendConnectionData { CharacterId = 998, FriendIds = [Second.Character.CharacterId] });
                await notice.Handle(new FriendConnectionData { CharacterId = 999, FriendIds = [First.Character.CharacterId] });
            }

            var sent = SendInOrderAsync();
            try
            {
                await sent.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.IsTrue(First.LastPackets.OfType<FinfoPacket>().Any());
            }
            finally
            {
                done.SetResult();
                await Task.WhenAll(busy, sent);
            }
        }

        [TestMethod]
        public async Task EveryPlayerSeesTheirListsAgain()
        {
            await new Spec("Every player sees their friends and blacklist again")
                .WhenAsync(ThePlayersCatchUp)
                .Then(_ShouldSeeTheirLists, First)
                .And(_ShouldSeeTheirLists, Second)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnePlayerWhoFailsDoesNotCostTheOthersTheirs()
        {
            await new Spec("One player who fails does not cost the others theirs")
                .Given(ReadingTheFamilyOf_FailsWith_, First, (Exception)new InvalidOperationException())
                .WhenAsync(ThePlayersCatchUp)
                .Then(_ShouldSeeTheirLists, Second)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMasterThatIsGoneAgainLeavesTheRestForAnotherTry()
        {
            await new Spec("A master that is gone again leaves the rest for another try")
                .Given(TheMasterDoesNotAnswer)
                .WhenAsync(TheCatchUpIsInterrupted)
                .Then(_ShouldSeeNothing, Second)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMissedNoteIsListedOnce()
        {
            await new Spec("A missed note is listed once, and told of")
                .Given(_HasANewNote, First)
                .WhenAsync(ThePlayersCatchUp)
                .AndAsync(ThePlayersCatchUp)
                .Then(TheNoteShouldBeListedOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true, false, DisplayName = "left")]
        [DataRow(false, true, DisplayName = "joined")]
        public async Task AMissedChangeOfFamilyIsToldAsOne(bool held, bool stored)
        {
            await new Spec("Having joined or left a family meanwhile is told as a change of membership")
                .Given(_HoldsAFamily_AndIsStoredInOne_, First, held, stored)
                .WhenAsync(ThePlayersCatchUp)
                .Then(TheFamilyNewsShouldNameTheMember_, true)
                .And(TheHistoryShouldBeOfferedAgain_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMissedPromotionIsToldToo()
        {
            await new Spec("Having been promoted meanwhile is told, so the rank under the name changes")
                .Given(_WasPromotedMeanwhile, First)
                .WhenAsync(ThePlayersCatchUp)
                .Then(TheFamilyNewsShouldNameTheMember_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWhoStayedIsOnlyShownTheFamilyAgain()
        {
            await new Spec("A member who stayed is only shown the family again")
                .Given(_HoldsAFamily_AndIsStoredInOne_, First, true, true)
                .WhenAsync(ThePlayersCatchUp)
                .Then(TheFamilyNewsShouldNameTheMember_, false)
                .And(TheHistoryShouldBeOfferedAgain_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneBannedMeanwhileIsSentOff()
        {
            await new Spec("Someone banned meanwhile is sent off, the others stay")
                .GivenAsync(_IsBanned, First)
                .WhenAsync(ThePlayersCatchUp)
                .Then(_ShouldBeSentOff_, FirstChannel, true)
                .And(_ShouldBeSentOff_, SecondChannel, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneBannedOnTheCharacterScreenIsSentOff()
        {
            await new Spec("Someone banned while choosing a character is sent off too")
                .GivenAsync(_IsBanned, First)
                .And(_IsOnTheCharacterScreen, First)
                .WhenAsync(ThePlayersCatchUp)
                .Then(_ShouldBeSentOff_, FirstChannel, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerStillLoadingInGetsTheirListsFromTheirEntry()
        {
            await new Spec("A player still loading in is only shown their family; their entry sends the lists")
                .GivenAsync(AFamilyMemberWithANewNoteIsStillLoadingIn)
                .WhenAsync(ThePlayersCatchUp)
                .Then(TheFamilyNewsShouldNameTheMember_, false)
                .And(NoListShouldBeSentAhead)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhoIsOnlineIsReadForEachPlayer()
        {
            await new Spec("Each player is told who is online by then, not when the first was told")
                .Given(TheirFriendLeavesAfterTheFirstPlayerIsTold)
                .WhenAsync(ThePlayersCatchUp)
                .Then(TheOtherShouldSeeTheFriendOffline)
                .ExecuteAsync();
        }

        private void _IsOnTheCharacterScreen(ClientSession session) => session.ClearPlayerEntity();

        private async Task AFamilyMemberWithANewNoteIsStillLoadingIn()
        {
            First = await World.CreateSessionAsync(isLoadingIn: true);
            FirstChannel = ChannelOf(First);
            _HasANewNote(First);
            _HoldsAFamily_AndIsStoredInOne_(First, true, true);
            First.LastPackets.Clear();
        }

        private void NoListShouldBeSentAhead()
        {
            Assert.IsFalse(First.LastPackets.Any(p => p is FinitPacket or BlinitPacket or PostPacket));
            Assert.IsEmpty(First.Character.ListedMailIds);
        }

        private void TheirFriendLeavesAfterTheFirstPlayerIsTold()
        {
            const long friendId = 999;
            World.FriendHub.Setup(h => h.GetFriendsAsync(It.IsAny<long>()))
                .ReturnsAsync([new CharacterRelationStatus { CharacterId = friendId, CharacterName = "Friend" }]);
            World.PubSubHub.SetupSequence(h => h.GetOnlineCharacterIdsAsync())
                .ReturnsAsync(new HashSet<long> { friendId })
                .ReturnsAsync(new HashSet<long>());
        }

        private void TheOtherShouldSeeTheFriendOffline()
        {
            var shown = new[] { First, Second }.Select(s => s.LastPackets.OfType<FinitPacket>().Single().SubPackets?.Single()?.IsOnline).ToList();
            CollectionAssert.AreEquivalent(new bool?[] { true, false }, shown);
        }

        private void ReadingTheFamilyOf_FailsWith_(ClientSession session, Exception failure)
        {
            var id = session.Character.CharacterId;
            Families.Setup(f => f.GetFamilyAsync(id)).ThrowsAsync(failure);
        }

        private void TheMasterDoesNotAnswer() =>
            World.FriendHub.Setup(h => h.GetFriendsAsync(It.IsAny<long>())).ThrowsAsync(new MasterUnavailableException("GetFriendsRequest"));

        private void _HasANewNote(ClientSession session)
        {
            var id = session.Character.CharacterId;
            Mail.Setup(m => m.GetMails(-1, id, false)).ReturnsAsync(new List<MailData>
            {
                new() { MailId = 0, MailDto = new MailDto { MailId = 9, ReceiverId = id, Title = "Hello" } }
            });
        }

        private void _HoldsAFamily_AndIsStoredInOne_(ClientSession session, bool held, bool stored)
        {
            var id = session.Character.CharacterId;
            session.Character.Family = held ? new Family { FamilyId = FamilyId } : null;
            Families.Setup(f => f.GetFamilyAsync(id)).ReturnsAsync(stored ? new Family { FamilyId = FamilyId } : null);
        }

        private void _WasPromotedMeanwhile(ClientSession session)
        {
            var id = session.Character.CharacterId;
            session.Character.Family = FamilyWhere_Is_(id, FamilyAuthority.Member);
            Families.Setup(f => f.GetFamilyAsync(id)).ReturnsAsync(FamilyWhere_Is_(id, FamilyAuthority.Manager));
        }

        private static Family FamilyWhere_Is_(long characterId, FamilyAuthority authority) => new()
        {
            FamilyId = FamilyId,
            Members = [new FamilyCharacterDto { CharacterId = characterId, Authority = authority }]
        };

        private Task _IsBanned(ClientSession session) => World.Create<IPenaltyService>().GiveAsync(session.Account.AccountId,
            PenaltyType.Banned, GameObject.Services.PenaltyService.PenaltyService.Forever, "Cheating", "Gm");

        private Task ThePlayersCatchUp() => Service.CatchUpAsync();

        private Task TheCatchUpIsInterrupted() => Assert.ThrowsExactlyAsync<CatchUpInterruptedException>(ThePlayersCatchUp);

        private void _ShouldSeeTheirLists(ClientSession session)
        {
            Assert.AreEqual(1, session.LastPackets.OfType<FinitPacket>().Count());
            Assert.AreEqual(1, session.LastPackets.OfType<BlinitPacket>().Count());
        }

        private void _ShouldSeeNothing(ClientSession session) => Assert.IsEmpty(session.LastPackets);

        private void TheNoteShouldBeListedOnce()
        {
            Assert.AreEqual("Hello", First.LastPackets.OfType<PostPacket>().Single().Title);
            Assert.AreEqual(Game18NConstString.NewNoteArrived, First.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        private void TheFamilyNewsShouldNameTheMember_(bool named)
        {
            var id = First.Character.CharacterId;
            FamilyNews.Verify(n => n.TellAsync(First, It.Is<FamilyChangedData>(d => d.FamilyId == FamilyId && d.CharacterIds.Contains(id) == named),
                It.IsAny<Lazy<Task<IReadOnlySet<long>>>>()), Times.Once);
        }

        private void TheHistoryShouldBeOfferedAgain_(bool offered) =>
            Assert.AreEqual(offered ? 1 : 0, First.LastPackets.OfType<FhisStcPacket>().Count());

        private void _ShouldBeSentOff_(Mock<IChannel> channel, bool sentOff) =>
            channel.Verify(c => c.DisconnectAsync(), Times.Exactly(sentOff ? 1 : 0));

        private static Mock<IChannel> ChannelOf(ClientSession session)
        {
            var channel = new Mock<IChannel>();
            channel.Setup(c => c.Id).Returns(Guid.NewGuid().ToString());
            session.RegisterChannel(channel.Object);
            return channel;
        }
    }
}
