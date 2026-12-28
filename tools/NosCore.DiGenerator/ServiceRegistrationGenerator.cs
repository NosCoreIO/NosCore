//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NosCore.DiGenerator;

[Generator]
public class ServiceRegistrationGenerator : IIncrementalGenerator
{
    private const string SingletonMarker = "NosCore.GameObject.Infrastructure.ISingletonService";
    private const string NrunEventHandler = "NosCore.GameObject.Messaging.Handlers.Nrun.INrunEventHandler";
    private const string QuestTypeHandler = "NosCore.GameObject.Services.QuestService.IQuestTypeHandler";
    private const string UpgradeOperation = "NosCore.GameObject.Services.UpgradeService.IUpgradeOperation";
    private const string WorldEntryStep = "NosCore.GameObject.Services.WorldEntryService.IWorldEntryStep";
    private const string CharacterPart = "NosCore.GameObject.Services.CharacterService.Parts.ICharacterPart";
    private const string MapArrivalStep = "NosCore.GameObject.Services.MapChangeService.Arrival.IMapArrivalStep";
    private const string ScriptVerbHandler = "NosCore.GameObject.Services.ScriptedInstanceService.Verbs.IScriptVerbHandler";
    private const string MonsterBehaviour = "NosCore.GameObject.Services.BattleService.MonsterBehaviours.IMonsterBehaviour";
    private const string StandingCardRule = "NosCore.GameObject.Services.BattleService.StandingCards.IStandingCardRule";
    private const string KillLoot = "NosCore.GameObject.Services.BattleService.KillRewards.IKillLoot";
    private const string QuestReward = "NosCore.GameObject.Services.QuestService.Rewards.IQuestReward";
    private const string MateItem = "NosCore.GameObject.Services.MateService.MateItems.IMateItem";
    private const string ScheduledEvent = "NosCore.GameObject.Services.EventService.IScheduledEvent";
    private const string HubClientSuffix = "HubClient";
    private const string AlgorithmAnchor = "NosCore.Algorithm.ExperienceService.IExperienceService";

    private static readonly string[] ConventionSuffixes =
        { "Service", "Provider", "Resolver", "Calculator", "Catalog", "Queue", "Ai" };

