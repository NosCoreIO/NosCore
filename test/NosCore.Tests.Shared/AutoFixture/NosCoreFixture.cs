//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using AutoFixture;
using AutoFixture.AutoMoq;
using AutoFixture.DataAnnotations;
using AutoFixture.Kernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking.SessionGroup;
using NosCore.PathFinder.Heuristic;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.I18N;

namespace NosCore.Tests.Shared.AutoFixture
{
    /// <summary>
    /// Builds the class under test with every constructor dependency it does not care about mocked,
    /// so a test only names the collaborators it sets up or verifies.
    /// </summary>
    /// <remarks>
    /// <c>Freeze&lt;Mock&lt;IDep&gt;&gt;()</c> before <c>Create&lt;Sut&gt;()</c> to set up or verify a dependency.
    /// Formula services from NosCore.Algorithm, the clock and the time provider behind it, the session registry, the localizers and the
    /// world configuration are real and shared by everything the fixture builds. Collections are empty.
    /// </remarks>
    public class NosCoreFixture : Fixture
    {
        public static readonly Instant Epoch = Instant.FromUtc(2021, 01, 01, 01, 01, 01);

        private readonly KnownServices _known = new();

        public NosCoreFixture()
        {
            // Nothing the tests build has a range or a length to respect, and looking for one reads every type's attributes.
            Customize(new NoDataAnnotationsCustomization());
            Customize(new AutoMoqCustomization { GenerateDelegates = true });
            Behaviors.Add(new EmptyMockDefaultsBehavior());
            Customizations.Add(new AlgorithmServiceRelay());
            Customizations.Add(new IdServiceRelay());
            Customizations.Add(new DaoMapperRelay());
            Customizations.Insert(0, _known);
            RepeatCount = 0;

            var clock = new TestClock(Epoch);
            Inject(clock);
            Inject<IClock>(clock);
            Inject<TimeProvider>(clock);

            var sessionRegistry = new SessionRegistry(NullLogger<SessionRegistry>.Instance,
                this.Create<ILogLanguageLocalizer<LogLanguageKey>>());
            Inject(sessionRegistry);
            Inject<ISessionRegistry>(sessionRegistry);

            Inject<ILoggerFactory>(NullLoggerFactory.Instance);
            Inject<IHeuristic>(new OctileDistanceHeuristic());
            Inject(Options.Create(new WorldConfiguration
            {
                Database = new(),
                ConnectedAccountLimit = 100,
                BackpackSize = 2,
                MaxItemAmount = 999,
                MaxSpPoints = 10_000,
                MaxAdditionalSpPoints = 1_000_000,
                MaxGoldAmount = 999_999_999
            }));

            Inject(TestLocalizers.Log);
            Inject(TestLocalizers.CreateGame());

            var sessionGroupFactory = new Mock<ISessionGroupFactory>();
            sessionGroupFactory.Setup(x => x.Create()).Returns(new Mock<ISessionGroup>().Object);
            Inject(sessionGroupFactory.Object);
        }

        public void Inject<T>(T item) => Inject(typeof(T), item);

        public void Inject(Type service, object? item) => _known.Set(service, () => item);

        public void Register<T>(Func<T> creator) => _known.Set(typeof(T), () => creator());

        public T Freeze<T>()
        {
            var frozen = this.Create<T>();
            Inject(frozen);
            return frozen;
        }

        /// <summary>
        /// Resolves <typeparamref name="TService"/> to a real <typeparamref name="TImplementation"/>,
        /// itself built from the fixture, instead of a mock.
        /// </summary>
        public void UseReal<TService, TImplementation>() where TImplementation : TService =>
            _known.SetImplementation(typeof(TService), typeof(TImplementation));

        /// <summary>
        /// Every implementation of <typeparamref name="T"/> beside it, built when asked for so a service
        /// injected later still reaches them.
        /// </summary>
        public void UseEvery<T>() where T : class =>
            Register<IEnumerable<T>>(() => Implementations<T>.All.Select(t => (T)new SpecimenContext(this).Resolve(t)).ToList());

        private static class Implementations<T>
        {
            public static readonly IReadOnlyList<Type> All = typeof(T).Assembly.GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(T).IsAssignableFrom(t)).ToList();
        }
    }
}
