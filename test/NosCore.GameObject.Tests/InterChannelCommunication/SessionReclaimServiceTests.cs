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
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Tests.Shared;
using SpecLight;
using Wolverine;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class SessionReclaimServiceTests
    {
        private TestWorld World;
        private SessionReclaimService Service;
        private ClientSession Session;
        private readonly List<Subscriber> Published = new();
        private bool Granted = true;
        private bool Closed;
        private Mock<IMessageBus> Bus;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.PubSubHub.Setup(h => h.SubscribeAsync(It.IsAny<Subscriber>()))
                .Callback<Subscriber, string?>((player, _) => Published.Add(player))
                .ReturnsAsync(() => Granted);
            World.PubSubHub.Setup(h => h.ReclaimAsync(It.IsAny<Subscriber>(), It.IsAny<string?>()))
                .Callback<Subscriber, string?>((player, _) => Published.Add(player))
                .ReturnsAsync(() => Granted);
            Session = await World.CreateSessionAsync();
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = Session.ConnectedChannel.Id,
                SessionId = Session.SessionId,
                Sender = Session,
                AccountName = Session.Account.Name,
                Disconnect = () =>
                {
                    Closed = true;
                    return Task.CompletedTask;
                },
            });
            Bus = World.Freeze<Mock<IMessageBus>>();
            Service = World.Create<SessionReclaimService>();
        }

        [TestMethod]
        public async Task ASessionInTheGameClaimsItsAccountAndCharacterAgain()
        {
            await new Spec("A session in the game claims its account and character again")
                .GivenAsync(TheSessionHasClaimedItsAccount)
                .WhenAsync(TheSessionsAreReclaimed)
                .Then(TheClaimShouldNameTheSessionAndItsCharacter)
                .And(TheSessionShouldStayConnected)
                .And(EverySessionShouldBeSavedToFindOutWhoPlayedElsewhere)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionWhoseCharacterIsStillBeingReadNamesItToo()
        {
            await new Spec("A session whose character is still being read names it too")
                .GivenAsync(TheSessionHasClaimedItsAccount)
                .And(ItsCharacterIsStillBeingRead)
                .WhenAsync(TheSessionsAreReclaimed)
                .Then(TheClaimShouldNameTheChosenCharacter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionThatNeverClaimedItsAccountClaimsNothing()
        {
            await new Spec("A session that never claimed its account claims nothing")
                .WhenAsync(TheSessionsAreReclaimed)
                .Then(NothingShouldBeClaimed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionWhoseAccountWasTakenMeanwhileIsClosed()
        {
            await new Spec("A session whose account was taken meanwhile is closed")
                .GivenAsync(TheSessionHasClaimedItsAccount)
                .And(TheMasterGaveTheAccountToAnotherSession)
                .WhenAsync(TheSessionsAreReclaimed)
                .Then(TheSessionShouldBeClosed)
                .ExecuteAsync();
        }

        private async Task TheSessionHasClaimedItsAccount()
        {
            Assert.IsTrue(await Session.Auth.ClaimAsync(Session.SessionId, Session.Account));
            Published.Clear();
        }

        private void TheMasterGaveTheAccountToAnotherSession() => Granted = false;

        private Task TheSessionsAreReclaimed() => Service.ReclaimAsync();

        private void TheClaimShouldNameTheSessionAndItsCharacter()
        {
            var claim = Published.Single();
            Assert.AreEqual(Session.SessionId, claim.Id);
            Assert.AreEqual(Session.Account.Name, claim.Name);
            Assert.AreEqual(Session.Character.CharacterId, claim.ConnectedCharacter?.Id);
            Assert.AreEqual(Session.Character.Name, claim.ConnectedCharacter?.Name);
        }

        private void ItsCharacterIsStillBeingRead()
        {
            Session.ClearPlayerEntity();
            Session.ChosenCharacter = new Data.WebApi.Character { Id = 7, Name = "Chosen" };
        }

        private void TheClaimShouldNameTheChosenCharacter() => Assert.AreEqual("Chosen", Published.Single().ConnectedCharacter?.Name);

        private void NothingShouldBeClaimed() => Assert.AreEqual(0, Published.Count);

        private void TheSessionShouldStayConnected() => Assert.IsFalse(Closed);

        private void EverySessionShouldBeSavedToFindOutWhoPlayedElsewhere() =>
            Bus.Verify(b => b.PublishAsync(It.IsAny<SaveAllSessionsMessage>(), It.IsAny<DeliveryOptions>()), Times.Once);

        private void TheSessionShouldBeClosed() => Assert.IsTrue(Closed);
    }
}
