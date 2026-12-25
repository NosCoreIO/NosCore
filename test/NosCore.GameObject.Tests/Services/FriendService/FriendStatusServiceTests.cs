//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.FriendService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.FriendService
{
    [TestClass]
    public class FriendStatusServiceTests
    {
        private const long CharacterId = 5;
        private const string Name = "Alice";
        private TestWorld World;
        private Mock<IFriendHub> Friends;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Friends = World.Freeze<Mock<IFriendHub>>();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task AllFriendsAreToldInOneMessage(bool isConnected)
        {
            Friends.Setup(f => f.GetFriendsAsync(CharacterId)).ReturnsAsync(
            [
                new CharacterRelationStatus { CharacterId = 42 }, new CharacterRelationStatus { CharacterId = 43 }
            ]);

            await World.Create<FriendStatusService>().NotifyFriendsAsync(CharacterId, Name, isConnected);

            World.PubSubHub.Verify(h => h.SendMessageAsync(It.Is<FriendConnectionData>(d => d.CharacterId == CharacterId && d.Name == Name
                && d.IsConnected == isConnected && d.FriendIds.Count == 2 && d.FriendIds.Contains(42) && d.FriendIds.Contains(43))), Times.Once);
        }

        [TestMethod]
        public async Task NothingIsSentForSomeoneWithoutFriends()
        {
            Friends.Setup(f => f.GetFriendsAsync(CharacterId)).ReturnsAsync([]);

            await World.Create<FriendStatusService>().NotifyFriendsAsync(CharacterId, Name, true);

            World.PubSubHub.Verify(h => h.SendMessageAsync(It.IsAny<IMessage>()), Times.Never);
        }
    }
}