    private static readonly DiagnosticDescriptor DeadSingletonMarker = new(
        "NOSDI001",
        "ISingletonService marker has no effect",
        "'{0}' implements ISingletonService but its name matches none of the registration suffixes ({1}), so it is never registered and the marker is dead",
        "NosCore.DependencyInjection",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor UnregisterableOpenGeneric = new(
        "NOSDI002",
        "Open generic service cannot be registered by convention",
        "'{0}' matches a registration suffix but is an unbound generic type; register it explicitly instead",
        "NosCore.DependencyInjection",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.CompilationProvider.Select(static (compilation, _) => Collect(compilation));

        context.RegisterSourceOutput(candidates, static (spc, model) => Execute(model, spc));
    }

    private static RegistrationModel Collect(Compilation compilation)
    {
        var singletonMarker = compilation.GetTypeByMetadataName(SingletonMarker);
        if (singletonMarker is null)
        {
            return RegistrationModel.Empty;
        }

        // Only the assembly declaring the marker owns these registrations; referencing
        // projects would resolve it from metadata.
        if (!SymbolEqualityComparer.Default.Equals(singletonMarker.ContainingAssembly, compilation.Assembly))
        {
            return RegistrationModel.Empty;
        }

        var nrunHandler = compilation.GetTypeByMetadataName(NrunEventHandler);
        var questHandler = compilation.GetTypeByMetadataName(QuestTypeHandler);
        var upgradeOperation = compilation.GetTypeByMetadataName(UpgradeOperation);
        var worldEntryStep = compilation.GetTypeByMetadataName(WorldEntryStep);
        var characterPart = compilation.GetTypeByMetadataName(CharacterPart);
        var mapArrivalStep = compilation.GetTypeByMetadataName(MapArrivalStep);
        var scriptVerbHandler = compilation.GetTypeByMetadataName(ScriptVerbHandler);
        var monsterBehaviour = compilation.GetTypeByMetadataName(MonsterBehaviour);
        var standingCardRule = compilation.GetTypeByMetadataName(StandingCardRule);
        var killLoot = compilation.GetTypeByMetadataName(KillLoot);
        var questReward = compilation.GetTypeByMetadataName(QuestReward);
        var mateItem = compilation.GetTypeByMetadataName(MateItem);
        var scheduledEvent = compilation.GetTypeByMetadataName(ScheduledEvent);

        var registrations = new List<Registration>();
        var diagnostics = new List<DiagnosticInfo>();

        foreach (var type in EnumerateTypes(compilation.Assembly.GlobalNamespace))
        {
            if (type.TypeKind != TypeKind.Class || type.IsAbstract)
            {
                continue;
            }

            // A public nested type reports IsNestedPublic, so the runtime scan never saw one.
            // Mirror that.
            var isTopLevelPublic = type.DeclaredAccessibility == Accessibility.Public &&
                                   type.ContainingType is null;

            var name = type.Name;
            var isUnboundGeneric = type.IsGenericType;
            var isSingleton = Implements(type, singletonMarker);
            var matchesSuffix = ConventionSuffixes.Any(s => name.EndsWith(s, System.StringComparison.Ordinal));
            var isHubClient = name.EndsWith(HubClientSuffix, System.StringComparison.Ordinal);

            // The four scans ran independently, so evaluate them independently rather than
            // short-circuiting, or the list silently loses registrations.
            if (isHubClient || matchesSuffix)
            {
                if (isUnboundGeneric)
                {
                    diagnostics.Add(DiagnosticInfo.For(UnregisterableOpenGeneric, type));
                    continue;
                }
            }

            // The runtime scan applied no namespace or visibility filter here, so neither do we.
            if (isHubClient)
            {
                foreach (var iface in type.AllInterfaces)
                {
                    registrations.Add(new Registration(Display(iface), Display(type), Lifetime.Singleton));
                }

                registrations.Add(new Registration(Display(type), Display(type), Lifetime.Singleton));
            }

            if (!isTopLevelPublic)
            {
                continue;
            }

            if (nrunHandler is not null && Implements(type, nrunHandler))
            {
                registrations.Add(new Registration(Display(nrunHandler), Display(type), Lifetime.Transient));
                registrations.Add(new Registration(Display(type), Display(type), Lifetime.Transient));
            }

            if (questHandler is not null && Implements(type, questHandler))
            {
                registrations.Add(new Registration(Display(questHandler), Display(type), Lifetime.Transient));
                registrations.Add(new Registration(Display(type), Display(type), Lifetime.Transient));
            }

            if (upgradeOperation is not null && Implements(type, upgradeOperation))
            {
                registrations.Add(new Registration(Display(upgradeOperation), Display(type), Lifetime.Singleton));
            }

            if (worldEntryStep is not null && Implements(type, worldEntryStep))
            {
                registrations.Add(new Registration(Display(worldEntryStep), Display(type), Lifetime.Transient));
            }

            if (characterPart is not null && Implements(type, characterPart))
            {
                registrations.Add(new Registration(Display(characterPart), Display(type), Lifetime.Transient));
            }

            if (mapArrivalStep is not null && Implements(type, mapArrivalStep))
            {
                registrations.Add(new Registration(Display(mapArrivalStep), Display(type), Lifetime.Transient));
            }

            if (scriptVerbHandler is not null && Implements(type, scriptVerbHandler))
            {
                registrations.Add(new Registration(Display(scriptVerbHandler), Display(type), Lifetime.Singleton));
            }

            if (monsterBehaviour is not null && Implements(type, monsterBehaviour))
            {
                registrations.Add(new Registration(Display(monsterBehaviour), Display(type), Lifetime.Singleton));
            }

            if (standingCardRule is not null && Implements(type, standingCardRule))
            {
                registrations.Add(new Registration(Display(standingCardRule), Display(type), Lifetime.Singleton));
            }

            if (killLoot is not null && Implements(type, killLoot))
            {
                registrations.Add(new Registration(Display(killLoot), Display(type), Lifetime.Singleton));
            }

            if (questReward is not null && Implements(type, questReward))
            {
                registrations.Add(new Registration(Display(questReward), Display(type), Lifetime.Transient));
            }

            if (mateItem is not null && Implements(type, mateItem))
            {
                registrations.Add(new Registration(Display(mateItem), Display(type), Lifetime.Transient));
            }

            if (scheduledEvent is not null && Implements(type, scheduledEvent))
            {
                registrations.Add(new Registration(Display(scheduledEvent), Display(type), Lifetime.Transient));
            }

            if (!matchesSuffix)
            {
                if (isSingleton)
                {
                    diagnostics.Add(DiagnosticInfo.For(DeadSingletonMarker, type));
                }

                continue;
            }

            var lifetime = isSingleton ? Lifetime.Singleton : Lifetime.Transient;

            foreach (var iface in type.AllInterfaces)
            {
                if (SymbolEqualityComparer.Default.Equals(iface, singletonMarker) || IsSystemInterface(iface))
                {
                    continue;
                }

                registrations.Add(new Registration(Display(iface), Display(type), lifetime));
            }

            registrations.Add(new Registration(Display(type), Display(type), lifetime));
        }

        // MasterHubGenerator writes these clients, and generators do not see each other's output.
        var masterHub = compilation.GetTypeByMetadataName(MasterHubGenerator.MasterHubAttribute);
        foreach (var hub in EnumerateTypes(compilation.Assembly.GlobalNamespace)
                     .Where(t => t.TypeKind == TypeKind.Interface && t.GetAttributes()
                         .Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, masterHub))))
        {
            var client = "global::" + hub.ContainingNamespace.ToDisplayString() + "." + MasterHubGenerator.ClientName(hub);
            registrations.Add(new Registration(Display(hub), client, Lifetime.Singleton));
            // A client with a hand-written partial part was already met by the HubClient scan.
            var self = new Registration(client, client, Lifetime.Singleton);
            if (!registrations.Contains(self))
            {
                registrations.Add(self);
            }
        }

