//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService.StandingCards;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Ticks
{
    [TestClass]
    public class StandingCardTickTests
    {
        private TestWorld World;
        private ClientSession Alice;
        private ClientSession Bob;
        private Mock<IStandingCardService> Cards;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Alice = await World.CreateSessionAsync();
            Bob = await World.CreateSessionAsync();
            Cards = World.Freeze<Mock<IStandingCardService>>();
        }

        private Task TickAsync() =>
            World.Create<StandingCardTick>().TickAsync(Alice.Character.MapInstance, World.Clock.GetCurrentInstant());

        private void WasRefreshed(ClientSession session, Times times) =>
            Cards.Verify(c => c.RefreshAsync(It.Is<PlayerComponentBundle>(p => Is(p, session))), times);

        private static bool Is(PlayerComponentBundle player, ClientSession session) => player.CharacterId == session.Character.CharacterId;

        [TestMethod]
        public async Task APlayerStillArrivingWaitsForTheNextTick()
        {
            Alice.Character.IsChangingMapInstance = true;

            await TickAsync();

            WasRefreshed(Alice, Times.Never());
            WasRefreshed(Bob, Times.Once());
        }

        [TestMethod]
        public async Task OneFailingPlayerDoesNotCostTheOthersTheirCards()
        {
            Cards.Setup(c => c.RefreshAsync(It.IsAny<PlayerComponentBundle>())).ThrowsAsync(new InvalidOperationException());

            await TickAsync();

            WasRefreshed(Alice, Times.Once());
            WasRefreshed(Bob, Times.Once());
        }
    }
}
