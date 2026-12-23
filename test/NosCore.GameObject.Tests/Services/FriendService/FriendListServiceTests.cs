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
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets.ServerPackets.Relations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.FriendService
{
    [TestClass]
    public class FriendListServiceTests
    {
        private TestWorld _world;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _world = await TestWorld.CreateAsync();
            _session = await _world.CreateSessionAsync();
        }

        [TestMethod]
        public async Task APlayerWhoLeavesDuringTheLookupIsLeftAlone()
        {
            await new Spec("A player who leaves while their friends are looked up gets no list and stops nobody else")
                .Given(ThePlayerLeavesDuringTheLookup)
                .WhenAsync(RefreshingTheirListAsync)
                .Then(NoListIsSent)
                .ExecuteAsync();
        }

        private void ThePlayerLeavesDuringTheLookup()
        {
            var player = _session.Character;
            _world.FriendHub.Setup(s => s.GetFriendsAsync(player.CharacterId)).ReturnsAsync(() =>
            {
                player.World.DestroyEntity(player.Entity);
                return new List<CharacterRelationStatus>();
            });
        }

        private Task RefreshingTheirListAsync() =>
            new FriendListService(_world.FriendHub.Object, _world.PubSubHub.Object).RefreshAsync(_session.Character);

        private void NoListIsSent() => Assert.IsEmpty(_session.LastPackets.OfType<FinitPacket>());
    }
}
