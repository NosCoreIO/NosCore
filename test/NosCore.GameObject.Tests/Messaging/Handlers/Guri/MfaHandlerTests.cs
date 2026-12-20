//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Networking;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.UI;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using TwoFactorAuthNet;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Guri
{
    [TestClass]
    public class MfaHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private MfaHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _handler = World.Create<MfaHandler>();
        }

        [TestMethod]
        public async Task WrongTypeIsIgnored()
        {
            await new Spec("Guri type other than TextInput is ignored — no re-prompt, no IncorrectPassword msg")
                .Given(AccountHasMfaSecret)
                .WhenAsync(HandlingGuri_, GuriPacketType.AfterSumming, 3, 0L, "123456")
                .Then(NoIncorrectPasswordShouldBeSent)
                .And(NoMfaRePromptShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WrongArgumentIsIgnored()
        {
            await new Spec("Argument must be 3 (MFA field) — any other arg is ignored")
                .Given(AccountHasMfaSecret)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 4, 0L, "123456")
                .Then(NoIncorrectPasswordShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NonZeroVisualIdIsIgnored()
        {
            await new Spec("VisualId must be 0 (server dialog owner) — non-zero is ignored")
                .Given(AccountHasMfaSecret)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 3, 42L, "123456")
                .Then(NoIncorrectPasswordShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AlreadyValidatedSessionIsIgnored()
        {
            await new Spec("When session.Auth.MfaValidated is already true, re-entering a code is a no-op")
                .Given(AccountHasMfaSecret)
                .And(SessionIsAlreadyValidated)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 3, 0L, "wrong!")
                .Then(NoIncorrectPasswordShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AccountWithoutMfaSecretIsIgnored()
        {
            await new Spec("Accounts that never set up MFA are skipped — no re-prompt, no error")
                .Given(AccountHasNoMfaSecret)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 3, 0L, "123456")
                .Then(NoIncorrectPasswordShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task IncorrectCodeRePromptsAndSendsIncorrectPassword()
        {
            await new Spec("An incorrect code re-sends the TextInput prompt and an IncorrectPassword info message")
                .Given(AccountHasMfaSecret)
                .WhenAsync(HandlingGuri_, GuriPacketType.TextInput, 3, 0L, "000000")
                .Then(MfaRePromptShouldBeSent)
                .And(IncorrectPasswordShouldBeSent)
                .And(SessionShouldStillBeUnvalidated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SessionIsDisconnectedAfterTooManyIncorrectCodes()
        {
            await new Spec("Session is disconnected after too many incorrect codes")
                .Given(AccountHasMfaSecret)
                .And(SessionChannelIsWatched)
                .WhenAsync(HandlingIncorrectCodes_Times, MfaHandler.MaxAttempts)
                .Then(SessionShouldBeDisconnected)
                .And(SessionShouldStillBeUnvalidated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SessionStaysConnectedBelowTheAttemptLimit()
        {
            await new Spec("Session stays connected below the attempt limit")
                .Given(AccountHasMfaSecret)
                .And(SessionChannelIsWatched)
                .WhenAsync(HandlingIncorrectCodes_Times, MfaHandler.MaxAttempts - 1)
                .Then(SessionShouldNotBeDisconnected)
                .ExecuteAsync();
        }

        private Mock<IChannel> _channel;

        private void SessionChannelIsWatched()
        {
            _channel = new Mock<IChannel>();
            _channel.Setup(c => c.Id).Returns(System.Guid.NewGuid().ToString());
            _session.RegisterChannel(_channel.Object);
        }

        private async Task HandlingIncorrectCodes_Times(int times)
        {
            for (var i = 0; i < times; i++)
            {
                await HandlingGuri_(GuriPacketType.TextInput, 3, 0L, "000000");
            }
        }

        private void SessionShouldBeDisconnected() => _channel.Verify(c => c.DisconnectAsync(), Times.Once);

        private void SessionShouldNotBeDisconnected() => _channel.Verify(c => c.DisconnectAsync(), Times.Never);

        private void AccountHasMfaSecret() =>
            _session.Account.MfaSecret = new TwoFactorAuth().CreateSecret();

        private void AccountHasNoMfaSecret() =>
            _session.Account.MfaSecret = null;

        private void SessionIsAlreadyValidated() =>
            _session.Auth.MfaValidated = true;

        private async Task HandlingGuri_(GuriPacketType type, int argument, long visualId, string value)
        {
            var packet = new NosCore.Packets.ClientPackets.UI.GuriPacket
            {
                Type = type,
                Argument = argument,
                VisualId = visualId,
                Value = value,
            };
            await _handler.HandleRoutedAsync(new GuriPacketReceivedEvent(_session, packet));
        }

        private void NoIncorrectPasswordShouldBeSent() =>
            Assert.IsFalse(_session.LastPackets.OfType<InfoiPacket>()
                .Any(p => p.Message == Game18NConstString.IncorrectPassword));

        private void NoMfaRePromptShouldBeSent() =>
            Assert.IsFalse(_session.LastPackets
                .OfType<NosCore.Packets.ServerPackets.UI.GuriPacket>()
                .Any(p => p.Type == GuriPacketType.TextInput && p.Argument == 3));

        private void IncorrectPasswordShouldBeSent()
        {
            var info = _session.LastPackets.OfType<InfoiPacket>()
                .FirstOrDefault(p => p.Message == Game18NConstString.IncorrectPassword);
            Assert.IsNotNull(info);
        }

        private void MfaRePromptShouldBeSent()
        {
            var guri = _session.LastPackets.OfType<NosCore.Packets.ServerPackets.UI.GuriPacket>()
                .FirstOrDefault(p => p.Type == GuriPacketType.TextInput && p.Argument == 3);
            Assert.IsNotNull(guri);
        }

        private void SessionShouldStillBeUnvalidated() =>
            Assert.IsFalse(_session.Auth.MfaValidated);
    }
}
