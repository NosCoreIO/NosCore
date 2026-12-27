//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.Packets.Enumerations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Services.MailService;
using NodaTime;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.PacketHandlers.Parcel;
using NosCore.Packets.ClientPackets.Parcel;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Data.WebApi;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Shared.Enumerations;
using Json.Patch;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Parcel
{
    [TestClass]
    public class PstClientPacketHandlerTests
    {
        private TestWorld World;
        private Mock<IMailHub> MailHub;
        private PstClientPacketHandler Handler;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            MailHub = World.Freeze<Mock<IMailHub>>();
            MailHub.Setup(s => s.GetMails(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>()))
                .ReturnsAsync(new List<MailData>());
            MailHub.Setup(s => s.SendMailAsync(It.IsAny<MailRequest>())).ReturnsAsync(true);
            World.UseReal<INoteService, NoteService>();
            Handler = World.Create<PstClientPacketHandler>();
        }

        [TestMethod]
        public async Task DeletingANoteRemovesIt()
        {
            await new Spec("Deleting a note removes it")
                .Given(ANoteExists)
                .WhenAsync(DeletingNote_, (short)1)
                .Then(TheNoteShouldBeDeleted)
                .And(TheDeletionShouldBeConfirmed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeletingANoteWithAnIdBelowZeroIsIgnored()
        {
            await new Spec("Deleting a note with an id below zero is ignored")
                .Given(ANoteExists)
                .WhenAsync(DeletingNote_, (short)-1)
                .Then(NoNoteShouldBeDeleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANoteThatCouldNotBeDeletedIsNotConfirmed()
        {
            await new Spec("A note that could not be deleted is not confirmed")
                .Given(ANoteExists)
                .And(TheNoteWasAlreadyDeleted)
                .WhenAsync(DeletingNote_, (short)1)
                .Then(NoDeletionShouldBeConfirmed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReadingANoteMarksItOpenedAndShowsIt()
        {
            await new Spec("Reading a note marks it opened and shows it")
                .Given(ANoteExists)
                .WhenAsync(Reading_Note_, MailBoxType.Received, (short)1)
                .Then(TheNoteIsMarkedOpened)
                .And(TheNoteIsShownIn_, MailBoxType.Received)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReadingASentNoteLooksInTheSendersCopies()
        {
            await new Spec("Reading a sent note looks it up among the sender's copies")
                .Given(ASentNoteExists)
                .WhenAsync(Reading_Note_, MailBoxType.Sent, (short)1)
                .Then(TheNoteIsShownIn_, MailBoxType.Sent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReadingAMissingNoteDoesNothing()
        {
            await new Spec("Reading a note that does not exist does nothing")
                .Given(ANoteExists)
                .WhenAsync(Reading_Note_, MailBoxType.Received, (short)2)
                .Then(NoNoteIsMarkedOpened)
                .And(NothingIsShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingANoteToAPlayerSendsItAndConfirms()
        {
            await new Spec("Sending a note to a player sends it and confirms")
                .GivenAsync(AnotherPlayerExistsAsync)
                .WhenAsync(SendingANoteTo_With_, "receiver", "hello")
                .Then(TheNoteIsSentToTheOtherPlayer)
                .And(TheSenderIsTold_In_, Game18NConstString.NoteSent, SayColorType.Red)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANoteReachesTheFriendWhoseNameTheClientShowsWithItsOwnLetters()
        {
            await new Spec("A note reaches the friend whose name the client shows with its own letters")
                .GivenAsync(AnotherPlayerExistsAsync)
                .And(TheOtherPlayerIsAFriendNamed_, "Łukasz")
                .WhenAsync(SendingANoteTo_With_, "Lukasz", "hello")
                .Then(TheNoteIsSentToTheOtherPlayer)
                .And(TheSenderIsTold_In_, Game18NConstString.NoteSent, SayColorType.Red)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANoteThatCouldNotBeStoredIsNotConfirmed()
        {
            await new Spec("A note that could not be stored is not confirmed")
                .GivenAsync(AnotherPlayerExistsAsync)
                .And(NotesCannotBeStored)
                .WhenAsync(SendingANoteTo_With_, "receiver", "hello")
                .Then(OnlyThatItIsUnavailableIsTold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingANoteToAnUnknownNameIsRefused()
        {
            await new Spec("Sending a note to a name nobody has is refused")
                .GivenAsync(AnotherPlayerExistsAsync)
                .WhenAsync(SendingANoteTo_With_, "nobody", "hello")
                .Then(NoNoteIsSent)
                .And(TheSenderIsTold_In_, Game18NConstString.CanNotFindPlayer, SayColorType.Yellow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingANoteToADeletedCharactersNameIsRefused()
        {
            await new Spec("Sending a note to a name only a deleted character holds is refused")
                .GivenAsync(AnotherPlayerExistsAsync)
                .AndAsync(TheOtherPlayerIsDeletedAsync)
                .WhenAsync(SendingANoteTo_With_, "receiver", "hello")
                .Then(NoNoteIsSent)
                .And(TheSenderIsTold_In_, Game18NConstString.CanNotFindPlayer, SayColorType.Yellow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SendingAnEmptyNoteIsIgnored()
        {
            await new Spec("Sending a note without text is ignored")
                .GivenAsync(AnotherPlayerExistsAsync)
                .WhenAsync(SendingANoteTo_With_, "receiver", "")
                .Then(NoNoteIsSent)
                .And(NothingIsShown)
                .ExecuteAsync();
        }

        private ClientSession Receiver;

        private async Task AnotherPlayerExistsAsync()
        {
            Receiver = await World.CreateSessionAsync();
            var dto = CharacterMapping.Save(Receiver.Character);
            dto.Name = "receiver";
            dto.ServerId = (byte)Session.Character.ServerId;
            await World.CharacterDao.TryInsertOrUpdateAsync(dto).OrThrowAsync();
        }

        private void TheOtherPlayerIsAFriendNamed_(string name) =>
            World.FriendHub.Setup(s => s.GetFriendsAsync(It.IsAny<long>())).ReturnsAsync(
                [new NosCore.Data.WebApi.CharacterRelationStatus { CharacterId = Receiver.Character.CharacterId, CharacterName = name }]);

        private async Task TheOtherPlayerIsDeletedAsync()
        {
            var dto = CharacterMapping.Save(Receiver.Character);
            dto.Name = "receiver";
            dto.ServerId = (byte)Session.Character.ServerId;
            dto.State = CharacterState.Inactive;
            await World.CharacterDao.TryInsertOrUpdateAsync(dto).OrThrowAsync();
        }

        private void ASentNoteExists()
        {
            var characterId = Session.Character.VisualId;
            var note = new MailData { MailId = 1, MailDto = new MailDto { MailId = 1, SenderId = characterId, IsSenderCopy = true } };
            MailHub.Setup(s => s.GetMails(It.IsAny<long>(), characterId, true))
                .ReturnsAsync(new List<MailData> { note });
        }

        private Task Reading_Note_(MailBoxType box, short id) =>
            Handler.ExecuteAsync(new PstClientPacket { ActionType = PostActionType.Read, Type = box, Id = id }, Session);

        private Task SendingANoteTo_With_(string name, string text) =>
            Handler.ExecuteAsync(new PstClientPacket
            {
                ActionType = PostActionType.Send,
                Type = MailBoxType.Received,
                ReceiverName = name,
                Title = "title",
                Text = text,
            }, Session);

        private void TheNoteIsMarkedOpened() =>
            MailHub.Verify(s => s.ViewMailAsync(1, It.IsAny<JsonPatch>()), Times.Once);

        private void NoNoteIsMarkedOpened() =>
            MailHub.Verify(s => s.ViewMailAsync(It.IsAny<long>(), It.IsAny<JsonPatch>()), Times.Never);

        private void TheNoteIsShownIn_(MailBoxType box)
        {
            var post = Session.LastPackets.OfType<PostPacket>().Single();
            Assert.AreEqual(PostPacketType.Opened, post.Type);
            Assert.AreEqual(box, post.PostType);
            Assert.AreEqual(1, post.Id);
        }

        private void NothingIsShown() => Assert.AreEqual(0, Session.LastPackets.Count);

        private void TheNoteIsSentToTheOtherPlayer()
        {
            var receiverId = Receiver.Character.CharacterId;
            var senderId = Session.Character.VisualId;
            MailHub.Verify(s => s.SendMailAsync(It.Is<MailRequest>(r =>
                r.Mail.ReceiverId == receiverId
                && r.Mail.SenderId == senderId
                && r.Mail.Title == "title"
                && r.Mail.Message == "hello"
                && r.VNum == null)), Times.Once);
        }

        private void NotesCannotBeStored() =>
            MailHub.Setup(s => s.SendMailAsync(It.IsAny<MailRequest>())).ReturnsAsync(false);

        private void OnlyThatItIsUnavailableIsTold() =>
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SorryThisIsCurrentlyUnavailable),
                Session.LastPackets.Single());

        private void NoNoteIsSent() =>
            MailHub.Verify(s => s.SendMailAsync(It.IsAny<MailRequest>()), Times.Never);

        private void TheSenderIsTold_In_(Game18NConstString message, SayColorType color) =>
            PacketAssert.AreEqual(Session.Character.GenerateSayi(color, message),
                Session.LastPackets.OfType<SayiPacket>().Single());

        private void ANoteExists()
        {
            var characterId = Session.Character.VisualId;
            var note = new MailData { MailId = 1, MailDto = new MailDto { MailId = 1, ReceiverId = characterId } };
            MailHub.Setup(s => s.GetMails(It.IsAny<long>(), characterId, false))
                .ReturnsAsync(new List<MailData> { note });
            MailHub.Setup(s => s.DeleteMailAsync(1, characterId, false)).ReturnsAsync(true);
        }

        private void TheNoteWasAlreadyDeleted()
        {
            MailHub.Setup(s => s.DeleteMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>())).ReturnsAsync(false);
        }

        private async Task DeletingNote_(short id)
        {
            await Handler.ExecuteAsync(new PstClientPacket { ActionType = PostActionType.Delete, Type = MailBoxType.Received, Id = id }, Session);
        }

        private void TheNoteShouldBeDeleted()
        {
            var characterId = Session.Character.VisualId;
            MailHub.Verify(s => s.DeleteMailAsync(1, characterId, false), Times.Once);
        }

        private void NoNoteShouldBeDeleted()
        {
            MailHub.Verify(s => s.DeleteMailAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<bool>()), Times.Never);
        }

        private void TheDeletionShouldBeConfirmed()
        {
            Assert.IsTrue(Session.LastPackets.OfType<SayiPacket>().Any());
        }

        private void NoDeletionShouldBeConfirmed()
        {
            Assert.IsFalse(Session.LastPackets.OfType<SayiPacket>().Any());
        }
    }
}
