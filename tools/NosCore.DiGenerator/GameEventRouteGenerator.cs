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
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace NosCore.DiGenerator;

// Registers every game event handler of the compilation with GameEventRoutes from a module
// initializer: the handler, its order, a factory that resolves its constructor from the
// container and a direct call to its Handle or HandleAsync.
[Generator]
public class GameEventRouteGenerator : IIncrementalGenerator
{
    private const string GameEventInterface = "NosCore.GameObject.Messaging.Events.IGameEvent";
    private const string RoutesType = "NosCore.GameObject.Messaging.GameEventRoutes";
    private const string OrderAttribute = "NosCore.GameObject.Messaging.GameEventOrderAttribute";
    private const string KeyAttribute = "NosCore.GameObject.Messaging.GameEventKeyAttribute`1";

    private static readonly DiagnosticDescriptor KeyForAnotherEvent = new(
        "NOSDI006",
        "Game event key attribute names an event the handler does not handle",
        "'{0}' carries [{1}], a key of {2}, but handles no {2}; the attribute routes nothing",
        "NosCore.DependencyInjection",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var classes = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax c && c.Members.OfType<MethodDeclarationSyntax>()
                    .Any(m => m.Identifier.Text is "Handle" or "HandleAsync" && m.ParameterList.Parameters.Count == 1),
                static (ctx, _) => ctx.SemanticModel.GetDeclaredSymbol((ClassDeclarationSyntax)ctx.Node) as INamedTypeSymbol)
            .Where(static t => t is not null);

        var model = classes.Collect().Combine(context.CompilationProvider)
            .Select(static (pair, _) => Describe(pair.Left!, pair.Right));

