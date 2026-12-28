//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BattleService.KillRewards;
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;
using NosCore.GameObject.Services.BattleService.StandingCards;
using NosCore.GameObject.Services.CharacterService.Parts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.ExperienceService;
using NosCore.Core.Concurrency;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Generated;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Services.EventService;
using NosCore.GameObject.Services.MapChangeService.Arrival;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs;
using NosCore.GameObject.Services.MateService.MateItems;
using NosCore.GameObject.Services.QuestService.Rewards;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.GameObject.Services.WorldEntryService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests
{
    // LegacyScan is a verbatim copy of the startup scan the generator replaced, kept as
    // the oracle its output is diffed against.
    [TestClass]
    public class DependencyInjectionParityTests
    {
        private static readonly string[] ConventionSuffixes =
            { "Service", "Provider", "Resolver", "Calculator", "Catalog", "Queue", "Ai" };

        private readonly record struct Descriptor(string ServiceType, string ImplementationType, ServiceLifetime Lifetime);

        [TestMethod]
        public void GeneratedRegistrationsMatchTheReflectionScanTheyReplaced()
            => AssertSameRegistrations(LegacyScan(), GeneratedServiceRegistrations.Descriptors);

        [TestMethod]
        public void GeneratedAlgorithmRegistrationsMatchTheReflectionScanTheyReplaced()
            => AssertSameRegistrations(LegacyAlgorithmScan(), GeneratedServiceRegistrations.AlgorithmDescriptors);

        private static void AssertSameRegistrations(IEnumerable<Descriptor> scanned,
            IEnumerable<(string ServiceType, string ImplementationType, ServiceLifetime Lifetime)> descriptors)
        {
            var legacy = scanned.ToList();
            var generated = descriptors
                .Select(d => new Descriptor(d.ServiceType, d.ImplementationType, d.Lifetime))
                .ToList();

            // Counted, not just matched: a duplicate gained or lost is still a difference.
            var legacyCounts = legacy.GroupBy(d => d).ToDictionary(g => g.Key, g => g.Count());
            var generatedCounts = generated.GroupBy(d => d).ToDictionary(g => g.Key, g => g.Count());

            var message = string.Join(Environment.NewLine, legacyCounts.Keys.Union(generatedCounts.Keys)
                .Select(d => (Descriptor: d,
                    Legacy: legacyCounts.TryGetValue(d, out var l) ? l : 0,
                    Generated: generatedCounts.TryGetValue(d, out var g) ? g : 0))
                .Where(x => x.Legacy != x.Generated)
                .OrderBy(x => x.Descriptor.ServiceType)
                .Select(x =>
                    $"{x.Descriptor.ServiceType} -> {x.Descriptor.ImplementationType} ({x.Descriptor.Lifetime}): " +
                    $"scan {x.Legacy}, generated {x.Generated}"));

            Assert.AreEqual(string.Empty, message, message);
        }

        // The generator orders by name, so last-wins resolution only stays safe for contracts
        // nobody resolves singly. A new entry here means one silently became order-dependent.
        [TestMethod]
        public void OnlyKnownContractsHaveMultipleImplementations()
        {
            var expected = new[]
            {
                "NosCore.GameObject.Messaging.Handlers.Nrun.INrunEventHandler",
                "NosCore.GameObject.Services.BattleService.KillRewards.IKillLoot",
                "NosCore.GameObject.Services.BattleService.MonsterBehaviours.IMonsterBehaviour",
                "NosCore.GameObject.Services.BattleService.StandingCards.IStandingCardRule",
                "NosCore.GameObject.Services.CharacterService.Parts.ICharacterPart",
                "NosCore.GameObject.Services.EventService.IScheduledEvent",
                "NosCore.GameObject.Services.MapChangeService.Arrival.IMapArrivalStep",
                "NosCore.GameObject.Services.MateService.MateItems.IMateItem",
                "NosCore.GameObject.Services.QuestService.IQuestTypeHandler",
                "NosCore.GameObject.Services.ScriptedInstanceService.Verbs.IScriptVerbHandler",
                "NosCore.GameObject.Services.QuestService.Rewards.IQuestReward",
                "NosCore.GameObject.Services.UpgradeService.IUpgradeOperation",
                "NosCore.GameObject.Services.WorldEntryService.IWorldEntryStep"
            };

            var actual = GeneratedServiceRegistrations.Descriptors
                .Where(d => d.ServiceType != d.ImplementationType)
                .GroupBy(d => d.ServiceType)
                .Where(g => g.Select(d => d.ImplementationType).Distinct().Count() > 1)
                .Select(g => g.Key)
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToList();

            CollectionAssert.AreEqual(expected.OrderBy(s => s, StringComparer.Ordinal).ToList(), actual,
                $"fan-in contracts changed:{Environment.NewLine}{string.Join(Environment.NewLine, actual)}");
        }

        // A lock on a transient service guards nothing: each caller resolves its own copy of it.
        [TestMethod]
        public void NoTransientServiceHoldsALock()
        {
            Type[] lockTypes = [typeof(object), typeof(Lock), typeof(SemaphoreSlim), typeof(AsyncLock)];
            var assembly = typeof(MapWorld).Assembly;

            var offenders = GeneratedServiceRegistrations.Descriptors
                .Where(d => d.Lifetime == ServiceLifetime.Transient)
                .Select(d => d.ImplementationType)
                .Distinct()
                .Select(name => assembly.GetType(name))
                .OfType<Type>()
                .Where(type => type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                    .Any(f => lockTypes.Contains(f.FieldType)))
                .Select(type => type.FullName)
                .ToList();

            Assert.IsEmpty(offenders, string.Join(Environment.NewLine, offenders));
        }

        private static IEnumerable<Descriptor> LegacyScan()
        {
            var results = new List<Descriptor>();
            var gameObjectAssembly = typeof(MapWorld).Assembly;

            foreach (var hubType in typeof(ChannelHubClient).Assembly.GetTypes()
                .Where(t => t.Name.EndsWith("HubClient", StringComparison.Ordinal) && t.IsClass && !t.IsAbstract))
            {
                foreach (var iface in hubType.GetInterfaces())
                {
                    results.Add(new Descriptor(Name(iface), Name(hubType), ServiceLifetime.Singleton));
                }

                results.Add(new Descriptor(Name(hubType), Name(hubType), ServiceLifetime.Singleton));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(INrunEventHandler).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(INrunEventHandler)), Name(impl), ServiceLifetime.Transient));
                results.Add(new Descriptor(Name(impl), Name(impl), ServiceLifetime.Transient));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(IQuestTypeHandler).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IQuestTypeHandler)), Name(impl), ServiceLifetime.Transient));
                results.Add(new Descriptor(Name(impl), Name(impl), ServiceLifetime.Transient));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract)
                .Where(t => typeof(IUpgradeOperation).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IUpgradeOperation)), Name(impl), ServiceLifetime.Singleton));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(IWorldEntryStep).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IWorldEntryStep)), Name(impl), ServiceLifetime.Transient));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(ICharacterPart).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(ICharacterPart)), Name(impl), ServiceLifetime.Transient));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(IMapArrivalStep).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IMapArrivalStep)), Name(impl), ServiceLifetime.Transient));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(IScriptVerbHandler).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IScriptVerbHandler)), Name(impl), ServiceLifetime.Singleton));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(IMonsterBehaviour).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IMonsterBehaviour)), Name(impl), ServiceLifetime.Singleton));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(IStandingCardRule).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IStandingCardRule)), Name(impl), ServiceLifetime.Singleton));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(IKillLoot).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IKillLoot)), Name(impl), ServiceLifetime.Singleton));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(IQuestReward).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IQuestReward)), Name(impl), ServiceLifetime.Transient));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(IMateItem).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IMateItem)), Name(impl), ServiceLifetime.Transient));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => typeof(IScheduledEvent).IsAssignableFrom(t)))
            {
                results.Add(new Descriptor(Name(typeof(IScheduledEvent)), Name(impl), ServiceLifetime.Transient));
            }

            foreach (var impl in gameObjectAssembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
                .Where(t => ConventionSuffixes.Any(suffix => t.Name.EndsWith(suffix, StringComparison.Ordinal))))
            {
                var lifetime = typeof(ISingletonService).IsAssignableFrom(impl)
                    ? ServiceLifetime.Singleton
                    : ServiceLifetime.Transient;

                foreach (var iface in impl.GetInterfaces()
                    .Where(i => i != typeof(ISingletonService) && !IsSystemInterface(i)))
                {
                    results.Add(new Descriptor(Name(iface), Name(impl), lifetime));
                }

                results.Add(new Descriptor(Name(impl), Name(impl), lifetime));
            }

            // MSDI rejects unbound generics, so the oracle excludes them too.
            return results.Where(d => !d.ImplementationType.Contains('`'));
        }

        private static IEnumerable<Descriptor> LegacyAlgorithmScan()
        {
            foreach (var impl in typeof(IExperienceService).Assembly.GetTypes()
                .Where(t => t.Name.EndsWith("Service", StringComparison.Ordinal) && t.IsClass && !t.IsAbstract))
            {
                foreach (var iface in impl.GetInterfaces())
                {
                    yield return new Descriptor(Name(iface), Name(impl), ServiceLifetime.Transient);
                }

                yield return new Descriptor(Name(impl), Name(impl), ServiceLifetime.Transient);
            }
        }

        private static bool IsSystemInterface(Type iface)
            => iface.Namespace?.StartsWith("System", StringComparison.Ordinal) == true;

        // Matches Roslyn's FullyQualifiedFormat so both sides read as Ns.IFoo<Ns.A>.
        private static string Name(Type type)
        {
            if (!type.IsGenericType)
            {
                return type.FullName.NotNull().Replace('+', '.');
            }

            var definition = type.GetGenericTypeDefinition().FullName.NotNull().Replace('+', '.');
            var tick = definition.IndexOf('`');
            if (tick >= 0)
            {
                definition = definition.Substring(0, tick);
            }

            return $"{definition}<{string.Join(", ", type.GetGenericArguments().Select(Name))}>";
        }
    }
}
