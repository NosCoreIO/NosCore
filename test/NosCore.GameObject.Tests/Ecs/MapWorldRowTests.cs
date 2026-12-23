//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.Networking;

namespace NosCore.GameObject.Tests.Ecs
{
    [TestClass]
    public class MapWorldRowTests
    {
        [TestMethod]
        public void ADestroyedEntityNoLongerKeepsItsComponentsReachable()
        {
            using var world = new MapWorld(new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0)));
            var first = SpawnAndDestroy(world, out var second);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.IsFalse(first.IsAlive, "the first entity's channel is still reachable");
            Assert.IsFalse(second.IsAlive, "the entity moved into the first one's row is still reachable");
        }

        [TestMethod]
        public void ADisposedWorldNoLongerKeepsItsEntitiesComponentsReachable()
        {
            var world = new MapWorld(new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0)));
            var channel = SpawnAndDispose(world);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.IsFalse(channel.IsAlive, "the channel of an entity of the disposed world is still reachable");
            GC.KeepAlive(world);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference SpawnAndDispose(MapWorld world)
        {
            var channel = new Mock<IChannel>().Object;
            world.Exclusive(w => w.Create(new PlayerNetworkComponent(null, channel)));
            world.Dispose();
            return new WeakReference(channel);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference SpawnAndDestroy(MapWorld world, out WeakReference second)
        {
            var firstChannel = new Mock<IChannel>().Object;
            var secondChannel = new Mock<IChannel>().Object;
            var firstEntity = world.Exclusive(w => w.Create(new PlayerNetworkComponent(null, firstChannel)));
            var secondEntity = world.Exclusive(w => w.Create(new PlayerNetworkComponent(null, secondChannel)));

            world.DestroyEntity(firstEntity);
            world.DestroyEntity(secondEntity);

            second = new WeakReference(secondChannel);
            return new WeakReference(firstChannel);
        }
    }
}