        // Metadata order is not reproducible at compile time, so order by name and let
        // DependencyInjectionParityTests compare as a set.
        registrations.Sort(static (a, b) =>
        {
            var byService = string.CompareOrdinal(a.ServiceType, b.ServiceType);
            return byService != 0 ? byService : string.CompareOrdinal(a.ImplementationType, b.ImplementationType);
        });

        var algorithm = CollectAlgorithm(compilation);

        return new RegistrationModel(registrations.ToImmutableArray(), algorithm, diagnostics.ToImmutableArray());
    }

    // Every stat curve in NosCore.Algorithm is a public *Service class, registered against all
    // of its interfaces.
    private static ImmutableArray<Registration> CollectAlgorithm(Compilation compilation)
    {
        var anchor = compilation.GetTypeByMetadataName(AlgorithmAnchor);
        if (anchor is null)
        {
            return ImmutableArray<Registration>.Empty;
        }

        var registrations = new List<Registration>();
        foreach (var type in EnumerateTypes(anchor.ContainingAssembly.GlobalNamespace))
        {
            if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.IsGenericType ||
                type.DeclaredAccessibility != Accessibility.Public || type.ContainingType is not null ||
                !type.Name.EndsWith("Service", System.StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var iface in type.AllInterfaces)
            {
                registrations.Add(new Registration(Display(iface), Display(type), Lifetime.Transient));
            }

            registrations.Add(new Registration(Display(type), Display(type), Lifetime.Transient));
        }

        registrations.Sort(static (a, b) =>
        {
            var byService = string.CompareOrdinal(a.ServiceType, b.ServiceType);
            return byService != 0 ? byService : string.CompareOrdinal(a.ImplementationType, b.ImplementationType);
        });

        return registrations.ToImmutableArray();
    }

    // GetTypes() returned nested types too, so the hub-client scan - which applies no
    // visibility filter - could pick one up.
    private static IEnumerable<INamedTypeSymbol> EnumerateTypes(INamedTypeSymbol type)
    {
        yield return type;
        foreach (var nested in type.GetTypeMembers().SelectMany(EnumerateTypes))
        {
            yield return nested;
        }
    }

    private static IEnumerable<INamedTypeSymbol> EnumerateTypes(INamespaceSymbol root)
    {
        foreach (var member in root.GetMembers())
        {
            switch (member)
            {
                case INamespaceSymbol ns:
                    foreach (var nested in EnumerateTypes(ns))
                    {
                        yield return nested;
                    }

                    break;
                case INamedTypeSymbol type:
                    foreach (var nested in EnumerateTypes(type))
                    {
                        yield return nested;
                    }

                    break;
            }
        }
    }

    private static bool Implements(INamedTypeSymbol type, INamedTypeSymbol iface)
        => type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, iface));

    private static bool IsSystemInterface(INamedTypeSymbol iface)
    {
        var ns = iface.ContainingNamespace;
        if (ns is null || ns.IsGlobalNamespace)
        {
            return false;
        }

        return ns.ToDisplayString().StartsWith("System", System.StringComparison.Ordinal);
    }

    private static string Display(ITypeSymbol symbol)
        => symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    private static void Execute(RegistrationModel model, SourceProductionContext context)
    {
        foreach (var diagnostic in model.Diagnostics)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                diagnostic.Descriptor,
                diagnostic.Location,
                diagnostic.TypeName,
                string.Join(", ", ConventionSuffixes)));
        }

        if (model.Registrations.IsDefaultOrEmpty)
        {
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("//  __  _  __    __   ___ __  ___ ___");
        sb.AppendLine("// |  \\| |/__\\ /' _/ / _//__\\| _ \\ __|");
        sb.AppendLine("// | | ' | \\/ |`._`.| \\_| \\/ | v / _|");
        sb.AppendLine("// |_|\\__|\\__/ |___/ \\__/\\__/|_|_\\___|");
        sb.AppendLine("//");
        sb.AppendLine("// <auto-generated/> by NosCore.DiGenerator. Do not edit.");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();
        sb.AppendLine("using Microsoft.Extensions.DependencyInjection;");
        sb.AppendLine();
        sb.AppendLine("namespace NosCore.GameObject.Generated");
        sb.AppendLine("{");
        sb.AppendLine("    public static class GeneratedServiceRegistrations");
        sb.AppendLine("    {");
        AppendRegistrations(sb, "AddGeneratedGameObjectServices", "Descriptors", model.Registrations);
        sb.AppendLine();
        AppendRegistrations(sb, "AddGeneratedAlgorithmServices", "AlgorithmDescriptors", model.AlgorithmRegistrations);
        sb.AppendLine("    }");
        sb.AppendLine("}");

        context.AddSource("GeneratedServiceRegistrations.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
    }

    private static void AppendRegistrations(StringBuilder sb, string method, string descriptors,
        ImmutableArray<Registration> registrations)
    {
        sb.Append("        public static void ").Append(method).AppendLine("(this IServiceCollection services)");
        sb.AppendLine("        {");

        foreach (var registration in registrations)
        {
            var add = registration.Lifetime == Lifetime.Singleton ? "AddSingleton" : "AddTransient";
            sb.Append("            services.").Append(add).Append('<')
                .Append(registration.ServiceType);

            if (registration.ServiceType != registration.ImplementationType)
            {
                sb.Append(", ").Append(registration.ImplementationType);
            }

            sb.AppendLine(">();");
        }

        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        // (serviceType, implementationType, lifetime) triples, exposed so");
        sb.AppendLine("        // DependencyInjectionParityTests can diff this list against the");
        sb.AppendLine("        // reflection scan it replaced.");
        sb.Append("        public static readonly (string ServiceType, string ImplementationType, ServiceLifetime Lifetime)[] ")
            .Append(descriptors).AppendLine(" =");
        sb.AppendLine("        {");

        foreach (var registration in registrations)
        {
            var lifetime = registration.Lifetime == Lifetime.Singleton
                ? "ServiceLifetime.Singleton"
                : "ServiceLifetime.Transient";
            sb.Append("            (\"").Append(Strip(registration.ServiceType)).Append("\", \"")
                .Append(Strip(registration.ImplementationType)).Append("\", ")
                .Append(lifetime).AppendLine("),");
        }

        sb.AppendLine("        };");
    }

    // Drop every 'global::', including inside type arguments, to match the
    // reflection-derived names the parity test compares against.
    private static string Strip(string fullyQualified)
        => fullyQualified.Replace("global::", string.Empty);

    private enum Lifetime
    {
        Transient,
        Singleton
    }

    private readonly struct Registration
    {
        public Registration(string serviceType, string implementationType, Lifetime lifetime)
        {
            ServiceType = serviceType;
            ImplementationType = implementationType;
            Lifetime = lifetime;
        }

        public string ServiceType { get; }
        public string ImplementationType { get; }
        public Lifetime Lifetime { get; }
    }

    // Strings rather than INamedTypeSymbol: symbols root the whole Compilation and this
    // is cached by the incremental pipeline.
    private readonly struct DiagnosticInfo
    {
        private DiagnosticInfo(DiagnosticDescriptor descriptor, Location? location, string typeName)
        {
            Descriptor = descriptor;
            Location = location;
            TypeName = typeName;
        }

        public DiagnosticDescriptor Descriptor { get; }
        public Location? Location { get; }
        public string TypeName { get; }

        public static DiagnosticInfo For(DiagnosticDescriptor descriptor, INamedTypeSymbol symbol)
            => new(descriptor, symbol.Locations.FirstOrDefault(), symbol.ToDisplayString());
    }

    private readonly struct RegistrationModel
    {
        public RegistrationModel(ImmutableArray<Registration> registrations,
            ImmutableArray<Registration> algorithmRegistrations, ImmutableArray<DiagnosticInfo> diagnostics)
        {
            Registrations = registrations;
            AlgorithmRegistrations = algorithmRegistrations;
            Diagnostics = diagnostics;
        }

        public ImmutableArray<Registration> Registrations { get; }
        public ImmutableArray<Registration> AlgorithmRegistrations { get; }
        public ImmutableArray<DiagnosticInfo> Diagnostics { get; }

        public static RegistrationModel Empty => new(ImmutableArray<Registration>.Empty,
            ImmutableArray<Registration>.Empty, ImmutableArray<DiagnosticInfo>.Empty);
    }
}