        context.RegisterSourceOutput(model, static (spc, model) =>
        {
            foreach (var diagnostic in model.Diagnostics)
            {
                spc.ReportDiagnostic(diagnostic);
            }

            Execute(model.Routes, spc);
        });
    }

    private static Model Describe(ImmutableArray<INamedTypeSymbol?> classes, Compilation compilation)
    {
        var gameEvent = compilation.GetTypeByMetadataName(GameEventInterface);
        var keyAttribute = compilation.GetTypeByMetadataName(KeyAttribute);
        if (gameEvent is null || compilation.GetTypeByMetadataName(RoutesType) is null)
        {
            return new Model(ImmutableArray<Route>.Empty, ImmutableArray<Diagnostic>.Empty);
        }

        var routes = new List<Route>();
        var diagnostics = new List<Diagnostic>();
        foreach (var type in classes.OfType<INamedTypeSymbol>().Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default))
        {
            if (type.IsAbstract || type.IsGenericType || !IsReachable(type))
            {
                continue;
            }

            var order = type.GetAttributes()
                .Where(a => a.AttributeClass?.ToDisplayString() == OrderAttribute)
                .Select(a => a.ConstructorArguments.Length > 0 && a.ConstructorArguments[0].Value is int o ? o : 0)
                .FirstOrDefault();
            var factory = Factory(type);
            var keys = Keys(type, keyAttribute);
            var handled = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);

            foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
            {
                if (method is not { Name: "Handle" or "HandleAsync", DeclaredAccessibility: Accessibility.Public, IsStatic: false, Parameters.Length: 1 })
                {
                    continue;
                }

                var parameter = method.Parameters[0].Type;
                var isEvent = SymbolEqualityComparer.Default.Equals(parameter, gameEvent)
                              || parameter.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, gameEvent));
                var returnsTask = method.ReturnType.ToDisplayString() == "System.Threading.Tasks.Task";
                if (!isEvent || !(returnsTask || method.ReturnsVoid))
                {
                    continue;
                }

                handled.Add(parameter);
                routes.Add(new Route(
                    parameter.ToDisplayString(TypeFormat),
                    type.ToDisplayString(TypeFormat),
                    order,
                    keys.Where(k => SymbolEqualityComparer.Default.Equals(k.Event, parameter))
                        .Select(k => (k.Kind, k.Value)).ToImmutableArray(),
                    method.Name,
                    method.ReturnsVoid,
                    factory));
            }

            foreach (var key in keys.Where(k => !handled.Contains(k.Event)))
            {
                diagnostics.Add(Diagnostic.Create(KeyForAnotherEvent, type.Locations.FirstOrDefault(),
                    type.Name, key.Attribute.Name, key.Event.Name));
            }
        }

        routes.Sort(static (a, b) =>
        {
            var byEvent = string.CompareOrdinal(a.Event, b.Event);
            return byEvent != 0 ? byEvent : string.CompareOrdinal(a.Handler, b.Handler);
        });
        return new Model(routes.ToImmutableArray(), diagnostics.ToImmutableArray());
    }

    private static List<Key> Keys(INamedTypeSymbol type, INamedTypeSymbol? keyAttribute)
    {
        var keys = new List<Key>();
        if (keyAttribute is null)
        {
            return keys;
        }

        foreach (var attribute in type.GetAttributes())
        {
            if (attribute.AttributeClass is not { } attributeClass)
            {
                continue;
            }

            for (var b = attributeClass.BaseType; b is not null; b = b.BaseType)
            {
                if (!SymbolEqualityComparer.Default.Equals(b.OriginalDefinition, keyAttribute))
                {
                    continue;
                }

                if (attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is { } value)
                {
                    keys.Add(new Key(attributeClass, b.TypeArguments[0], attributeClass.ToDisplayString(TypeFormat),
                        System.Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture)));
                }

                break;
            }
        }

        return keys;
    }

    private static bool IsReachable(INamedTypeSymbol type)
    {
        for (var t = type; t is not null; t = t.ContainingType)
        {
            if (t.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal))
            {
                return false;
            }
        }

        return true;
    }

    // A single public constructor without optional parameters is called directly; anything else
    // goes through ActivatorUtilities, which picks the constructor the container can satisfy.
    private static string Factory(INamedTypeSymbol type)
    {
        var name = type.ToDisplayString(TypeFormat);
        var constructors = type.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public).ToList();
        if (constructors.Count != 1 || constructors[0].Parameters.Any(p => p.HasExplicitDefaultValue || p.IsParams))
        {
            return "static services => global::Microsoft.Extensions.DependencyInjection.ActivatorUtilities.CreateInstance<" + name + ">(services)";
        }

        var arguments = constructors[0].Parameters.Select(p =>
            "global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<"
            + p.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(TypeFormat) + ">(services)");
        return "static services => new " + name + "(" + string.Join(", ", arguments) + ")";
    }

    private static void Execute(ImmutableArray<Route> routes, SourceProductionContext context)
    {
        if (routes.IsDefaultOrEmpty)
        {
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/> by NosCore.DiGenerator. Do not edit.");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("#pragma warning disable CA2255");
        sb.AppendLine();
        sb.AppendLine("namespace NosCore.GameObject.Messaging.Generated");
        sb.AppendLine("{");
        sb.AppendLine("    internal static class GeneratedGameEventRoutes");
        sb.AppendLine("    {");
        sb.AppendLine("        [global::System.Runtime.CompilerServices.ModuleInitializer]");
        sb.AppendLine("        internal static void Register()");
        sb.AppendLine("        {");
        foreach (var group in routes.GroupBy(r => r.Event))
        {
            sb.Append("            global::NosCore.GameObject.Messaging.GameEventRoutes.Register<").Append(group.Key).AppendLine(">(");
            var first = true;
            foreach (var route in group)
            {
                if (!first)
                {
                    sb.AppendLine(",");
                }

                first = false;
                var call = "((" + route.Handler + ")handler)." + route.Method + "(gameEvent)";
                var handle = route.ReturnsVoid
                    ? "static (handler, gameEvent) => { " + call + "; return global::System.Threading.Tasks.Task.CompletedTask; }"
                    : "static (handler, gameEvent) => " + call;
                sb.Append("                new global::NosCore.GameObject.Messaging.GameEventRoute<").Append(group.Key).Append(">(typeof(")
                    .Append(route.Handler).Append("), ").Append(route.Order).Append(", ").Append(Keys(route)).Append(", ")
                    .Append(route.Factory).Append(", ")
                    .Append(handle).Append(')');
            }

            sb.AppendLine(");");
        }

        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("}");

        context.AddSource("GeneratedGameEventRoutes.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
    }

    private static string Keys(Route route) =>
        route.Keys.IsEmpty
            ? "[]"
            : "[" + string.Join(", ", route.Keys.Select(k =>
                "new global::NosCore.GameObject.Messaging.GameEventKey(typeof(" + k.Kind + "), " + k.Value + "L)")) + "]";

    private sealed record Key(INamedTypeSymbol Attribute, ITypeSymbol Event, string Kind, long Value);

    private sealed record Model(ImmutableArray<Route> Routes, ImmutableArray<Diagnostic> Diagnostics);

    private sealed record Route(string Event, string Handler, int Order, ImmutableArray<(string Kind, long Value)> Keys,
        string Method, bool ReturnsVoid, string Factory);
}
