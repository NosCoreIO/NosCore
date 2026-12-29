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
using static NosCore.DiGenerator.TypeSymbols;

namespace NosCore.DiGenerator;

[Generator]
public class ServiceRegistrationGenerator : IIncrementalGenerator
{
    private const string SingletonMarker = "NosCore.GameObject.Infrastructure.ISingletonService";
    private const string HubClientSuffix = "HubClient";
    private const string AlgorithmAnchor = "NosCore.Algorithm.ExperienceService.IExperienceService";

    private readonly record struct HandlerKind(string InterfaceName, Lifetime Lifetime, bool AsSelf = false);

    private static readonly HandlerKind[] HandlerKinds =
    [
        new("NosCore.GameObject.Messaging.Handlers.Nrun.INrunEventHandler", Lifetime.Transient, AsSelf: true),
        new("NosCore.GameObject.Services.QuestService.IQuestTypeHandler", Lifetime.Transient, AsSelf: true),
        new("NosCore.GameObject.Services.UpgradeService.IUpgradeOperation", Lifetime.Singleton),
        new("NosCore.GameObject.Services.WorldEntryService.IWorldEntryStep", Lifetime.Transient),
        new("NosCore.GameObject.Services.CharacterService.Parts.ICharacterPart", Lifetime.Transient),
        new("NosCore.GameObject.Services.MapChangeService.Arrival.IMapArrivalStep", Lifetime.Transient),
        new("NosCore.GameObject.Services.ScriptedInstanceService.Verbs.IScriptVerbHandler", Lifetime.Singleton),
        new("NosCore.GameObject.Services.BattleService.MonsterBehaviours.IMonsterBehaviour", Lifetime.Singleton),
        new("NosCore.GameObject.Services.BattleService.StandingCards.IStandingCardRule", Lifetime.Singleton),
        new("NosCore.GameObject.Services.BattleService.KillRewards.IKillLoot", Lifetime.Singleton),
        new("NosCore.GameObject.Services.QuestService.Rewards.IQuestReward", Lifetime.Transient),
        new("NosCore.GameObject.Services.MateService.MateItems.IMateItem", Lifetime.Transient),
        new("NosCore.GameObject.Services.EventService.IScheduledEvent", Lifetime.Transient)
    ];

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
        "'{0}' is an open generic type and must be registered explicitly",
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

        var handlers = HandlerKinds.Select(kind =>
            (compilation.GetTypeByMetadataName(kind.InterfaceName), kind.Lifetime, kind.AsSelf)).ToArray();

        var registrations = new List<Registration>();
        var diagnostics = new List<DiagnosticInfo>();

        foreach (var type in EnumerateTypes(compilation.Assembly.GlobalNamespace, includeNested: true))
        {
            if (type.TypeKind != TypeKind.Class || type.IsAbstract)
            {
                continue;
            }

            var name = type.Name;
            var isSingleton = Implements(type, singletonMarker);
            var matchesSuffix = ConventionSuffixes.Any(s => name.EndsWith(s, System.StringComparison.Ordinal));
            var isHubClient = name.EndsWith(HubClientSuffix, System.StringComparison.Ordinal);

            if (type.IsGenericType && (isHubClient || matchesSuffix))
            {
                diagnostics.Add(DiagnosticInfo.For(UnregisterableOpenGeneric, type));
                continue;
            }

            // Only the hub-client scan included nested and non-public classes.
            if (isHubClient)
            {
                foreach (var iface in type.AllInterfaces)
                {
                    registrations.Add(new Registration(Display(iface), Display(type), Lifetime.Singleton));
                }

                registrations.Add(new Registration(Display(type), Display(type), Lifetime.Singleton));
            }

            if (type.DeclaredAccessibility != Accessibility.Public || type.ContainingType is not null)
            {
                continue;
            }

            // The reflection scans kept every match, even when a handler also matched by suffix.
            foreach (var (contract, handlerLifetime, asSelf) in handlers)
            {
                if (contract is null || !Implements(type, contract))
                {
                    continue;
                }

                if (type.IsGenericType)
                {
                    diagnostics.Add(DiagnosticInfo.For(UnregisterableOpenGeneric, type));
                    break;
                }

                registrations.Add(new Registration(Display(contract), Display(type), handlerLifetime));
                if (asSelf)
                {
                    registrations.Add(new Registration(Display(type), Display(type), handlerLifetime));
                }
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
        foreach (var hub in EnumerateTypes(compilation.Assembly.GlobalNamespace, includeNested: true)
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
        foreach (var type in EnumerateTypes(anchor.ContainingAssembly.GlobalNamespace, includeNested: true))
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

    private static bool IsSystemInterface(INamedTypeSymbol iface)
    {
        var ns = iface.ContainingNamespace;
        if (ns is null || ns.IsGlobalNamespace)
        {
            return false;
        }

        return ns.ToDisplayString().StartsWith("System", System.StringComparison.Ordinal);
    }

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
