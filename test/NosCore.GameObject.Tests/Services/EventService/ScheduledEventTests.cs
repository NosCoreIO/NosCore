//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Services.EventService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.EventService
{
    [TestClass]
    public class ScheduledEventTests
    {
        [TestMethod]
        public async Task EveryEventTypeHasExactlyOneScheduledEvent()
        {
            var world = await TestWorld.CreateAsync();
            var types = world.Create<IEnumerable<IScheduledEvent>>().Select(scheduled => scheduled.Type).ToList();

            CollectionAssert.AreEquivalent(Enum.GetValues<EventType>(), types);
        }
    }
}
