//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Dto;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.RemoteCharacterService
{
    [TestClass]
    public class RemoteCharacterServiceTests
    {
        private TestWorld World;
        private const string TargetName = "TargetPlayer";
        private const string TargetAccount = "target-account";
        private const long TargetId = 12345;

        private GameObject.Services.RemoteCharacterService.RemoteCharacterService Service;
        private ClientSession Session;
        private Mock<IPubSubHub> PubSubHub;
        private Mock<IMailHub> MailHub;
        private bool Found;
        private MailRequest SentMail;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            PubSubHub = World.Freeze<Mock<IPubSubHub>>();
            MailHub = World.Freeze<Mock<IMailHub>>();
            PubSubHub.Setup(x => x.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>());
            MailHub.Setup(x => x.SendMailAsync(It.IsAny<MailRequest>()))
                .Callback<MailRequest>(request => SentMail = request)
                .ReturnsAsync(true);
            Service = World.Create<GameObject.Services.RemoteCharacterService.RemoteCharacterService>();
        }

        [TestMethod]
        public async Task AStatUpdateIsSentToAConnectedCharacter()
        {
            await new Spec("A stat update for a connected character is published with its name, action and value")
                .Given(TheTargetIsConnected)
                .WhenAsync(UpdatingTheTargetsLevelTo_, 99L)
                .Then(TheCharacterShouldBeFound_, true)
                .And(AStatUpdateShouldBePublishedWithLevel_, 99L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AStatUpdateForAnUnknownCharacterIsNotSent()
        {
            await new Spec("A stat update for a character nobody is connected as is not published")
                .WhenAsync(UpdatingTheTargetsLevelTo_, 99L)
                .Then(TheCharacterShouldBeFound_, false)
                .And(NothingShouldBePublished)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KickingAConnectedCharacterDisconnectsThem()
        {
            await new Spec("Kicking a connected character asks their world server to disconnect them")
                .Given(TheTargetIsConnected)
                .WhenAsync(KickingTheTarget)
                .Then(TheCharacterShouldBeFound_, true)
                .And(TheTargetShouldBeDisconnected_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KickingAnUnknownCharacterDoesNothing()
        {
            await new Spec("Kicking a character nobody is connected as disconnects nobody")
                .WhenAsync(KickingTheTarget)
                .Then(TheCharacterShouldBeFound_, false)
                .And(TheTargetShouldBeDisconnected_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheGiftMailCarriesTheItemAndTheSender()
        {
            await new Spec("A gift to a character who is not connected is mailed with the item and the sender")
                .GivenAsync(TheTargetExists)
                .WhenAsync(GiftingTheTarget)
                .Then(TheCharacterShouldBeFound_, true)
                .And(TheMailShouldCarryTheItemAndTheSender)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGiftToAnUnknownCharacterIsNotMailed()
        {
            await new Spec("A gift to a character that does not exist is not mailed")
                .WhenAsync(GiftingTheTarget)
                .Then(TheCharacterShouldBeFound_, false)
                .And(NoMailShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KickingAnAccountWithoutACharacterDoesNothing()
        {
            await new Spec("Kicking an account that has no character in the world disconnects nobody")
                .Given(TheTargetAccountIsConnectedWithoutACharacter)
                .WhenAsync(KickingTheTarget)
                .Then(TheCharacterShouldBeFound_, false)
                .And(TheTargetShouldBeDisconnected_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KickingAnAccountLeavesANamesakeOnAnotherServer()
        {
            await new Spec("Kicking an account does not disconnect another account's character of the same name")
                .Given(OnlyANamesakeOfAnotherAccountIsConnected)
                .WhenAsync(KickingTheTarget)
                .Then(TheCharacterShouldBeFound_, false)
                .And(TheTargetShouldBeDisconnected_, 0)
                .ExecuteAsync();
        }

        private void TheTargetAccountIsConnectedWithoutACharacter() =>
            PubSubHub.Setup(x => x.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber> { new() { Name = TargetAccount } });

        private void OnlyANamesakeOfAnotherAccountIsConnected() =>
            PubSubHub.Setup(x => x.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>
            {
                new() { Name = "other-account", ConnectedCharacter = new Character { Id = TargetId, Name = TargetName } }
            });

        private Task TheTargetExists() => World.CharacterDao.TryInsertOrUpdateAsync(new CharacterDto
        {
            CharacterId = TargetId,
            Name = TargetName,
            ServerId = Session.Character.ServerId,
            State = CharacterState.Active,
        }).OrThrowAsync();

        private void TheTargetIsConnected() =>
            PubSubHub.Setup(x => x.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>
            {
                new() { Name = TargetAccount, ConnectedCharacter = new Character { Id = TargetId, Name = TargetName } }
            });

        private async Task UpdatingTheTargetsLevelTo_(long level) =>
            Found = await Service.UpdateStatAsync(TargetName, UpdateStatActionType.UpdateLevel, level);

        private async Task KickingTheTarget() => Found = await Service.KickAccountAsync(TargetAccount);

        private async Task GiftingTheTarget() =>
            Found = await Service.SendGiftAsync(Session.Character, TargetName, 1, 1, 5, 7);

        private void TheCharacterShouldBeFound_(bool found) => Assert.AreEqual(found, Found);

        private void AStatUpdateShouldBePublishedWithLevel_(long level) =>
            PubSubHub.Verify(x => x.SendMessageAsync(It.Is<StatData>(d =>
                d.ActionType == UpdateStatActionType.UpdateLevel && d.Character.NotNull().Name == TargetName && d.Data == level)),
                Times.Once);

        private void NothingShouldBePublished() =>
            PubSubHub.Verify(x => x.SendMessageAsync(It.IsAny<StatData>()), Times.Never);

        private void TheTargetShouldBeDisconnected_(int times) =>
            PubSubHub.Verify(x => x.SendMessageAsync(It.Is<DisconnectData>(d => d.CharacterId == TargetId)), Times.Exactly(times));

        private void TheMailShouldCarryTheItemAndTheSender()
        {
            Assert.AreEqual((short?)1, SentMail.VNum);
            Assert.AreEqual((short?)1, SentMail.Amount);
            Assert.AreEqual((sbyte?)5, SentMail.Rare);
            Assert.AreEqual((byte?)7, SentMail.Upgrade);
            Assert.AreEqual(TargetId, SentMail.Mail.ReceiverId);
            Assert.AreEqual(Session.Character.VisualId, SentMail.Mail.SenderId);
            Assert.AreEqual(Session.Character.Name, SentMail.Mail.Title);
            Assert.IsNull(SentMail.Mail.ItemInstanceId);
        }

        private void NoMailShouldBeSent() => Assert.IsNull(SentMail);
    }
}
