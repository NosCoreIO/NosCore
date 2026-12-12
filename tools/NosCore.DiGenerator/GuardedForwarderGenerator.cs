//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace NosCore.DiGenerator;

[Generator]
public class GuardedForwarderGenerator : IIncrementalGenerator
{
    private const string GuardedForwarderAttribute = "NosCore.GameObject.GuardedForwarderAttribute";

    private static readonly DiagnosticDescriptor UnsupportedMember = new(
        "NOSFWD001",
        "Guarded forwarder cannot forward this member",
        "'{0}' cannot be forwarded through a guard; only methods without ref, out or type parameters and get-only properties can",
        "NosCore.Forwarding",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor NotPartial = new(
        "NOSFWD002",
        "Guarded forwarder must be partial",
        "'{0}' and every type containing it must be partial so the forwarder can be generated",
        "NosCore.Forwarding",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var forwarders = context.SyntaxProvider.ForAttributeWithMetadataName(
            GuardedForwarderAttribute,
            static (node, _) => node is Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax,
            static (ctx, _) => Describe((INamedTypeSymbol)ctx.TargetSymbol, ctx.Attributes[0]));

        context.RegisterSourceOutput(forwarders, static (spc, model) => Execute(model, spc));
    }

    private static ForwarderModel Describe(INamedTypeSymbol type, AttributeData attribute)
    {
        var location = type.Locations.FirstOrDefault();
        var containers = new List<string>();
        var isPartial = true;
        for (var current = type; current != null; current = current.ContainingType)
        {
            isPartial &= current.DeclaringSyntaxReferences.All(r =>
                r.GetSyntax() is Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax declaration
                && declaration.Modifiers.Any(m => m.Text == "partial"));
            containers.Insert(0, $"partial {(current.TypeKind == TypeKind.Struct ? "struct" : "class")} {current.Name}");
        }

        if (attribute.ConstructorArguments.FirstOrDefault().Value is not INamedTypeSymbol forwarded)
        {
            return new ForwarderModel(type.Name, null, containers, isPartial, [], [], location);
        }

        var members = new List<string>();
        var unsupported = new List<string>();
        foreach (var member in new[] { forwarded }.Concat(forwarded.AllInterfaces).SelectMany(i => i.GetMembers()))
        {
            switch (member)
            {
                case IMethodSymbol { MethodKind: MethodKind.Ordinary } method
                    when method.TypeParameters.Length == 0 && method.Parameters.All(p => p.RefKind == RefKind.None):
                    members.Add(Method(method));
                    break;
                case IMethodSymbol { MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet }:
                    break;
                case IPropertySymbol { SetMethod: null, IsIndexer: false } property:
                    members.Add($"        public {property.Type.ToDisplayString(TypeFormat)} {property.Name} => Guard(() => Target.{property.Name});");
                    break;
                default:
                    unsupported.Add(member.ToDisplayString());
                    break;
            }
        }

        return new ForwarderModel(type.Name, type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(),
            containers, isPartial, members, unsupported, location);
    }

    private static string Method(IMethodSymbol method)
    {
        var parameters = string.Join(", ", method.Parameters.Select(p =>
            $"{(p.IsParams ? "params " : "")}{p.Type.ToDisplayString(TypeFormat)} {p.Name}"));
        var call = $"Target.{method.Name}({string.Join(", ", method.Parameters.Select(p => p.Name))})";
        return method.ReturnsVoid
            ? $"        public void {method.Name}({parameters}) => Guard(() => {call});"
            : $"        public {method.ReturnType.ToDisplayString(TypeFormat)} {method.Name}({parameters}) => Guard(() => {call});";
    }

    private static void Execute(ForwarderModel model, SourceProductionContext context)
    {
        if (!model.IsPartial)
        {
            context.ReportDiagnostic(Diagnostic.Create(NotPartial, model.Location, model.Name));
            return;
        }

        foreach (var member in model.Unsupported)
        {
            context.ReportDiagnostic(Diagnostic.Create(UnsupportedMember, model.Location, member));
        }

        if (model.Unsupported.Count > 0)
        {
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/> by NosCore.DiGenerator. Do not edit.");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();
        if (model.Namespace != null)
        {
            sb.AppendLine($"namespace {model.Namespace};");
            sb.AppendLine();
        }

        foreach (var container in model.Containers.Take(model.Containers.Count - 1))
        {
            sb.AppendLine(container);
            sb.AppendLine("{");
        }

        sb.AppendLine(model.Containers[model.Containers.Count - 1]);
        sb.AppendLine("{");
        foreach (var member in model.Members)
        {
            sb.AppendLine(member);
        }

        sb.AppendLine("}");
        for (var i = 1; i < model.Containers.Count; i++)
        {
            sb.AppendLine("}");
        }

        context.AddSource($"{string.Join(".", model.Containers.Select(c => c.Split(' ').Last()))}.GuardedForwarder.g.cs",
            SourceText.From(sb.ToString(), Encoding.UTF8));
    }

    private sealed record ForwarderModel(string Name, string? Namespace, List<string> Containers, bool IsPartial,
        List<string> Members, List<string> Unsupported, Location? Location);
}
