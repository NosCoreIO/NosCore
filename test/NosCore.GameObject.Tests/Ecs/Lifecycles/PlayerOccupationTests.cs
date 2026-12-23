//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.ShopService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Lifecycles
{
    [TestClass]
    public class PlayerOccupationTests
    {
        private static readonly Dictionary<(OccupationState, OccupationTrigger), OccupationState> Allowed = new()
        {
            [(OccupationState.Free, OccupationTrigger.StartTrade)] = OccupationState.Trading,
            [(OccupationState.Free, OccupationTrigger.OpenShop)] = OccupationState.KeepingShop,
            [(OccupationState.Trading, OccupationTrigger.EndTrade)] = OccupationState.Free,
            [(OccupationState.KeepingShop, OccupationTrigger.CloseShop)] = OccupationState.Free,
        };

        private PlayerComponentBundle _player;
        private PlayerComponentBundle _other;

        [TestInitialize]
        public async Task SetupAsync()
        {
            var world = await TestWorld.CreateAsync();
            _player = (await world.CreateSessionAsync()).Character;
            _other = (await world.CreateSessionAsync()).Character;
        }

        [TestMethod]
        public void OnlyTheListedMovesAreAllowedAndTheOthersChangeNothing()
        {
            foreach (var state in Enum.GetValues<OccupationState>())
            {
                foreach (var trigger in Enum.GetValues<OccupationTrigger>())
                {
                    _player.Occupation = state;

                    var allowed = Allowed.TryGetValue((state, trigger), out var next);

                    Assert.AreEqual(allowed, PlayerOccupation.Of(_player).TryFire(trigger), $"{trigger} while {state}");
                    Assert.AreEqual(allowed ? next : state, _player.Occupation, $"{trigger} while {state}");
                }
            }
        }

        [TestMethod]
        public void AShopkeeperStartsNoTradeAndTheOtherSideStaysFree()
        {
            Assert.IsTrue(_other.TryOpenShop(new Shop()));

            Assert.IsFalse(PlayerOccupation.TryStartTrade(_player, _other));

            Assert.AreEqual(OccupationState.Free, _player.Occupation);
            Assert.IsNull(_player.Exchange);
            Assert.IsNull(_other.Exchange);
        }

        [TestMethod]
        public async Task APlayerIsFreeByTheTimeItsTradeIsGone()
        {
            for (var round = 0; round < 2000; round++)
            {
                Assert.IsTrue(PlayerOccupation.TryStartTrade(_player, _other));
                var watcher = Task.Run(() =>
                {
                    while (_player.Exchange != null)
                    {
                    }

                    return _player.Occupation;
                });

                _player.EndTrade();
                _other.EndTrade();

                Assert.AreEqual(OccupationState.Free, await watcher);
            }
        }

        [TestMethod]
        public void ATraderOpensNoShop()
        {
            Assert.IsTrue(PlayerOccupation.TryStartTrade(_player, _other));

            Assert.IsFalse(_player.TryOpenShop(new Shop()));

            Assert.IsNull(_player.Shop);
            Assert.AreEqual(OccupationState.Trading, _player.Occupation);
        }

        [TestMethod]
        public void ClosingAnEarlierShopLeavesTheOpenOne()
        {
            var earlier = new Shop();
            var open = new Shop();
            Assert.IsTrue(_player.TryOpenShop(open));

            _player.CloseShop(earlier);

            Assert.IsTrue(earlier.IsClosed);
            Assert.AreSame(open, _player.Shop);
            Assert.IsTrue(_player.InShop);
        }
    }
}
