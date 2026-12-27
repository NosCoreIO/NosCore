//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.RemoteCharacterService;
using NosCore.PacketHandlers.Command;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class KickPacketHandlerTests
    {
        private TestWorld World;
        private KickPacketHandler Handler;
        private ClientSession Session;
        private ClientSession Target;
        private string TargetName = string.Empty;
        private Mock<IRemoteCharacterService> RemoteCharacters;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IPenaltyService, PenaltyService>();
            Session = await World.CreateSessionAsync();
            Session.Account.Authority = AuthorityType.Moderator;
            Target = await World.CreateSessionAsync();
            TargetName = Target.Character.Name;
            RemoteCharacters = World.Freeze<Mock<IRemoteCharacterService>>();
            RemoteCharacters.Setup(x => x.KickAccountAsync(Target.Account.Name)).ReturnsAsync(true);
            Handler = World.Create<KickPacketHandler>();
        }

        [TestMethod]
        public async Task KickingUnknownPlayerShouldShowErrorMessage()
        {
            await new Spec("Kicking unknown player should show error message")
                .WhenAsync(Kicking_, "UnknownPlayer123")
                .Then(ShouldReceiveUnknownCharacterMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KickingAnOfflinePlayerShouldShowErrorMessage()
        {
            await new Spec("Kicking an offline player should show error message")
                .Given(TheTargetIsOffline)
                .WhenAsync(KickingTheTarget)
                .Then(ShouldBeToldThePlayerIsNotLoggedIn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KickingOnlinePlayerShouldKickThem()
        {
            await new Spec("Kicking online player should kick them and tell the moderator")
                .WhenAsync(KickingTheTarget)
                .Then(TargetShouldBeKicked)
                .And(TheModeratorShouldBeToldItIsDone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task KickingAnAccountOfTheSameRankIsRefused()
        {
            await new Spec("Kicking an account of the same rank is refused")
                .GivenAsync(TheTargetIsAModeratorAsync)
                .WhenAsync(KickingTheTarget)
                .Then(TargetShouldNotBeKicked)
                .And(TheModeratorShouldBeToldOff)
                .ExecuteAsync();
        }

        private void TheTargetIsOffline() =>
            RemoteCharacters.Setup(x => x.KickAccountAsync(Target.Account.Name)).ReturnsAsync(false);

        private async Task TheTargetIsAModeratorAsync()
        {
            Target.Account.Authority = AuthorityType.Moderator;
            await World.AccountDao.TryInsertOrUpdateAsync(Target.Account).OrThrowAsync();
        }

        private Task Kicking_(string name) => Handler.ExecuteAsync(new KickPacket { Name = name }, Session);

        private Task KickingTheTarget() => Kicking_(TargetName);

        private void ShouldReceiveUnknownCharacterMessage() =>
            Assert.AreEqual(Game18NConstString.UnknownCharacter, Session.LastPackets.OfType<InfoiPacket>().Single().Message);

        private void TargetShouldBeKicked() => RemoteCharacters.Verify(x => x.KickAccountAsync(Target.Account.Name), Times.Once);

        private void TargetShouldNotBeKicked() => RemoteCharacters.Verify(x => x.KickAccountAsync(It.IsAny<string>()), Times.Never);

        private void TheModeratorShouldBeToldOff() =>
            Assert.AreEqual(SayColorType.Red, Session.LastPackets.OfType<SayPacket>().Single().Type);

        private void TheModeratorShouldBeToldItIsDone() =>
            Assert.AreEqual(SayColorType.Green, Session.LastPackets.OfType<SayPacket>().Single().Type);

        private void ShouldBeToldThePlayerIsNotLoggedIn() =>
            Assert.AreEqual(Game18NConstString.PlayerIsNotLoggedIn, Session.LastPackets.OfType<InfoiPacket>().Single().Message);
    }
}
