//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.Tests.Shared;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class FamilyNotificationDisconnectHandlerTests
    {
        private TestWorld World;

        [TestMethod]
        public async Task AMemberLoggingOutIsMarkedOfflineForItsFamily()
        {
            World = await TestWorld.CreateAsync();
            var session = await World.CreateSessionAsync();
            session.Character.Family = new NosCore.GameObject.Services.FamilyService.Family { FamilyId = 42, Name = "Testers" };

            var characterId = session.Character.CharacterId;

            await World.Create<FamilyNotificationDisconnectHandler>().HandleDisconnectAsync(session);

            World.PubSubHub.Verify(s => s.SendMessageAsync(It.Is<FamilyMemberConnectionData>(d =>
                d.FamilyId == 42 && d.CharacterId == characterId && !d.IsConnected)), Times.Once);
        }

        [TestMethod]
        public async Task TheFamilyIsNotToldOfAMoveToAnotherChannel()
        {
            World = await TestWorld.CreateAsync();
            var session = await World.CreateSessionAsync();
            session.Character.Family = new NosCore.GameObject.Services.FamilyService.Family { FamilyId = 42, Name = "Testers" };
            await session.HandOverAsync();

            await World.Create<FamilyNotificationDisconnectHandler>().HandleDisconnectAsync(session);

            World.PubSubHub.Verify(s => s.SendMessageAsync(It.IsAny<FamilyMemberConnectionData>()), Times.Never);
        }
    }
}
