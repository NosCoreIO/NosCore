//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using AutoFixture.Kernel;
using Moq;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;

namespace NosCore.Tests.Shared
{
    public static class RealGameEvents
    {
        // Every TEvent raised runs its routed handlers, built from the world, before the raise returns;
        // other events go nowhere. Call it before creating the class that raises them.
        public static TestWorld UseRealHandlersOf<TEvent>(this TestWorld world) where TEvent : IGameEvent
        {
            var services = new WorldServices(world);
            world.Freeze<Mock<IGameEventDispatcher>>()
                .Setup(d => d.RaiseAsync(It.IsAny<TEvent>()))
                .Returns(async (TEvent gameEvent) =>
                {
                    foreach (var route in GameEventRoutes.For(gameEvent))
                    {
                        await route.Handle(route.Create(services), gameEvent);
                    }
                });
            return world;
        }

        // The container's own services are left out, so a handler is built from its constructor alone.
        private sealed class WorldServices(TestWorld world) : IServiceProvider
        {
            public object? GetService(Type serviceType) =>
                serviceType.Namespace?.StartsWith("Microsoft.Extensions.DependencyInjection", StringComparison.Ordinal) == true
                    ? null
                    : new SpecimenContext(world.Fixture).Resolve(serviceType);
        }
    }
}
