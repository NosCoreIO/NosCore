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

// Builds BCardEffectDispatch: for each part an effect class implements, a switch from the card
// line's effect to that class. The landing part is routed as a game event instead. A class claims its lines with [HandlesBCard].
[Generator]
public class BCardEffectGenerator : IIncrementalGenerator
{
    private const string HandlesAttribute = "NosCore.GameObject.BCardEffects.HandlesBCardAttribute";
    private const string Namespace = "NosCore.GameObject.BCardEffects";

    private static readonly Part[] Parts =
    [
        new("NosCore.GameObject.BCardEffects.IBCardStatEffect", "ApplyStat", "BCardStatContext", "Apply"),
        // Reached through BCardLandedEvent, which HandlesBCard keys, so it needs no switch here.
        new("NosCore.GameObject.BCardEffects.IBCardLandingEffect", null, null, null),
    ];

    private static readonly DiagnosticDescriptor ClaimedTwice = new(
        "NOSDI007",
        "Two effect classes claim the same card line",
        "'{0}' claims {1}, which '{2}' already handles; a line belongs to one effect class",
        "NosCore.DependencyInjection",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor NoPart = new(
        "NOSDI008",
        "Effect class implements no effect part",
        "'{0}' claims card lines but implements no effect part, so nothing reaches it",
        "NosCore.DependencyInjection",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat;

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var classes = context.SyntaxProvider.ForAttributeWithMetadataName(
            HandlesAttribute,
            static (_, _) => true,
            static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol);

        var model = classes.Collect().Combine(context.CompilationProvider)
            .Select(static (pair, _) => Describe(pair.Left, pair.Right));

        context.RegisterSourceOutput(model, static (spc, model) =>
        {
            foreach (var diagnostic in model.Diagnostics)
            {
                spc.ReportDiagnostic(diagnostic);
            }

            if (model.Emit)
            {
                spc.AddSource("BCardEffectDispatch.g.cs", SourceText.From(Render(model.Claims), Encoding.UTF8));
            }
        });
    }

    private static Model Describe(ImmutableArray<INamedTypeSymbol> classes, Compilation compilation)
    {
        var attribute = compilation.GetTypeByMetadataName(HandlesAttribute);
        if (attribute is null || !SymbolEqualityComparer.Default.Equals(attribute.ContainingAssembly, compilation.Assembly))
        {
            return new Model(false, ImmutableArray<Claim>.Empty, ImmutableArray<Diagnostic>.Empty);
        }

        var parts = Parts.Select(p => (Part: p, Symbol: compilation.GetTypeByMetadataName(p.Interface))).ToList();
        var owners = new Dictionary<long, string>();
        var claims = new List<Claim>();
        var diagnostics = new List<Diagnostic>();
        foreach (var type in classes.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                     .OrderBy(t => t.ToDisplayString(), System.StringComparer.Ordinal))
        {
            var implemented = parts
                .Where(p => p.Symbol is not null && type.AllInterfaces.Contains(p.Symbol, SymbolEqualityComparer.Default))
                .Select(p => p.Part)
                .ToImmutableArray();
            if (implemented.IsEmpty)
            {
                diagnostics.Add(Diagnostic.Create(NoPart, type.Locations.FirstOrDefault(), type.Name));
                continue;
            }

            foreach (var data in type.GetAttributes()
                         .Where(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attribute)))
            {
                if (data.ConstructorArguments.Length != 1 || data.ConstructorArguments[0].Value is not { } raw)
                {
                    continue;
                }

                var value = System.Convert.ToInt64(raw, System.Globalization.CultureInfo.InvariantCulture);
                var name = EffectName(data.ConstructorArguments[0]);
                var reduces = data.NamedArguments.Any(n => n.Key == "Reduces" && n.Value.Value is true);
                if (owners.TryGetValue(value, out var owner))
                {
                    diagnostics.Add(Diagnostic.Create(ClaimedTwice,
                        data.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? type.Locations.FirstOrDefault(),
                        type.Name, name, owner));
                    continue;
                }

                owners[value] = type.Name;
                claims.Add(new Claim(name, type.ToDisplayString(TypeFormat), reduces, implemented));
            }
        }

        return new Model(true, claims.ToImmutableArray(), diagnostics.ToImmutableArray());
    }

    private static string EffectName(TypedConstant constant)
    {
        var value = constant.Value;
        var member = constant.Type?.GetMembers().OfType<IFieldSymbol>()
            .FirstOrDefault(f => f.HasConstantValue && Equals(f.ConstantValue, value));
        return member?.Name ?? value?.ToString() ?? "?";
    }

    private static string Render(ImmutableArray<Claim> claims)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine($"namespace {Namespace}");
        sb.AppendLine("{");
        sb.AppendLine("    public static class BCardEffectDispatch");
        sb.AppendLine("    {");
        foreach (var part in Parts.Where(p => p.Method is not null))
        {
            sb.AppendLine($"        public static bool {part.Method}(in {part.Context} context)");
            sb.AppendLine("        {");
            sb.AppendLine("            switch (global::NosCore.Data.Enumerations.Buff.BCardEffectExtensions.Effect(context.Card))");
            sb.AppendLine("            {");
            foreach (var claim in claims.Where(c => c.Parts.Contains(part)))
            {
                sb.AppendLine($"                case global::NosCore.Data.Enumerations.Buff.BCardEffect.{claim.Effect}:");
                sb.AppendLine(claim.Reduces
                    ? $"                    {claim.Type}.{part.Call}(context with {{ Reduces = true }});"
                    : $"                    {claim.Type}.{part.Call}(context);");
                sb.AppendLine("                    return true;");
            }

            sb.AppendLine("                default:");
            sb.AppendLine("                    return false;");
            sb.AppendLine("            }");
            sb.AppendLine("        }");
        }

        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private sealed record Part(string Interface, string? Method, string? Context, string? Call);

    private sealed record Claim(string Effect, string Type, bool Reduces, ImmutableArray<Part> Parts);

    private sealed record Model(bool Emit, ImmutableArray<Claim> Claims, ImmutableArray<Diagnostic> Diagnostics);
}
