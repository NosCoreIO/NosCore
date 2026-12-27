//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Shared.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.RemoteCharacterService;
using NosCore.Packets;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    // What every GM command that targets the caller or a named player shares: who it lands on.
    public abstract class SelfOrRemoteStatHandlerTests<THandler, TPacket>
        where THandler : PacketHandler<TPacket>
        where TPacket : CommandPacket, ICharacterCommandPacket
    {
        protected const string TargetPlayer = "TargetPlayer";

        protected TestWorld World;
        protected ClientSession Session;
        protected Mock<IRemoteCharacterService> RemoteCharacters;
        private THandler _handler;

        protected abstract UpdateStatActionType Action { get; }

        protected abstract long Value { get; }

        protected abstract TPacket Packet(string name);

        protected abstract void ShouldHaveChangedTheCaller();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(1);
            RemoteCharacters = World.Freeze<Mock<IRemoteCharacterService>>();
            _handler = World.UseReal<IExperienceProgressionService, ExperienceProgressionService>().Create<THandler>();
        }

        [TestMethod]
        public async Task TheCallersOwnNameChangesTheCaller()
        {
            await new Spec("The caller's own name changes the caller")
                .WhenAsync(SendingWithTheCallersName)
                .Then(NothingShouldGoToAnotherPlayer)
                .And(ShouldHaveChangedTheCaller)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEmptyNameChangesTheCaller()
        {
            await new Spec("An empty name changes the caller")
                .WhenAsync(Sending_, "")
                .Then(NothingShouldGoToAnotherPlayer)
                .And(ShouldHaveChangedTheCaller)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownNameIsRefused()
        {
            await new Spec("An unknown name is refused")
                .WhenAsync(Sending_, "UnknownPlayer123")
                .Then(TheCallerShouldBeToldThePlayerIsNotLoggedIn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOnlinePlayersNameChangesThatPlayer()
        {
            await new Spec("An online player's name changes that player")
                .Given(TheTargetIsOnline)
                .WhenAsync(Sending_, TargetPlayer)
                .Then(TheTargetShouldBeChanged)
                .And(TheCallerShouldBeToldItIsDone)
                .ExecuteAsync();
        }

        protected Task SendingWithTheCallersName() => Sending_(Session.Character.Name);

        protected Task Sending_(string name) => _handler.ExecuteAsync(Packet(name), Session);

        private void TheTargetIsOnline() =>
            RemoteCharacters.Setup(x => x.UpdateStatAsync(TargetPlayer, Action, Value)).ReturnsAsync(true);

        private void NothingShouldGoToAnotherPlayer() =>
            RemoteCharacters.Verify(x => x.UpdateStatAsync(It.IsAny<string>(), It.IsAny<UpdateStatActionType>(), It.IsAny<long>()), Times.Never);

        private void TheTargetShouldBeChanged() =>
            RemoteCharacters.Verify(x => x.UpdateStatAsync(TargetPlayer, Action, Value), Times.Once);

        private void TheCallerShouldBeToldThePlayerIsNotLoggedIn() =>
            Assert.AreEqual(Game18NConstString.PlayerIsNotLoggedIn, Session.LastPackets.OfType<InfoiPacket>().Single().Message);

        private void TheCallerShouldBeToldItIsDone() =>
            Assert.AreEqual(SayColorType.Green, Session.LastPackets.OfType<SayPacket>().Single().Type);
    }
}
