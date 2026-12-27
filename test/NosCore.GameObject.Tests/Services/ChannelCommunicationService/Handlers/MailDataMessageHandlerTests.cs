//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ChannelCommunicationService.Handlers;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ChannelCommunicationService.Handlers
{
    [TestClass]
    public class MailDataMessageHandlerTests
    {
        private TestWorld World;
        private MailDataMessageChannelCommunicationMessageHandler Handler;
        private ClientSession Session;
        private Mock<ISessionRegistry> SessionRegistry;
        private Mock<IMailHub> MailHub;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            SessionRegistry = World.Freeze<Mock<ISessionRegistry>>();
            MailHub = World.Freeze<Mock<IMailHub>>();
            MailHub.Setup(m => m.GetMails(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>())).ReturnsAsync([]);
            Handler = World.Create<MailDataMessageChannelCommunicationMessageHandler>();
        }

        [TestMethod]
        public async Task HandleShouldSendMailWhenCharacterFound()
        {
            await new Spec("Handle should send mail when character found")
                .Given(CharacterIsRegistered)
                .WhenAsync(HandlingMailData)
                .Then(ShouldSendMailPacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMailForAPlayerStillLoadingInIsListedOnceTheyAreIn()
        {
            await new Spec("A mail for a player who is still loading in is listed and announced once their map is on screen")
                .GivenAsync(ThePlayerIsStillLoadingIn)
                .And(CharacterIsRegistered)
                .WhenAsync(HandlingMailDataWithItem)
                .Then(ShouldNotSendAnyPacket)
                .AndAsync(ThePlayersMapIsOnScreen)
                .And(TheParcelShouldBeListedAndAnnouncedOnce)
                .ExecuteAsync();
        }

        private async Task ThePlayerIsStillLoadingIn() => Session = await World.CreateSessionAsync(isLoadingIn: true);

        private Task ThePlayersMapIsOnScreen()
        {
            Session.Life.TryFire(SessionTrigger.StartGame);
            Session.Life.TryFire(SessionTrigger.ShowMap);
            return Session.ArriveAsync();
        }

        [TestMethod]
        public async Task HandleShouldDoNothingWhenCharacterNotFound()
        {
            await new Spec("Handle should do nothing when character not found")
                .Given(CharacterIsNotRegistered)
                .WhenAsync(HandlingMailData)
                .Then(ShouldNotSendAnyPacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HandleWithItemShouldAnnounceTheParcel()
        {
            await new Spec("Handle with item should announce the parcel")
                .Given(CharacterIsRegistered)
                .WhenAsync(HandlingMailDataWithItem)
                .Then(ShouldSendSayPacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelToldTwiceIsListedOnce()
        {
            await new Spec("A parcel the master tells of twice is listed and announced once")
                .Given(CharacterIsRegistered)
                .WhenAsync(HandlingMailDataWithItem)
                .AndAsync(HandlingMailDataWithItem)
                .Then(TheParcelShouldBeListedAndAnnouncedOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SenderCopyShouldNotAnnounceTheParcelAgain()
        {
            await new Spec("Sender copy should not announce the parcel again")
                .Given(CharacterIsRegistered)
                .WhenAsync(HandlingSenderCopyWithItem)
                .Then(ShouldNotSendSayPacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewParcelInANearlyFullBoxWarnsWithThePlacesLeft()
        {
            await new Spec("A parcel that leaves fewer than ten places in the box is followed by the full-box line with the places left")
                .Given(CharacterIsRegistered)
                .And(TheParcelBoxHolds_ParcelsWithTheNewOne, 11)
                .WhenAsync(HandlingMailDataWithItem)
                .Then(TheFullBoxLineShouldFollowTheAnnouncementWith_PlacesLeft, 9L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewParcelThatFillsTheBoxWarnsWithNoPlaceLeft()
        {
            await new Spec("The parcel that fills the box is followed by the full-box line with no place left")
                .Given(CharacterIsRegistered)
                .And(TheParcelBoxHolds_ParcelsWithTheNewOne, 20)
                .WhenAsync(HandlingMailDataWithItem)
                .Then(TheFullBoxLineShouldFollowTheAnnouncementWith_PlacesLeft, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewParcelWithTenPlacesLeftIsNotWarned()
        {
            await new Spec("A parcel that leaves ten places in the box is not followed by the full-box line")
                .Given(CharacterIsRegistered)
                .And(TheParcelBoxHolds_ParcelsWithTheNewOne, 10)
                .WhenAsync(HandlingMailDataWithItem)
                .Then(NoFullBoxLineShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANoteIsNeverFollowedByTheFullBoxLine()
        {
            await new Spec("A note never brings the full-box line, however full the parcel box is")
                .Given(CharacterIsRegistered)
                .And(TheParcelBoxHolds_ParcelsWithTheNewOne, 20)
                .WhenAsync(HandlingMailData)
                .Then(NoFullBoxLineShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MailForANamesakeOnAnotherServerIsNotShown()
        {
            await new Spec("Two servers can hold a character of the same name, and only the one the mail is for gets it")
                .Given(CharacterIsRegistered)
                .WhenAsync(HandlingMailDataForANamesake)
                .Then(ShouldNotSendAnyPacket)
                .ExecuteAsync();
        }

        private Task HandlingMailDataForANamesake() => Handler.Handle(new MailData
        {
            ReceiverName = Session.Character.Name,
            MailId = 1,
            MailDto = new MailDto { Title = "Test Mail", ReceiverId = Session.Character.CharacterId + 1 },
            SenderName = "Sender"
        });

        private void TheParcelBoxHolds_ParcelsWithTheNewOne(int parcels)
        {
            Assert.AreEqual(20, World.WorldConfiguration.Value.ParcelBoxSize);
            var characterId = Session.Character.CharacterId;
            MailHub.Setup(m => m.GetMails(-1, characterId, false)).ReturnsAsync(
                Enumerable.Range(0, parcels).Select(_ => new MailData { ItemInstance = new ItemInstanceDto() })
                    .Append(new MailData())
                    .Append(new MailData { ItemInstance = new ItemInstanceDto(), MailDto = new MailDto { IsSenderCopy = true } })
                    .ToList());
        }

        private void TheFullBoxLineShouldFollowTheAnnouncementWith_PlacesLeft(long left)
        {
            var sent = Session.LastPackets.ToList();
            PacketAssert.AreEqual(I18NPackets.Infoi(Game18NConstString.ParcelIsFull, 4, left), sent.OfType<InfoiPacket>().Single());
            Assert.IsTrue(sent.FindIndex(p => p is SayiPacket) < sent.FindIndex(p => p is InfoiPacket));
        }

        private void TheParcelShouldBeListedAndAnnouncedOnce()
        {
            Assert.AreEqual(1, Session.LastPackets.OfType<ParcelPacket>().Count());
            Assert.AreEqual(1, Session.LastPackets.OfType<SayiPacket>().Count());
        }

        private void NoFullBoxLineShouldBeSent() =>
            Assert.IsFalse(Session.LastPackets.OfType<InfoiPacket>().Any());

        private void CharacterIsRegistered()
        {
            SessionRegistry.Setup(x => x.GetSession(It.IsAny<System.Func<ClientSession, bool>>()))
                .Returns((System.Func<ClientSession, bool> isWanted) => isWanted(Session) ? Session : null);
            Session.LastPackets.Clear();
        }

        private void CharacterIsNotRegistered()
        {
            SessionRegistry.Setup(x => x.GetSession(It.IsAny<System.Func<ClientSession, bool>>()))
                .Returns((ClientSession?)null);
            Session.LastPackets.Clear();
        }

        private async Task HandlingMailData()
        {
            await Handler.Handle(new MailData
            {
                ReceiverName = Session.Character.Name,
                MailId = 1,
                MailDto = new MailDto { Title = "Test Mail", ReceiverId = Session.Character.CharacterId },
                SenderName = "Sender"
            });
        }

        private async Task HandlingMailDataWithItem()
        {
            await Handler.Handle(new MailData
            {
                ReceiverName = Session.Character.Name,
                MailId = 1,
                MailDto = new MailDto { Title = "Test Mail with Item", ReceiverId = Session.Character.CharacterId },
                SenderName = "Sender",
                ItemInstance = new ItemInstanceDto
                {
                    Amount = 5,
                    ItemVNum = 1012
                }
            });
        }

        private async Task HandlingSenderCopyWithItem()
        {
            await Handler.Handle(new MailData
            {
                ReceiverName = Session.Character.Name,
                MailId = 1,
                MailDto = new MailDto { Title = "Test Mail with Item", IsSenderCopy = true, SenderId = Session.Character.CharacterId },
                SenderName = "Sender",
                ItemInstance = new ItemInstanceDto
                {
                    Amount = 5,
                    ItemVNum = 1012
                }
            });
        }

        private void ShouldNotSendSayPacket()
        {
            Assert.IsFalse(Session.LastPackets.OfType<SayiPacket>().Any());
        }

        private void ShouldSendMailPacket()
        {
            Assert.IsTrue(Session.LastPackets.Count > 0);
        }

        private void ShouldNotSendAnyPacket()
        {
            Assert.AreEqual(0, Session.LastPackets.Count);
        }

        private void ShouldSendSayPacket()
        {
            var sent = Session.LastPackets.ToList();
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = Session.Character.CharacterId,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.NewParcelArrived2,
            }, sent.OfType<SayiPacket>().Single());
            Assert.IsTrue(sent.FindIndex(p => p is ParcelPacket) < sent.FindIndex(p => p is SayiPacket));
        }
    }
}
