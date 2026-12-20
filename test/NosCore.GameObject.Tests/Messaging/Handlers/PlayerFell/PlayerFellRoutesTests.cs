//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.GameObject.Tests.Messaging.Handlers.PlayerFell
{
    [TestClass]
    public class PlayerFellRoutesTests
    {
        [TestMethod]
        public void AFallOnEveryKindOfMapHasExactlyOneHandler()
        {
            var routes = GameEventRoutes.For<PlayerFellEvent>();

            Assert.IsTrue(routes.All(route => route.Keys.Length > 0));
            foreach (var type in Enum.GetValues<MapInstanceType>())
            {
                var key = new GameEventKey(typeof(OnPlayerFellInAttribute), (long)type);
                Assert.AreEqual(1, routes.Count(route => route.Keys.Contains(key)), type.ToString());
            }
        }
    }
}
