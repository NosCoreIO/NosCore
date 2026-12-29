//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PresenceHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class PresenceDisconnectHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IPresenceHub> PresenceHub;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            PresenceHub = World.Freeze<Mock<IPresenceHub>>();
        }

        [TestMethod]
        public async Task TheMasterIsToldWhoLeft()
        {
            var characterId = Session.Character.CharacterId;
            var name = Session.Character.Name;

            await World.Create<PresenceDisconnectHandler>().HandleDisconnectAsync(Session);

            PresenceHub.Verify(h => h.CharacterLeftAsync(It.Is<Character>(c => c.Id == characterId && c.Name == name),
                Session.SessionId, It.IsAny<Guid>(), It.IsAny<Occurrence>()), Times.Once);
        }

        [TestMethod]
        public async Task AMoveToAnotherChannelIsNotReportedAsLeaving()
        {
            await Session.HandOverAsync();

            await World.Create<PresenceDisconnectHandler>().HandleDisconnectAsync(Session);

            PresenceHub.Verify(h => h.CharacterLeftAsync(It.IsAny<Character>(), It.IsAny<long>(),
                It.IsAny<Guid>(), It.IsAny<Occurrence>()), Times.Never);
        }
    }
}
