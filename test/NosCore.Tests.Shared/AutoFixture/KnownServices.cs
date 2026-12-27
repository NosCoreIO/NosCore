//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using AutoFixture.Kernel;

namespace NosCore.Tests.Shared.AutoFixture
{
    // AutoFixture rebuilds and searches its whole chain for each customization, and a test world has about two
    // hundred of them; looked up by type they cost next to nothing.
    internal sealed class KnownServices : ISpecimenBuilder
    {
        private readonly Dictionary<Type, Func<object?>> _factories = [];
        private readonly Dictionary<Type, Type> _implementations = [];

        public void Set(Type service, Func<object?> factory) => _factories[service] = factory;

        // What a test injects always wins over a real implementation, whichever came first.
        public void SetImplementation(Type service, Type implementation) => _implementations.TryAdd(service, implementation);

        public object? Create(object request, ISpecimenContext context) =>
            request is not Type type ? new NoSpecimen()
            : _factories.TryGetValue(type, out var factory) ? factory()
            : _implementations.TryGetValue(type, out var implementation) ? context.Resolve(implementation)
            : new NoSpecimen();
    }
}
